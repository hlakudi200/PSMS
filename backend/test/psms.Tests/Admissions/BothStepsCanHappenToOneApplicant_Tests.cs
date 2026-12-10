using psms.Admissions.AdmissionAssessments;
using psms.Admissions.AdmissionAssessments.Dto;
using psms.Admissions.AdmissionInterviews;
using psms.Admissions.AdmissionInterviews.Dto;
using psms.Admissions.Shared;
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
/// <para>
/// One sentence decides where an application stands now, and
/// <see cref="ReviewStepsReader"/> is the only place that says it: the school
/// still owes it a step, or it is ready to decide.
/// </para>
/// </summary>
public class BothStepsCanHappenToOneApplicant_Tests : psmsTestBase
{
    private readonly IAdmissionInterviewAppService _interviews;
    private readonly IAdmissionAssessmentAppService _assessments;
    private readonly ReviewStepsReader _reader;

    private Guid _yearId;
    private Guid _gradeId;

    public BothStepsCanHappenToOneApplicant_Tests()
    {
        _interviews = Resolve<IAdmissionInterviewAppService>();
        _assessments = Resolve<IAdmissionAssessmentAppService>();
        _reader = Resolve<ReviewStepsReader>();
        LoginAsDefaultTenantAdmin();
    }

    // ═══ the entity ═══════════════════════════════════════════════════════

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
    public void An_assessment_can_still_be_set_once_the_interview_is_behind_them()
    {
        var application = UnderReview();

        application.ScheduleInterview();
        application.ReviewStepsMoved(ApplicationStatus.UnderConsideration);

        // This is the throw that stranded APP-003-2026-00008.
        application.ScheduleAssessment();
        application.Status.ShouldBe(ApplicationStatus.AssessmentScheduled);
    }

    [Fact]
    public void And_an_interview_while_the_assessment_is_in_the_diary()
    {
        var application = UnderReview();

        application.ScheduleAssessment();
        application.ScheduleInterview();

        application.Status.ShouldBe(ApplicationStatus.InterviewScheduled);
    }

    [Fact]
    public void Nothing_can_be_arranged_once_the_decision_is_made()
    {
        var application = UnderReview();
        application.MoveToConsideration();
        application.Approve(1);

        Should.Throw<InvalidOperationException>(() => application.ScheduleInterview());
        Should.Throw<InvalidOperationException>(() => application.ScheduleAssessment());
        Should.Throw<InvalidOperationException>(
            () => application.ReviewStepsMoved(ApplicationStatus.UnderReview));
    }

    [Fact]
    public void Nor_before_the_office_has_the_application()
    {
        var application = new Application(
            Guid.NewGuid(), 1, "APP-BOTH-0002", "Ben", "Baloyi",
            new DateTime(2015, 4, 1), Gender.Male,
            Guid.NewGuid(), Guid.NewGuid(), "parent@example.test");

        // Still a draft: nothing to interview about.
        Should.Throw<InvalidOperationException>(() => application.ScheduleAssessment());
    }

    [Fact]
    public void A_step_cannot_leave_an_application_somewhere_a_step_cannot_leave_it()
    {
        // The standing comes from a reader; the entity still refuses to be
        // told something that is not a standing at all.
        var application = UnderReview();
        application.ScheduleInterview();

        Should.Throw<InvalidOperationException>(
            () => application.ReviewStepsMoved(ApplicationStatus.Approved));
        Should.Throw<InvalidOperationException>(
            () => application.ReviewStepsMoved(ApplicationStatus.Draft));
    }

    // ═══ the reader ═══════════════════════════════════════════════════════

    /// <summary>
    /// An applicant on the books, with the school's own answer on whether this
    /// grade is interviewed and assessed. Passing neither means the school has
    /// set nothing at all.
    /// </summary>
    private Guid Applicant(bool? interviewAsked = null, bool? assessmentAsked = null)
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

            if (interviewAsked.HasValue || assessmentAsked.HasValue)
                context.AdmissionSettings.Add(
                    new AdmissionSettings(Guid.NewGuid(), 1, _yearId, 0m)
                    {
                        GradeId = _gradeId,
                        IsInterviewRequired = interviewAsked ?? false,
                        IsAssessmentRequired = assessmentAsked ?? false,
                    });

