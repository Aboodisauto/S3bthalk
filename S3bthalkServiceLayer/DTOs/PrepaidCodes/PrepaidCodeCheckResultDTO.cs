namespace S3bthalkServiceLayer.DTOs.PrepaidCodes
{
    /// <summary>
    /// Outcome of checking a prepaid code before purchase. A non-existent code is a successful
    /// response with <see cref="Exists"/> false — this endpoint answers questions, it does not fail on them.
    /// </summary>
    public class PrepaidCodeCheckResultDTO
    {
        /// <summary>The code number that was checked (trimmed).</summary>
        public string CodeNumber { get; set; } = null!;

        /// <summary>True when a prepaid code with this number exists.</summary>
        public bool Exists { get; set; }

        /// <summary>True when the code can currently be redeemed by this caller (exists, active, course matches, not yet redeemed by this student).</summary>
        public bool IsValid { get; set; }

        /// <summary>
        /// Machine-readable outcome: <c>Valid</c>, <c>NotFound</c>, <c>Inactive</c>, <c>WrongCourse</c> or <c>AlreadyRedeemed</c>.
        /// </summary>
        public string Reason { get; set; } = null!;

        /// <summary>Human-readable explanation of <see cref="Reason"/> (e.g. the code is already used by this student).</summary>
        public string Message { get; set; } = null!;

        /// <summary>True when the code makes the course completely free (free-course code or 100% discount).</summary>
        public bool IsFree { get; set; }

        /// <summary>Discount percentage this code grants (100 for free codes); 0 when it grants no discount or does not exist.</summary>
        public int DiscountPercentage { get; set; }

        /// <summary>Code type name (<c>PrepaidCodesTypes.TypeName</c>), or null when the code has no type / does not exist.</summary>
        public string? CodeTypeName { get; set; }

        /// <summary>The only course this code works for (<c>PrepaidCodes.CourseID</c>); null means it works for any course.</summary>
        public int? CourseId { get; set; }

        /// <summary>Name of the course this code is bound to; null for any-course codes.</summary>
        public string? CourseName { get; set; }
    }
}
