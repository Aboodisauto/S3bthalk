namespace S3bthalkServiceLayer.DTOs.PrepaidCodes
{
    /// <summary>
    /// Staff-facing summary of one prepaid code, including how many times it has been redeemed.
    /// </summary>
    public class PrepaidCodeDTO
    {
        /// <summary><c>PrepaidCodes.id</c> (assigned by the server — the column has no identity).</summary>
        public int PrepaidCodeId { get; set; }

        /// <summary><c>PrepaidCodes.CodeName</c> (display label).</summary>
        public string CodeName { get; set; } = null!;

        /// <summary><c>PrepaidCodes.CodeNumber</c> — the redeemable code string. Staff-only views.</summary>
        public string CodeNumber { get; set; } = null!;

        /// <summary><c>PrepaidCodes.CourseID</c>; null means the code works for any course.</summary>
        public int? CourseId { get; set; }

        /// <summary>Name of the bound course; null for any-course codes.</summary>
        public string? CourseName { get; set; }

        /// <summary><c>PrepaidCodes.Type</c> id; may be null.</summary>
        public int? TypeId { get; set; }

        /// <summary>Code type name (<c>PrepaidCodesTypes.TypeName</c>); may be null.</summary>
        public string? TypeName { get; set; }

        /// <summary><c>PrepaidCodes.PercentegeDiscount</c> (0–100); 100 for free-course codes.</summary>
        public int PercentegeDiscount { get; set; }

        /// <summary><c>PrepaidCodes.GiveFree</c> flag.</summary>
        public bool GiveFree { get; set; }

        /// <summary>True when the code makes a course completely free (free flag or 100% discount).</summary>
        public bool IsFree { get; set; }

        /// <summary><c>PrepaidCodes.IsActive</c>; inactive codes cannot be redeemed.</summary>
        public bool IsActive { get; set; }

        /// <summary>
        /// How many times this code has been redeemed — the count of enrollment rows carrying this
        /// code's id (there is no counter column on the code itself).
        /// </summary>
        public int TimesUsed { get; set; }
    }
}
