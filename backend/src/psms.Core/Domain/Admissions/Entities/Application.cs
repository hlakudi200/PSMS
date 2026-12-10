using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;
using psms.Domain.Academic.Entities;
using psms.Domain.Shared.Enums;

namespace psms.Domain.Admissions.Entities
{
    /// <summary>
    /// Represents a school admission application from prospective parents
    /// </summary>
    [Table("Applications")]
    public class Application : FullAuditedEntity<Guid>, IMayHaveTenant, ISoftDelete
    {
        public const int MaxApplicationNumberLength = 50;
        public const int MaxNameLength = 100;
        public const int MaxIdNumberLength = 13;
        public const int MaxPassportNumberLength = 50;
        public const int MaxSchoolNameLength = 200;
        public const int MaxEmailLength = 256;
        public const int MaxReasonLength = 2000;

        /// <summary>
        /// Tenant identifier for multi-tenancy
        /// </summary>
        public int? TenantId { get; set; }

        /// <summary>
        /// Unique application number (format: APP-{TenantId}-{Year}-{Sequence})
        /// </summary>
        [Required]
        [StringLength(MaxApplicationNumberLength)]
        public string ApplicationNumber { get; set; }

        /// <summary>
        /// First name of the prospective student
        /// </summary>
        [Required]
        [StringLength(MaxNameLength)]
        public string ProspectiveStudentFirstName { get; set; }

        /// <summary>
        /// Last name of the prospective student
        /// </summary>
        [Required]
        [StringLength(MaxNameLength)]
        public string ProspectiveStudentLastName { get; set; }

        /// <summary>
        /// Middle name of the prospective student
        /// </summary>
        [StringLength(MaxNameLength)]
        public string ProspectiveStudentMiddleName { get; set; }

        /// <summary>
        /// Date of birth of the prospective student
        /// </summary>
        [Required]
        public DateTime DateOfBirth { get; set; }

        /// <summary>
        /// Gender of the prospective student
        /// </summary>
        [Required]
        public Gender Gender { get; set; }

        /// <summary>
        /// South African ID number (for SA citizens)
        /// </summary>
        [StringLength(MaxIdNumberLength)]
        public string IdNumber { get; set; }

        /// <summary>
        /// Passport number (for non-SA citizens)
        /// </summary>
        [StringLength(MaxPassportNumberLength)]
        public string PassportNumber { get; set; }

        /// <summary>
        /// Indicates if the prospective student is a South African citizen
        /// </summary>
        public bool IsSACitizen { get; set; }

        /// <summary>
        /// Grade the student is applying for
        /// </summary>
        [Required]
        public Guid AppliedGradeId { get; set; }

        /// <summary>
        /// Academic year the application is for (e.g., 2025)
        /// </summary>
        [Required]
        public Guid AcademicYearId { get; set; }

        /// <summary>
        /// Name of previous school attended
        /// </summary>
        [StringLength(MaxSchoolNameLength)]
        public string PreviousSchool { get; set; }

        /// <summary>
        /// Date when application was created
        /// </summary>
        [Required]
        public DateTime ApplicationDate { get; set; }

        /// <summary>
        /// Current status of the application
        /// </summary>
        [Required]
        public ApplicationStatus Status { get; set; }

        /// <summary>
        /// Date when application was submitted
        /// </summary>
        public DateTime? SubmissionDate { get; set; }

        /// <summary>
        /// Date when application was reviewed
        /// </summary>
        public DateTime? ReviewedDate { get; set; }

        /// <summary>
        /// User ID of the reviewer (ABP User.Id is long)
        /// </summary>
        public long? ReviewedByUserId { get; set; }

        /// <summary>
        /// Admission decision
        /// </summary>
        public AdmissionDecision? Decision { get; set; }

        /// <summary>
        /// Reason for the admission decision
        /// </summary>
        [StringLength(MaxReasonLength)]
        public string DecisionReason { get; set; }

