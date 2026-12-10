using Abp.Dependency;
using Abp.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using psms.Domain.Admissions.Entities;
using psms.Domain.Shared.Enums;
using psms.Workflow.Engine.SkipRules;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace psms.Admissions.Shared;

/// <summary>
/// Where an application stands in the school's own review of it.
/// <para>
/// An applicant can owe both an interview and an assessment — a Grade 5
/// placement usually owes both — and <c>Status</c> has room for only one of
/// them. Every move of one step therefore has to be read against the other,
/// and against what the grade asks for in the first place. That reading was
/// written out by hand at each of the five places a step can move, in two
/// services, with a different idea of the answer at each: an assessment
/// cancelled after its interview had been held sent a finished application
/// back to the office, and an interview booked on an application already
/// waiting for a decision took its decision away when the family called it
/// off.
/// </para>
/// <para>
/// One sentence decides it now, and every one of those five places asks here:
/// <b>an application goes back to the office while the school still owes it a
/// step, and is ready to decide once it does not.</b>
/// </para>
/// </summary>
public class ReviewStepsReader : ITransientDependency
{
    private readonly IRepository<Application, Guid> _applications;
    private readonly IRepository<Domain.Admissions.Entities.AdmissionSettings, Guid> _settings;
    private readonly IRepository<AdmissionInterview, Guid> _interviews;
    private readonly IRepository<AdmissionAssessment, Guid> _assessments;

    public ReviewStepsReader(
        IRepository<Application, Guid> applications,
        IRepository<Domain.Admissions.Entities.AdmissionSettings, Guid> settings,
        IRepository<AdmissionInterview, Guid> interviews,
        IRepository<AdmissionAssessment, Guid> assessments)
    {
        _applications = applications;
        _settings = settings;
        _interviews = interviews;
        _assessments = assessments;
    }

    /// <summary>What one of the two steps is doing.</summary>
    private enum StepState
    {
        /// <summary>Never arranged, cancelled, or nobody came — nothing was learned.</summary>
        Nothing,

        /// <summary>In the diary and still to happen.</summary>
        StillBooked,

        /// <summary>Held, with its outcome on file.</summary>
        Held,
    }

    /// <summary>
    /// Where the application stands now that one of its steps has moved.
    /// Always one of UnderReview, InterviewScheduled, AssessmentScheduled or
    /// UnderConsideration.
    /// </summary>
    public async Task<ApplicationStatus> StandingAsync(Guid applicationId)
    {
        var settings = await AdmissionSettingsLookup
            .ForApplicationAsync(_applications, _settings, applicationId);

        /* Silence is not "no interview needed". The workflow's skip rules read
           a missing configuration as "the step applies" so that a gap in the
           setup surfaces as a stage somebody has to look at, rather than
           quietly removing part of the school's own admissions process. The
           same reading here, or the two would disagree about the same
           application. */
        var interviewAsked = settings?.IsInterviewRequired ?? true;
        var assessmentAsked = settings?.IsAssessmentRequired ?? true;

        var interview = await InterviewStateAsync(applicationId);
        var assessment = await AssessmentStateAsync(applicationId);

        // Something in the diary is what the application is waiting for. The
        // interview reads first only so that two bookings give one answer
        // rather than depending on which was made last.
        if (interview == StepState.StillBooked) return ApplicationStatus.InterviewScheduled;
        if (assessment == StepState.StillBooked) return ApplicationStatus.AssessmentScheduled;

        // Asked for and not held: the office still has something to arrange,
        // so this is not a decision waiting to be taken.
        if (interviewAsked && interview != StepState.Held) return ApplicationStatus.UnderReview;
        if (assessmentAsked && assessment != StepState.Held) return ApplicationStatus.UnderReview;

        return ApplicationStatus.UnderConsideration;
    }

    /// <summary>
    /// A cancelled or no-show interview keeps its row, so its status is what
    /// says which. A no-show counts for nothing: nobody was seen.
    /// </summary>
    private async Task<StepState> InterviewStateAsync(Guid applicationId)
    {
        var statuses = await _interviews.GetAll()
            .Where(i => i.ApplicationId == applicationId)
            .Select(i => i.Status)
            .ToListAsync();

        if (statuses.Any(s => s == InterviewStatus.Scheduled || s == InterviewStatus.Rescheduled))
            return StepState.StillBooked;

        return statuses.Any(s => s == InterviewStatus.Completed)
            ? StepState.Held
            : StepState.Nothing;
    }

    /// <summary>
    /// A cancelled assessment is deleted outright, so a row without a
    /// completion date is one still to be sat and a row with one is marked.
    /// </summary>
    private async Task<StepState> AssessmentStateAsync(Guid applicationId)
    {
        var marked = await _assessments.GetAll()
            .Where(a => a.ApplicationId == applicationId)
            .Select(a => a.CompletedDate)
            .ToListAsync();

        if (marked.Any(d => d == null)) return StepState.StillBooked;

        return marked.Count > 0 ? StepState.Held : StepState.Nothing;
    }
}