            context.Applications.Add(application);
        });

        return application.Id;
    }

    private void Interview(Guid applicationId, InterviewStatus status)
        => UsingDbContext(context => context.AdmissionInterviews.Add(
            new AdmissionInterview(Guid.NewGuid(), applicationId,
                DateTime.UtcNow.AddDays(7), new TimeSpan(9, 0, 0), 1, "A Teacher")
            {
                TenantId = 1,
                Status = status,
                CompletedDate = status == InterviewStatus.Scheduled
                    || status == InterviewStatus.Rescheduled
                        ? (DateTime?)null
                        : DateTime.UtcNow,
            }));

    private void Assessment(Guid applicationId, bool marked)
        => UsingDbContext(context => context.AdmissionAssessments.Add(
            new AdmissionAssessment(Guid.NewGuid(), applicationId,
                AdmissionAssessmentType.Placement, DateTime.UtcNow.AddDays(7),
                _gradeId, 1)
            {
                TenantId = 1,
                CompletedDate = marked ? DateTime.UtcNow : (DateTime?)null,
            }));

    private async Task<ApplicationStatus> StandingAsync(Guid applicationId)
    {
        using var uow = Resolve<Abp.Domain.Uow.IUnitOfWorkManager>().Begin();
        var standing = await _reader.StandingAsync(applicationId);
        await uow.CompleteAsync();
        return standing;
    }

    [Fact]
    public async Task A_step_in_the_diary_is_what_the_application_waits_on()
    {
        var applicationId = Applicant(interviewAsked: true, assessmentAsked: true);
        Interview(applicationId, InterviewStatus.Completed);
        Assessment(applicationId, marked: false);

        (await StandingAsync(applicationId)).ShouldBe(ApplicationStatus.AssessmentScheduled);
    }

    [Fact]
    public async Task A_step_the_school_asks_for_and_has_not_had_sends_it_back_to_the_office()
    {
        var applicationId = Applicant(interviewAsked: true, assessmentAsked: true);
        Interview(applicationId, InterviewStatus.Completed);

        // The assessment was never arranged, and this grade sits one.
        (await StandingAsync(applicationId)).ShouldBe(ApplicationStatus.UnderReview);
    }

    [Fact]
    public async Task Everything_the_school_asked_for_having_happened_is_a_decision_to_take()
    {
        var applicationId = Applicant(interviewAsked: true, assessmentAsked: true);
        Interview(applicationId, InterviewStatus.Completed);
        Assessment(applicationId, marked: true);

        (await StandingAsync(applicationId)).ShouldBe(ApplicationStatus.UnderConsideration);
    }

    [Fact]
    public async Task A_step_the_school_never_asked_for_falling_away_takes_nothing_with_it()
    {
        /* The first cut of this change got this wrong. An application already
           waiting for a decision had a clarifying interview booked; the family
           called it off; and it landed on UnderReview — below where it
           started, with Decide and Waitlist both hidden and the cancelled
           interview's own record refusing to let another be arranged. */
        var applicationId = Applicant(interviewAsked: false, assessmentAsked: false);
        Interview(applicationId, InterviewStatus.Cancelled);

        (await StandingAsync(applicationId)).ShouldBe(ApplicationStatus.UnderConsideration);
    }

    [Fact]
    public async Task A_no_show_counts_for_nothing_because_nobody_was_seen()
    {
        var applicationId = Applicant(interviewAsked: true, assessmentAsked: false);
        Interview(applicationId, InterviewStatus.NoShow);

        (await StandingAsync(applicationId)).ShouldBe(ApplicationStatus.UnderReview);
    }

    [Fact]
    public async Task And_silence_in_the_settings_means_the_step_applies()
    {
        /* The same reading the workflow's skip rules take. A school that has
           configured nothing gets a stage somebody has to look at, not a
           stage quietly dropped from its own admissions process. */
        var applicationId = Applicant();

        (await StandingAsync(applicationId)).ShouldBe(ApplicationStatus.UnderReview);
    }

    // ═══ end to end, through the services ═════════════════════════════════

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

    private Task MarkThePaperAsync(Guid assessmentId)
        => _assessments.RecordResultsAsync(assessmentId, new RecordAssessmentResultsDto
        {
            TotalScore = 72,
            MaxScore = 100,
            PassPercentage = 50,
            Feedback = "Placed comfortably for the grade applied for.",
        });

    private Task HoldTheInterviewAsync(Guid interviewId)
        => _interviews.CompleteAsync(interviewId, new CompleteInterviewDto
        {
            Rating = 4,
            Recommended = true,
            Notes = "Settled, articulate, and keen on the science programme.",
        });

    private ApplicationStatus StatusOf(Guid applicationId)
        => UsingDbContext(context => context.Applications
            .Single(a => a.Id == applicationId).Status);

    [Fact]
    public async Task An_assessment_can_be_set_for_an_applicant_already_booked_for_an_interview()
    {
        var applicationId = Applicant(interviewAsked: true, assessmentAsked: true);

        await BookInterviewAsync(applicationId);

        // This refused with "Application must be under review to schedule an
        // assessment", and there was no way back to under review.
        await BookAssessmentAsync(applicationId);

        StatusOf(applicationId).ShouldBe(ApplicationStatus.AssessmentScheduled);
    }

    [Fact]
    public async Task Marking_the_paper_does_not_declare_it_ready_while_the_interview_stands()
    {
        var applicationId = Applicant(interviewAsked: true, assessmentAsked: true);

        await BookInterviewAsync(applicationId);
        var assessment = await BookAssessmentAsync(applicationId);

        await MarkThePaperAsync(assessment.Id);

        StatusOf(applicationId).ShouldBe(ApplicationStatus.InterviewScheduled);
    }

    [Fact]
    public async Task And_the_interview_closes_it_out()
    {
        var applicationId = Applicant(interviewAsked: true, assessmentAsked: true);

        var interview = await BookInterviewAsync(applicationId);
        var assessment = await BookAssessmentAsync(applicationId);

        await MarkThePaperAsync(assessment.Id);
        await HoldTheInterviewAsync(interview.Id);

        // Both steps done: now, and only now, there is a decision to take.
        StatusOf(applicationId).ShouldBe(ApplicationStatus.UnderConsideration);
    }

    [Fact]
    public async Task A_cancelled_interview_leaves_the_assessment_in_the_diary()
    {
        var applicationId = Applicant(interviewAsked: true, assessmentAsked: true);

        // Assessment first, so the interview is what the application shows.
        await BookAssessmentAsync(applicationId);
        var interview = await BookInterviewAsync(applicationId);
        StatusOf(applicationId).ShouldBe(ApplicationStatus.InterviewScheduled);

        await _interviews.CancelAsync(interview.Id, "The family asked to move it.");

        StatusOf(applicationId).ShouldBe(ApplicationStatus.AssessmentScheduled);
    }

    [Fact]
    public async Task Cancelling_an_assessment_the_school_does_not_ask_for_leaves_the_decision_alone()
    {
        var applicationId = Applicant(interviewAsked: true, assessmentAsked: false);

        var interview = await BookInterviewAsync(applicationId);
        var assessment = await BookAssessmentAsync(applicationId);

        await HoldTheInterviewAsync(interview.Id);
        await _assessments.CancelAsync(assessment.Id, "The placement paper is not needed after all.");

        // The interview was the whole of what this grade asks for, and it
        // happened. Back to UnderReview would hide Decide and Waitlist.
        StatusOf(applicationId).ShouldBe(ApplicationStatus.UnderConsideration);
    }

    [Fact]
    public async Task A_no_show_can_be_made_good_and_the_application_gets_out_of_the_office()
    {
        /* The answer to a no-show is UnderReview, and that is only an answer
           if the office can act on it. The duplicate check used to count a
           no-show as "an interview has already been scheduled", so the step
           could not be arranged again, so it could never be held — and the
           application stayed under review for ever, with Decide and Waitlist
           both out of reach. */
        var applicationId = Applicant(interviewAsked: true, assessmentAsked: false);

        var missed = await BookInterviewAsync(applicationId);
        await _interviews.MarkNoShowAsync(missed.Id);
        StatusOf(applicationId).ShouldBe(ApplicationStatus.UnderReview);

        var second = await BookInterviewAsync(applicationId);
        await HoldTheInterviewAsync(second.Id);

        StatusOf(applicationId).ShouldBe(ApplicationStatus.UnderConsideration);
    }

    [Fact]
    public async Task And_so_can_one_the_family_called_off()
    {
        var applicationId = Applicant(interviewAsked: true, assessmentAsked: false);

        var first = await BookInterviewAsync(applicationId);
        await _interviews.CancelAsync(first.Id, "The family asked to move it.");

        var second = await BookInterviewAsync(applicationId);
        await HoldTheInterviewAsync(second.Id);

        StatusOf(applicationId).ShouldBe(ApplicationStatus.UnderConsideration);
    }

    [Fact]
    public async Task An_outcome_can_still_be_recorded_after_the_principal_has_decided()
    {
        /* Scheduling is allowed while an application sits on the decision
           step, so a principal can decide with an interview still in the
           diary. The teacher who then sat through it was met with a bare
           InvalidOperationException — a 500 that rolled their notes back. */
        var applicationId = Applicant(interviewAsked: true, assessmentAsked: false);

        var interview = await BookInterviewAsync(applicationId);

        UsingDbContext(context =>
        {
            var application = context.Applications.Single(a => a.Id == applicationId);
            application.ReviewStepsMoved(ApplicationStatus.UnderConsideration);
            application.Approve(1, "Offered on the strength of the file.");
        });

        await HoldTheInterviewAsync(interview.Id);

        // The outcome is on file and the decision is untouched.
        StatusOf(applicationId).ShouldBe(ApplicationStatus.Approved);
        (await _interviews.GetAsync(interview.Id)).Status.ShouldBe(InterviewStatus.Completed);
    }

    [Fact]
    public async Task A_second_booking_is_told_it_is_a_duplicate_and_not_something_else()
    {
        /* The widened window has to include the step's own scheduled status,
           or the commonest mistake — booking twice — fails the status check
           first and is told the application is not being reviewed, which is
           both confusing and untrue. */
        var applicationId = Applicant(interviewAsked: true, assessmentAsked: true);

        await BookInterviewAsync(applicationId);

        var complaint = await Should.ThrowAsync<Abp.UI.UserFriendlyException>(
            () => BookInterviewAsync(applicationId));

        // The house pattern: the code is the Message, the sentence is Details.
        complaint.Message.ShouldBe(AdmissionsExceptionCodes.InterviewAlreadyScheduled);
    }
}
