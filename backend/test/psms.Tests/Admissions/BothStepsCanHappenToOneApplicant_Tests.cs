using psms.Admissions.AdmissionAssessments;
using psms.Admissions.AdmissionAssessments.Dto;
using psms.Admissions.AdmissionInterviews;
using psms.Admissions.AdmissionInterviews.Dto;
using psms.Domain.Academic.Entities;
using psms.Domain.Admissions.Entities;
using psms.Domain.Shared.Enums;
using Shouldly;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace psms.Tests.Admissions;

/// <summary>
/// An applicant who owes both an interview and an assessment can be given both.
/// <para>
/// They could not. A Grade 5 placement asks for both, the seeded admissions
/// workflow has a step for each, and the two arrangements fought over the one
/// Status field: both Schedule calls refused anything but UnderReview, both
/// Complete calls went straight to UnderConsideration, and nothing came back.
/// Whichever was arranged first made the other impossible, and finishing it
/// declared the application ready for a decision while the other was still
/// owed. APP-003-2026-00008 sat at the Interview step of the workflow with no
/// way of reaching it.
/// </para>
/// </summary>
public class BothStepsCanHappenToOneApplicant_Tests : psmsTestBase
{
    private readonly IAdmissionInterviewAppService _interviews;
    private readonly IAdmissionAssessmentAppService _assessments;

    private Guid _yearId;
    private Guid _gradeId;

    public BothStepsCanHappenToOneApplicant_Tests()
    {
        _interviews = Resolve<IAdmissionInterviewAppService>();
        _assessments = Resolve<IAdmissionAssessmentAppService>();
        LoginAsDefaultTenantAdmin();
    }

    // ---------------------------------------------------------------- domain

    /// <summary>An applicant the office has picked up and is working out.</summary>
    private static Application UnderReview()
    {
        var application = new Application(
            Guid.NewGuid(), 1, "APP-BOTH-0001", "Ann", "Adams",
            new DateTime(2015, 4, 1), Gender.Female,
            Guid.NewGuid(), Guid.NewGuid(), "parent@example.test");

        application.Submit(feeRequired: false);
        return application;
    }

    [Fact]
    public void An_assessment_can_still_be_set_after_the_interview_is_done()
    {
        var application = UnderReview();

        application.ScheduleInterview();
        application.CompleteInterview();
        application.Status.ShouldBe(ApplicationStatus.UnderConsideration);

        // This is the throw that stranded APP-003-2026-00008.
        application.ScheduleAssessment();
        application.Status.ShouldBe(ApplicationStatus.AssessmentScheduled);
    }

    [Fact]
    public void And_an_interview_after_the_assessment_is_marked()
    {
        var application = UnderReview();

        application.ScheduleAssessment();
        application.CompleteAssessment();
        application.ScheduleInterview();

        application.Status.ShouldBe(ApplicationStatus.InterviewScheduled);
    }

    [Fact]
    public void Both_can_be_in_the_diary_at_once()
    {
        var application = UnderReview();

        application.ScheduleInterview();
        application.ScheduleAssessment();

        application.Status.ShouldBe(ApplicationStatus.AssessmentScheduled);
    }

    [Fact]
    public void Finishing_one_while_the_other_stands_is_not_a_decision_waiting_to_be_taken()
    {
        /* The point of the whole change. UnderConsideration is what the
           principal's step reads as "ready", and an application with an
           interview still in the diary is not ready. */
        var application = UnderReview();

        application.ScheduleInterview();
        application.ScheduleAssessment();

        application.CompleteAssessment(OtherReviewStep.StillBooked);
        application.Status.ShouldBe(ApplicationStatus.InterviewScheduled);

        application.CompleteInterview();
        application.Status.ShouldBe(ApplicationStatus.UnderConsideration);
    }

    [Fact]
    public void A_cancelled_assessment_leaves_the_interview_showing()
    {
        var application = UnderReview();

        application.ScheduleInterview();
        application.ScheduleAssessment();

        application.AssessmentFellAway(OtherReviewStep.StillBooked);
        application.Status.ShouldBe(ApplicationStatus.InterviewScheduled);
    }

    [Fact]
    public void And_with_nothing_else_booked_it_goes_back_to_the_office()
    {
        var application = UnderReview();

        application.ScheduleInterview();
        application.InterviewFellAway();

        // Not UnderConsideration: nobody has been seen, so there is nothing to
        // decide on yet — the office still has to arrange something.
        application.Status.ShouldBe(ApplicationStatus.UnderReview);
    }