        /// <summary>
        /// Date when decision was made
        /// </summary>
        public DateTime? DecisionDate { get; set; }

        /// <summary>
        /// Date when the acceptance offer expires
        /// </summary>
        public DateTime? ExpiryDate { get; set; }

        /// <summary>
        /// When the family said yes to the offer, and null until they have.
        /// <para>
        /// Acceptance used to be inferred from the school's own decision — an
        /// approved application read back as an accepted offer, dated the day
        /// the school decided. The school was shown a consent nobody had given,
        /// and could enrol a child on it. A family saying yes is their act, and
        /// it is recorded here or it has not happened.
        /// </para>
        /// </summary>
        public DateTime? OfferAcceptedDate { get; set; }

        /// <summary>
        /// Who recorded the acceptance: the family themselves, or the member of
        /// staff who took the phone call. Both are legitimate; which one it was
        /// is not something to guess at later.
        /// </summary>
        public long? OfferAcceptedByUserId { get; set; }

        /// <summary>When the family turned the offer down.</summary>
        public DateTime? OfferDeclinedDate { get; set; }

        /// <summary>Why they turned it down, in their words. Optional.</summary>
        [MaxLength(1000)]
        public string OfferDeclineReason { get; set; }

        /// <summary>
        /// Student ID if application was converted to student
        /// </summary>
        public Guid? CreatedStudentId { get; set; }

        /// <summary>
        /// Email address of the applicant (prospective parent)
        /// </summary>
        [Required]
        [StringLength(MaxEmailLength)]
        public string CreatorEmailAddress { get; set; }

        /// <summary>
        /// Concurrency stamp for optimistic concurrency control
        /// </summary>
        [StringLength(40)]
        public string ConcurrencyStamp { get; set; }

        /// <summary>
        /// Soft delete flag
        /// </summary>
        public bool IsDeleted { get; set; }

        // Navigation Properties
        [ForeignKey(nameof(AppliedGradeId))]
        public virtual Grade AppliedGrade { get; set; }

        [ForeignKey(nameof(AcademicYearId))]
        public virtual AcademicYear AcademicYear { get; set; }

        [ForeignKey(nameof(CreatedStudentId))]
        public virtual Student CreatedStudent { get; set; }

        // Collections
        public virtual ICollection<ApplicantParent> ApplicantParents { get; set; }
        public virtual ICollection<ApplicationDocument> ApplicationDocuments { get; set; }
        public virtual ApplicationFee ApplicationFee { get; set; }
        public virtual AdmissionInterview AdmissionInterview { get; set; }
        public virtual AdmissionAssessment AdmissionAssessment { get; set; }
        public virtual Waitlist Waitlist { get; set; }

        /// <summary>
        /// Protected constructor for EF Core
        /// </summary>
        protected Application()
        {
            ApplicantParents = new HashSet<ApplicantParent>();
            ApplicationDocuments = new HashSet<ApplicationDocument>();
        }

        /// <summary>
        /// Public constructor with required parameters
        /// </summary>
        public Application(
            Guid id,
            int? tenantId,
            string applicationNumber,
            string prospectiveStudentFirstName,
            string prospectiveStudentLastName,
            DateTime dateOfBirth,
            Gender gender,
            Guid appliedGradeId,
            Guid academicYearId,
            string creatorEmailAddress) : this()
        {
            Id = id;
            TenantId = tenantId;
            ApplicationNumber = applicationNumber;
            ProspectiveStudentFirstName = prospectiveStudentFirstName;
            ProspectiveStudentLastName = prospectiveStudentLastName;
            DateOfBirth = dateOfBirth;
            Gender = gender;
            AppliedGradeId = appliedGradeId;
            AcademicYearId = academicYearId;
            CreatorEmailAddress = creatorEmailAddress;
            ApplicationDate = DateTime.UtcNow;
            Status = ApplicationStatus.Draft;
            ConcurrencyStamp = Guid.NewGuid().ToString("N");
            IsDeleted = false;
        }

