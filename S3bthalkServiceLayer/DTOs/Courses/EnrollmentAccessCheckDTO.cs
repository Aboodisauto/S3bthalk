namespace S3bthalkServiceLayer.DTOs.Courses
{
    /// <summary>
    /// Result of checking whether one student's enrollment in one course currently grants access.
    /// A denied check is a successful response with <see cref="HasAccess"/> false and a <see cref="Reason"/>;
    /// only unknown student/course ids are errors (404).
    /// </summary>
    public class EnrollmentAccessCheckDTO
    {
        /// <summary>The student that was checked (<c>Students.id</c>).</summary>
        public int StudentId { get; set; }

        /// <summary>The course that was checked (<c>Courses.id</c>).</summary>
        public int CourseId { get; set; }

        /// <summary><c>Courses.Name</c>.</summary>
        public string CourseName { get; set; } = null!;

        /// <summary>True only when every check passes (active student, published course, active and unexpired enrollment).</summary>
        public bool HasAccess { get; set; }

        /// <summary>
        /// Machine-readable outcome, one of: <c>Active</c>, <c>StudentNotActive</c>, <c>CourseInactive</c>,
        /// <c>NotEnrolled</c>, <c>EnrollmentInactive</c>, <c>Expired</c>.
        /// </summary>
        public string Reason { get; set; } = null!;

        /// <summary><c>Enrollments.EnrolledAt</c>; null when the student is not enrolled in the course.</summary>
        public DateTime? EnrolledAt { get; set; }

        /// <summary>
        /// Computed expiry: <c>EnrolledAt + ValidityDays</c> when the course sets a validity,
        /// otherwise the stored <c>Enrollments.ExpiresAt</c>; null when not enrolled or valid forever.
        /// </summary>
        public DateTime? ExpiresAt { get; set; }

        /// <summary><c>Courses.ValidityDays</c>; null means the course never expires.</summary>
        public int? ValidityDays { get; set; }

        /// <summary>Whole days until <see cref="ExpiresAt"/> (rounded up, 0 when already expired); null when never expires or not enrolled.</summary>
        public int? RemainingDays { get; set; }
    }
}
