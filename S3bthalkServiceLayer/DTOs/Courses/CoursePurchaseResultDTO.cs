namespace S3bthalkServiceLayer.DTOs.Courses
{
    /// <summary>
    /// Receipt for a completed course purchase: the created enrollment and what was charged.
    /// </summary>
    public class CoursePurchaseResultDTO
    {
        /// <summary><c>Enrollments.id</c> of the created enrollment.</summary>
        public int EnrollmentId { get; set; }

        /// <summary><c>Students.id</c> of the buyer.</summary>
        public int StudentId { get; set; }

        /// <summary><c>Courses.id</c> that was purchased.</summary>
        public int CourseId { get; set; }

        /// <summary><c>Courses.Name</c>.</summary>
        public string CourseName { get; set; } = null!;

        /// <summary>When the enrollment was created (<c>Enrollments.EnrolledAt</c>).</summary>
        public DateTime EnrolledAt { get; set; }

        /// <summary>Computed expiry (`EnrolledAt + ValidityDays`); null means valid forever.</summary>
        public DateTime? ExpiresAt { get; set; }

        /// <summary><c>Courses.ValidityDays</c>; null means the course never expires.</summary>
        public int? ValidityDays { get; set; }

        /// <summary>Catalog price before any prepaid-code discount (<c>Courses.Price</c>).</summary>
        public decimal OriginalPrice { get; set; }

        /// <summary>Amount actually charged to the wallet after any prepaid-code discount (<c>Enrollments.PaidAmount</c>).</summary>
        public decimal PaidAmount { get; set; }

        /// <summary><c>PaymentMethods.MethodName</c> recorded on the enrollment.</summary>
        public string PaymentMethodName { get; set; } = null!;

        /// <summary>True when a prepaid code was redeemed for this purchase.</summary>
        public bool UsedPrepaidCode { get; set; }

        /// <summary><c>Students.WalletBalance</c> after the purchase deduction.</summary>
        public decimal RemainingWalletBalance { get; set; }
    }
}