        /// <summary>
        /// Gets the full name of the prospective student
        /// </summary>
        public string GetProspectiveStudentFullName()
        {
            return string.IsNullOrWhiteSpace(ProspectiveStudentMiddleName)
                ? $"{ProspectiveStudentFirstName} {ProspectiveStudentLastName}"
                : $"{ProspectiveStudentFirstName} {ProspectiveStudentMiddleName} {ProspectiveStudentLastName}";
        }

        #region Workflow Methods (ADM-005)

        /// <summary>
        /// Submits the application - moves to PaymentPending (ADM-005)
        /// </summary>
        /// <summary>
        /// The parent has finished filling it in and hands it to the school.
        /// <para>
        /// Where the school charges an application fee, it waits for the money.
        /// Where it does not, it goes straight to review: an application should
        /// never sit in PaymentPending waiting for a payment nobody asked for,
        /// which is where every application landed while submitting had only
        /// one destination.
        /// </para>
        /// </summary>
        public void Submit(bool feeRequired)
        {
            if (Status != ApplicationStatus.Draft)
                throw new InvalidOperationException("Only draft applications can be submitted.");

            Status = feeRequired
                ? ApplicationStatus.PaymentPending
                : ApplicationStatus.UnderReview;

            SubmissionDate = DateTime.UtcNow;
        }

        /// <summary>
        /// Marks payment as received - moves to UnderReview (ADM-006)
        /// </summary>
        public void MarkPaymentReceived()
        {
            if (Status != ApplicationStatus.PaymentPending)
                throw new InvalidOperationException("Application must be in PaymentPending status.");

            Status = ApplicationStatus.UnderReview;
        }

        /// <summary>
        /// Requests additional documents from parent (ADM-008)
        /// </summary>
        public void RequestDocuments()
        {
            if (Status != ApplicationStatus.UnderReview)
                throw new InvalidOperationException("Application must be under review to request documents.");

            Status = ApplicationStatus.DocumentsRequired;
        }

        /// <summary>
        /// Marks documents as complete - returns to UnderReview
        /// </summary>
        public void MarkDocumentsComplete()
        {
            if (Status != ApplicationStatus.DocumentsRequired)
                throw new InvalidOperationException("Application must be in DocumentsRequired status.");

            Status = ApplicationStatus.UnderReview;
        }

        /* An application can owe both an interview and an assessment — a
           Grade 5 placement usually owes both — and Status has room for only
           one of them. Whichever was arranged first took the slot and the
           other became impossible: both Schedule calls refused anything but
           UnderReview, both Complete calls went straight to UnderConsideration,
           and nothing came back. APP-003-2026-00008 sat at the interview step
           of the workflow with no way to reach it.

           So the status follows what is actually outstanding. A step can be
           arranged anywhere in the stretch where the school is still working
           the application out, and finishing one while the other is still
           booked leaves the application showing that other step rather than
           claiming a decision is ready to be taken. */

        /// <summary>
        /// The stretch between the office picking the application up and a
        /// decision being made, where an interview or an assessment can still
        /// be arranged.
        /// </summary>
        private bool IsBeingWorkedOut =>
            Status == ApplicationStatus.UnderReview
            || Status == ApplicationStatus.InterviewScheduled
            || Status == ApplicationStatus.AssessmentScheduled
            || Status == ApplicationStatus.UnderConsideration;

        /// <summary>
        /// True while either step is booked and not yet dealt with. Public
        /// because the services that record an outcome have to ask before
        /// moving the application: a principal can decide while an interview
        /// is still in the diary, and the teacher who sat through it must
        /// still be able to file their notes.
        /// </summary>
        [NotMapped]
        public bool IsWaitingOnAStep =>
            Status == ApplicationStatus.InterviewScheduled
            || Status == ApplicationStatus.AssessmentScheduled;

