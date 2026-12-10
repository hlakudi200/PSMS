namespace psms.Domain.Admissions.Entities
{
    /// <summary>
    /// What the other half of the review is doing — the assessment when the
    /// interview has just moved, or the interview when the assessment has.
    /// <para>
    /// An applicant can owe both, and an application's status has room for
    /// only one of them, so every move of one step has to be told what the
    /// other is up to. Three answers, not two: "still booked" and "nothing"
    /// were once the only choices, and an assessment cancelled after its
    /// interview had been held read as "nothing" and sent a finished
    /// application back to the office.
    /// </para>
    /// </summary>
    public enum OtherReviewStep
    {
        /// <summary>
        /// There is no other step, or it was cancelled, or nobody came to it —
        /// nothing was learned from it either way.
        /// </summary>
        Nothing = 0,

        /// <summary>In the diary and still to happen.</summary>
        StillBooked = 1,

        /// <summary>Held, with its outcome on file.</summary>
        AlreadyHeld = 2,
    }
}