    [Fact]
    public void A_step_cancelled_after_the_other_was_held_does_not_undo_the_one_that_happened()
    {
        /* The first cut of this change got it wrong. Cancelling the assessment
           after the interview had been held read the interview as "nothing
           outstanding" and sent the application back to UnderReview — where
           Decide and Waitlist are both hidden, and where the interview's own
           record refuses to let it be arranged again to get back out. */
        var application = UnderReview();

        application.ScheduleInterview();
        application.ScheduleAssessment();
        application.CompleteInterview(OtherReviewStep.StillBooked);

        application.AssessmentFellAway(OtherReviewStep.AlreadyHeld);

        application.Status.ShouldBe(ApplicationStatus.UnderConsideration);
    }

    [Fact]
    public void But_a_no_show_counts_for_nothing_and_the_office_takes_it_back()
    {
        // Nobody was seen, so nothing was learned and there is nothing to
        // decide on — whatever the diary once said.
        var application = UnderReview();

        application.ScheduleAssessment();
        application.AssessmentFellAway(OtherReviewStep.Nothing);

        application.Status.ShouldBe(ApplicationStatus.UnderReview);
    }

    [Fact]
    public void Nothing_can_be_arranged_once_the_decision_is_made()
    {
        var application = UnderReview();
        application.MoveToConsideration();
        application.Approve(1);

        Should.Throw<InvalidOperationException>(() => application.ScheduleInterview());
        Should.Throw<InvalidOperationException>(() => application.ScheduleAssessment());
    }

    [Fact]
    public void Nor_before_the_office_has_the_application()
    {
        var application = new Application(
            Guid.NewGuid(), 1, "APP-BOTH-0002", "Ben", "Baloyi",
            new DateTime(2015, 4, 1), Gender.Male,
            Guid.NewGuid(), Guid.NewGuid(), "parent@example.test");

        // Still a draft: no fee, no submission, nothing to interview about.
        Should.Throw<InvalidOperationException>(() => application.ScheduleAssessment());
    }

    // --------------------------------------------------------------- service

    /// <summary>An applicant on the books, under review, in a real grade.</summary>
    private Guid Applicant()
    {
        _yearId = Guid.NewGuid();
        _gradeId = Guid.NewGuid();

        var application = new Application(
            Guid.NewGuid(), 1, "APP-" + Guid.NewGuid().ToString("N").Substring(0, 12),
            "Cara", "Cele", new DateTime(2015, 4, 1), Gender.Female,
            _gradeId, _yearId, "parent@example.test");

        application.Submit(feeRequired: false);

        UsingDbContext(context =>
        {
            context.AcademicYears.Add(new AcademicYear(_yearId, 1, 2027,
                new DateTime(2027, 1, 1), new DateTime(2027, 12, 31)));
            context.Grades.Add(new Grade(_gradeId, 1, SouthAfricanGradeLevel.Grade5, "Grade 5",
                SouthAfricanSchoolPhase.Intermediate));
            context.Applications.Add(application);
        });

        return application.Id;
    }

    /// <summary>
    /// The signed-in administrator, who holds every permission and so can be
    /// booked as the interviewer and the assessor.
    /// </summary>
    private long Me => AbpSession.UserId.Value;

    private Task<AdmissionInterviewDto> BookInterviewAsync(Guid applicationId)
        => _interviews.ScheduleAsync(new ScheduleInterviewDto
        {
            ApplicationId = applicationId,
            ScheduledDate = DateTime.UtcNow.AddDays(30),
            ScheduledTime = new TimeSpan(9, 0, 0),
            InterviewerUserId = Me,
            Location = "Boardroom",
        });

    private Task<AdmissionAssessmentDto> BookAssessmentAsync(Guid applicationId)
        => _assessments.ScheduleAsync(new ScheduleAssessmentDto
        {
            ApplicationId = applicationId,
            Type = AdmissionAssessmentType.Placement,
            ScheduledDate = DateTime.UtcNow.AddDays(30),
            AssessedGradeId = _gradeId,
            AssessorUserId = Me,
            MaxScore = 100,
        });

    private ApplicationStatus StatusOf(Guid applicationId)
        => UsingDbContext(context => context.Applications
            .Single(a => a.Id == applicationId).Status);