        /// <summary>
        /// Schedules interview (ADM-012)
        /// </summary>
        public void ScheduleInterview()
        {
            if (!IsBeingWorkedOut)
                throw new InvalidOperationException("An interview can only be arranged while the application is being reviewed.");

            Status = ApplicationStatus.InterviewScheduled;
        }

        /// <summary>
        /// Marks interview as complete. Where the assessment is still in the
        /// diary that is what the application now waits on; otherwise there is
        /// a decision to take.
        /// </summary>
        public void CompleteInterview(OtherReviewStep assessment = OtherReviewStep.Nothing)
        {
            if (!IsWaitingOnAStep)
                throw new InvalidOperationException("Application must have scheduled interview.");

            Status = assessment == OtherReviewStep.StillBooked
                ? ApplicationStatus.AssessmentScheduled
                : ApplicationStatus.UnderConsideration;
        }

        /// <summary>
        /// The interview is not going to happen — cancelled, or nobody came.
        /// Where that leaves the application depends on the assessment.
        /// </summary>
        public void InterviewFellAway(OtherReviewStep assessment = OtherReviewStep.Nothing)
        {
            if (!IsWaitingOnAStep)
                throw new InvalidOperationException("Application is not waiting on an interview.");

            Status = StandingAfterAStepFallsAway(assessment, ApplicationStatus.AssessmentScheduled);
        }

        /// <summary>
        /// Schedules assessment (ADM-015)
        /// </summary>
        public void ScheduleAssessment()
        {
            if (!IsBeingWorkedOut)
                throw new InvalidOperationException("An assessment can only be arranged while the application is being reviewed.");

            Status = ApplicationStatus.AssessmentScheduled;
        }

        /// <summary>
        /// Marks assessment as complete. Where the interview is still in the
        /// diary that is what the application now waits on; otherwise there is
        /// a decision to take.
        /// </summary>
        public void CompleteAssessment(OtherReviewStep interview = OtherReviewStep.Nothing)
        {
            if (!IsWaitingOnAStep)
                throw new InvalidOperationException("Application must have scheduled assessment.");

            Status = interview == OtherReviewStep.StillBooked
                ? ApplicationStatus.InterviewScheduled
                : ApplicationStatus.UnderConsideration;
        }

        /// <summary>
        /// The assessment is not going to happen — cancelled. Where that
        /// leaves the application depends on the interview.
        /// </summary>
        public void AssessmentFellAway(OtherReviewStep interview = OtherReviewStep.Nothing)
        {
            if (!IsWaitingOnAStep)
                throw new InvalidOperationException("Application is not waiting on an assessment.");

            Status = StandingAfterAStepFallsAway(interview, ApplicationStatus.InterviewScheduled);
        }

        /// <summary>
        /// Where a step falling away leaves the application.
        /// <para>
        /// Back to the office only when nothing has been learned. A step that
        /// was held and then had its partner cancelled has finished everything
        /// the school asked for, and sending it back to UnderReview would hide
        /// the decide and waitlist actions, which only ever appear on
        /// UnderConsideration — with the held step's record already on file
        /// refusing to let it be re-arranged.
        /// </para>
        /// </summary>
        private static ApplicationStatus StandingAfterAStepFallsAway(
            OtherReviewStep other, ApplicationStatus otherIsBooked) => other switch
        {
            OtherReviewStep.StillBooked => otherIsBooked,
            OtherReviewStep.AlreadyHeld => ApplicationStatus.UnderConsideration,
            _ => ApplicationStatus.UnderReview,
        };

        /// <summary>
        /// Moves directly to UnderConsideration (when no interview/assessment required)
        /// </summary>
        public void MoveToConsideration()
        {
            if (Status != ApplicationStatus.UnderReview)
                throw new InvalidOperationException("Application must be under review.");

            Status = ApplicationStatus.UnderConsideration;
        }

