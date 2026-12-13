namespace S3bthalkServiceLayer.Helpers
{
    /// <summary>
    /// Single source of truth for enrollment validity, shared by the student and course services.
    /// The computed expiry is <c>EnrolledAt + Courses.ValidityDays</c>; when the course sets no validity
    /// it falls back to the enrollment's stored <c>ExpiresAt</c>, and when that is null too the enrollment
    /// never expires. All timestamps are naive local database datetimes, so callers pass
    /// <see cref="DateTime.Now"/> as <c>now</c> to stay on the database clock.
    /// </summary>
    public static class EnrollmentValidity
    {
        /// <summary>
        /// Computes an enrollment's expiry instant.
        /// </summary>
        /// <param name="enrolledAt"><c>Enrollments.EnrolledAt</c>.</param>
        /// <param name="validityDays"><c>Courses.ValidityDays</c>; null means the course sets no validity window.</param>
        /// <param name="storedExpiresAt"><c>Enrollments.ExpiresAt</c> as stored in the database.</param>
        /// <returns>
        /// <c>EnrolledAt + ValidityDays</c> when validity days are set, otherwise the stored expiry;
        /// <c>null</c> (never expires) when both are null.
        /// </returns>
        public static DateTime? ComputeExpiresAt(DateTime enrolledAt, int? validityDays, DateTime? storedExpiresAt) =>
            validityDays.HasValue ? enrolledAt.AddDays(validityDays.Value) : storedExpiresAt;

        /// <summary>
        /// Determines whether an enrollment currently grants access.
        /// </summary>
        /// <param name="isActive"><c>Enrollments.IsActive</c> flag.</param>
        /// <param name="enrolledAt"><c>Enrollments.EnrolledAt</c>.</param>
        /// <param name="validityDays"><c>Courses.ValidityDays</c>.</param>
        /// <param name="storedExpiresAt"><c>Enrollments.ExpiresAt</c> as stored in the database.</param>
        /// <param name="now">The current instant on the database clock (<see cref="DateTime.Now"/>).</param>
        /// <returns>True when the flag is set and the computed expiry is null or has not passed.</returns>
        public static bool IsCurrentlyValid(bool isActive, DateTime enrolledAt, int? validityDays, DateTime? storedExpiresAt, DateTime now)
        {
            var expiresAt = ComputeExpiresAt(enrolledAt, validityDays, storedExpiresAt);
            return isActive && (expiresAt is null || expiresAt.Value >= now);
        }

        /// <summary>
        /// Computes the whole days remaining before expiry, rounding up so that an enrollment expiring
        /// later today still reports a day left; expired enrollments report 0.
        /// </summary>
        /// <param name="expiresAt">Computed expiry from <see cref="ComputeExpiresAt"/>; null means never expires.</param>
        /// <param name="now">The current instant on the database clock (<see cref="DateTime.Now"/>).</param>
        /// <returns>Whole days remaining (0 when already expired), or <c>null</c> when the enrollment never expires.</returns>
        public static int? RemainingDays(DateTime? expiresAt, DateTime now) =>
            expiresAt is null ? null : Math.Max(0, (int)Math.Ceiling((expiresAt.Value - now).TotalDays));
    }
}
