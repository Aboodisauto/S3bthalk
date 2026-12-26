namespace S3bthalkServiceLayer.DTOs.PrepaidCodes
{
    /// <summary>
    /// One redemption of a prepaid code: the enrollment that used it and the student behind it.
    /// </summary>
    public class PrepaidCodeUsageDTO
    {
        /// <summary><c>Enrollments.id</c> — the purchase that redeemed the code.</summary>
        public int EnrollmentId { get; set; }

        /// <summary><c>Students.id</c> of the redeeming student.</summary>
        public int StudentId { get; set; }

        /// <summary><c>Students.StudentCode</c>.</summary>
        public string StudentCode { get; set; } = null!;

        /// <summary>Student's full name.</summary>
        public string FullName { get; set; } = null!;

        /// <summary>Student's email (<c>People.Email</c>); may be null.</summary>
        public string? Email { get; set; }

        /// <summary><c>Enrollments.CourseID</c> that was bought with the code.</summary>
        public int CourseId { get; set; }

        /// <summary><c>Courses.Name</c> that was bought.</summary>
        public string CourseName { get; set; } = null!;

        /// <summary><c>Enrollments.EnrolledAt</c>.</summary>
        public DateTime EnrolledAt { get; set; }

        /// <summary><c>Enrollments.ExpiresAt</c> as stored; null means valid forever.</summary>
        public DateTime? ExpiresAt { get; set; }

        /// <summary><c>Enrollments.PaidAmount</c> actually charged after the code's discount.</summary>
        public decimal PaidAmount { get; set; }

        /// <summary>Payment method name recorded on the enrollment.</summary>
        public string PaymentMethodName { get; set; } = null!;
    }
}