        /// <summary>
        /// Approves the application (ADM-017, ADM-018)
        /// </summary>
        public void Approve(long reviewedByUserId, string reason = null, int offerExpiryDays = 14)
        {
            if (Status != ApplicationStatus.UnderConsideration)
                throw new InvalidOperationException("Application must be under consideration to approve.");

            Status = ApplicationStatus.Approved;
            Decision = AdmissionDecision.Accepted;
            DecisionReason = reason;
            DecisionDate = DateTime.UtcNow;
            ReviewedByUserId = reviewedByUserId;
            ReviewedDate = DateTime.UtcNow;
            ExpiryDate = DateTime.UtcNow.AddDays(offerExpiryDays);
        }

        /// <summary>
        /// Approves with conditions (ADM-019)
        /// </summary>
        public void ApproveWithConditions(long reviewedByUserId, string conditions, int offerExpiryDays = 14)
        {
            if (Status != ApplicationStatus.UnderConsideration)
                throw new InvalidOperationException("Application must be under consideration to approve.");

            if (string.IsNullOrWhiteSpace(conditions))
                throw new ArgumentException("Conditions must be specified for conditional approval.");

            Status = ApplicationStatus.Approved;
            Decision = AdmissionDecision.ConditionalAcceptance;
            DecisionReason = conditions;
            DecisionDate = DateTime.UtcNow;
            ReviewedByUserId = reviewedByUserId;
            ReviewedDate = DateTime.UtcNow;
            ExpiryDate = DateTime.UtcNow.AddDays(offerExpiryDays);
        }

        /// <summary>
        /// Rejects the application (ADM-020)
        /// </summary>
        public void Reject(long reviewedByUserId, string reason)
        {
            if (Status != ApplicationStatus.UnderConsideration)
                throw new InvalidOperationException("Application must be under consideration to reject.");

            if (string.IsNullOrWhiteSpace(reason) || reason.Length < 50)
                throw new ArgumentException("Rejection reason must be at least 50 characters.");

            Status = ApplicationStatus.Rejected;
            Decision = AdmissionDecision.Rejected;
            DecisionReason = reason;
            DecisionDate = DateTime.UtcNow;
            ReviewedByUserId = reviewedByUserId;
            ReviewedDate = DateTime.UtcNow;
        }

        /// <summary>
        /// Places the application on waitlist (ADM-021)
        /// </summary>
        public void PlaceOnWaitlist(long reviewedByUserId, string reason = null)
        {
            if (Status != ApplicationStatus.UnderConsideration)
                throw new InvalidOperationException("Application must be under consideration to waitlist.");

            Status = ApplicationStatus.Waitlisted;
            Decision = AdmissionDecision.Waitlisted;
            DecisionReason = reason;
            DecisionDate = DateTime.UtcNow;
            ReviewedByUserId = reviewedByUserId;
            ReviewedDate = DateTime.UtcNow;
        }

        /// <summary>
        /// Marks the application as enrolled and links to created student (ADM-026)
        /// </summary>
        public void MarkAsEnrolled(Guid studentId)
        {
            if (Status != ApplicationStatus.Approved)
                throw new InvalidOperationException("Only approved applications can be marked as enrolled.");

            Status = ApplicationStatus.Enrolled;
            CreatedStudentId = studentId;
        }

        /// <summary>
        /// Withdraws the application (ADM-031)
        /// </summary>
        public void Withdraw(string reason = null)
        {
            if (Status == ApplicationStatus.Enrolled)
                throw new InvalidOperationException("Cannot withdraw an enrolled application.");

            if (Status == ApplicationStatus.Withdrawn || Status == ApplicationStatus.Expired)
                throw new InvalidOperationException("Application is already withdrawn or expired.");

            Status = ApplicationStatus.Withdrawn;
            DecisionReason = reason;
        }