    [Fact]
    public async Task An_assessment_can_be_set_for_an_applicant_already_booked_for_an_interview()
    {
        var applicationId = Applicant();

        await BookInterviewAsync(applicationId);

        // This refused with "Application must be under review to schedule an
        // assessment", and there was no way back to under review.
        await BookAssessmentAsync(applicationId);

        StatusOf(applicationId).ShouldBe(ApplicationStatus.AssessmentScheduled);
    }

    [Fact]
    public async Task Marking_the_paper_does_not_declare_it_ready_while_the_interview_stands()
    {
        var applicationId = Applicant();

        await BookInterviewAsync(applicationId);
        var assessment = await BookAssessmentAsync(applicationId);

        await _assessments.RecordResultsAsync(assessment.Id, new RecordAssessmentResultsDto
        {
            TotalScore = 72,
            MaxScore = 100,
            PassPercentage = 50,
            Feedback = "Placed comfortably for the grade applied for.",
        });

        StatusOf(applicationId).ShouldBe(ApplicationStatus.InterviewScheduled);
    }

    [Fact]
    public async Task And_the_interview_closes_it_out()
    {
        var applicationId = Applicant();

        var interview = await BookInterviewAsync(applicationId);
        var assessment = await BookAssessmentAsync(applicationId);

        await _assessments.RecordResultsAsync(assessment.Id, new RecordAssessmentResultsDto
        {
            TotalScore = 72,
            MaxScore = 100,
            PassPercentage = 50,
            Feedback = "Placed comfortably for the grade applied for.",
        });

        await _interviews.CompleteAsync(interview.Id, new CompleteInterviewDto
        {
            Rating = 4,
            Recommended = true,
            Notes = "Settled, articulate, and keen on the science programme.",
        });

        // Both steps done: now, and only now, there is a decision to take.
        StatusOf(applicationId).ShouldBe(ApplicationStatus.UnderConsideration);
    }

    [Fact]
    public async Task Cancelling_the_assessment_after_the_interview_leaves_a_decision_to_take()
    {
        var applicationId = Applicant();

        var interview = await BookInterviewAsync(applicationId);
        var assessment = await BookAssessmentAsync(applicationId);

        await _interviews.CompleteAsync(interview.Id, new CompleteInterviewDto
        {
            Rating = 4,
            Recommended = true,
            Notes = "Settled, articulate, and keen on the science programme.",
        });

        await _assessments.CancelAsync(assessment.Id, "The placement paper is not needed after all.");

        // Everything the school asked for has happened. Back to UnderReview
        // would hide Decide and Waitlist with no way to get out of it.
        StatusOf(applicationId).ShouldBe(ApplicationStatus.UnderConsideration);
    }

    [Fact]
    public async Task An_outcome_can_still_be_recorded_after_the_principal_has_decided()
    {
        /* Scheduling is allowed while an application sits on the decision
           step, so a principal can decide with an interview still in the
           diary. The teacher who then sat through it was met with a bare
           InvalidOperationException — a 500 that rolled their notes back. */
        var applicationId = Applicant();

        var interview = await BookInterviewAsync(applicationId);

        UsingDbContext(context =>
        {
            var application = context.Applications.Single(a => a.Id == applicationId);
            application.InterviewFellAway();
            application.MoveToConsideration();
            application.Approve(1, "Offered on the strength of the file.");
        });

        await _interviews.CompleteAsync(interview.Id, new CompleteInterviewDto
        {
            Rating = 5,
            Recommended = true,
            Notes = "Held after the offer went out; recorded for the file.",
        });

        // The outcome is on file and the decision is untouched.
        StatusOf(applicationId).ShouldBe(ApplicationStatus.Approved);
        (await _interviews.GetAsync(interview.Id)).Status.ShouldBe(InterviewStatus.Completed);
    }

    [Fact]
    public async Task A_cancelled_interview_leaves_the_assessment_in_the_diary()
    {
        var applicationId = Applicant();

        // Assessment first, so the interview is what the application shows.
        await BookAssessmentAsync(applicationId);
        var interview = await BookInterviewAsync(applicationId);
        StatusOf(applicationId).ShouldBe(ApplicationStatus.InterviewScheduled);

        await _interviews.CancelAsync(interview.Id, "The family asked to move it.");

        // It used to drop to UnderReview and lose sight of the paper the child
        // is still booked to sit.
        StatusOf(applicationId).ShouldBe(ApplicationStatus.AssessmentScheduled);
    }
}
