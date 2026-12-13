namespace S3bthalkServiceLayer.DTOs.Students
{
    /// <summary>
    /// One enrollment inside a staff "find student" summary, with its validity computed
    /// from <c>Courses.ValidityDays</c> and <c>Enrollments.EnrolledAt</c>.
    /// </summary>
    public class EnrollmentSummaryDTO
    {
        /// <summary><c>Enrollments.id</c>.</summary>
        public int EnrollmentId { get; set; }

        /// <summary><c>Enrollments.CourseID</c>.</summary>
        public int CourseId { get; set; }

        /// <summary><c>Courses.Name</c>.</summary>
        public string CourseName { get; set; } = null!;

        /// <summary><c>Enrollments.EnrolledAt</c>.</summary>
        public DateTime EnrolledAt { get; set; }

        /// <summary>
        /// Computed expiry: <c>EnrolledAt + Courses.ValidityDays</c> when the course sets a validity,
        /// otherwise the enrollment's stored <c>ExpiresAt</c>; null means "valid forever".
        /// </summary>
        public DateTime? ExpiresAt { get; set; }

        /// <summary><c>Courses.ValidityDays</c>; null means the course never expires.</summary>
        public int? ValidityDays { get; set; }

        /// <summary>The raw <c>Enrollments.IsActive</c> flag from the database.</summary>
        public bool IsActive { get; set; }

        /// <summary>True when <see cref="IsActive"/> is set and <see cref="ExpiresAt"/> has not passed.</summary>
        public bool IsCurrentlyValid { get; set; }

        /// <summary><c>Enrollments.PaidAmount</c>.</summary>
        public decimal PaidAmount { get; set; }

        /// <summary>Name of the payment method (<c>PaymentMethods.MethodName</c>).</summary>
        public string PaymentMethodName { get; set; } = null!;
    }
}