        /// <summary>
        /// Reverts application status to UnderReview (when interview/assessment is cancelled)
        /// </summary>
        public void RevertToUnderReview()
        {
            if (Status != ApplicationStatus.InterviewScheduled && Status != ApplicationStatus.AssessmentScheduled)
                throw new InvalidOperationException("Can only revert from InterviewScheduled or AssessmentScheduled.");

            Status = ApplicationStatus.UnderReview;
        }

        /// <summary>
        /// Approves the application from the waitlist (ADM-023)
        /// </summary>
        public void ApproveFromWaitlist(int offerExpiryDays = 14)
        {
            if (Status != ApplicationStatus.Waitlisted)
                throw new InvalidOperationException("Only waitlisted applications can be approved from waitlist.");

            Status = ApplicationStatus.Approved;
            Decision = AdmissionDecision.Accepted;
            ExpiryDate = DateTime.UtcNow.AddDays(offerExpiryDays);
        }

        /// <summary>
        /// The family accepts the place (ADM-025). Recorded, never inferred.
        /// </summary>
        /// <param name="acceptedByUserId">
        /// Whoever entered it — the family on their own screen, or staff taking
        /// their word for it over the phone.
        /// </param>
        public void AcceptOffer(long? acceptedByUserId)
        {
            if (Status != ApplicationStatus.Approved)
                throw new InvalidOperationException("Only an approved application has an offer to accept.");

            if (OfferDeclinedDate.HasValue)
                throw new InvalidOperationException("This offer has already been declined.");

            if (IsOfferExpired())
                throw new InvalidOperationException("The offer has expired.");

            // Saying yes twice is not an error; it does not move the date either.
            if (OfferAcceptedDate.HasValue) return;

            OfferAcceptedDate = DateTime.UtcNow;
            OfferAcceptedByUserId = acceptedByUserId;
        }

        /// <summary>
        /// The family turns the place down (ADM-026). The application ends and
        /// the place goes back to the grade, which is the point of asking.
        /// </summary>
        public void DeclineOffer(string reason = null)
        {
            if (Status != ApplicationStatus.Approved)
                throw new InvalidOperationException("Only an approved application has an offer to decline.");

            if (OfferAcceptedDate.HasValue)
                throw new InvalidOperationException("This offer has already been accepted.");

            OfferDeclinedDate = DateTime.UtcNow;
            OfferDeclineReason = reason;
            Status = ApplicationStatus.Withdrawn;
            DecisionReason = reason;
        }

        /// <summary>
        /// Expires the application (ADM-030)
        /// </summary>
        public void Expire()
        {
            if (Status == ApplicationStatus.Enrolled || Status == ApplicationStatus.Withdrawn || Status == ApplicationStatus.Expired)
                throw new InvalidOperationException("Cannot expire this application.");

            Status = ApplicationStatus.Expired;
        }

        /// <summary>
        /// Extends the offer expiry date (ADM-018) - maximum 1 extension of 7 days
        /// </summary>
        public void ExtendOfferExpiry(int additionalDays = 7)
        {
            if (Status != ApplicationStatus.Approved)
                throw new InvalidOperationException("Can only extend expiry for approved applications.");

            if (additionalDays > 7)
                throw new ArgumentException("Maximum extension is 7 days.");

            ExpiryDate = ExpiryDate?.AddDays(additionalDays) ?? DateTime.UtcNow.AddDays(additionalDays);
        }

        #endregion

        #region Validation Methods

        /// <summary>
        /// Checks if the offer has expired
        /// </summary>
        public bool IsOfferExpired()
        {
            return Status == ApplicationStatus.Approved && ExpiryDate.HasValue && DateTime.UtcNow > ExpiryDate.Value;
        }

        /// <summary>
        /// Checks if application can be submitted
        /// </summary>
        public bool CanSubmit()
        {
            return Status == ApplicationStatus.Draft;
        }

        /// <summary>
        /// Checks if a decision can be made on this application
        /// </summary>
        public bool CanMakeDecision()
        {
            return Status == ApplicationStatus.UnderConsideration;
        }

        #endregion
    }
}
