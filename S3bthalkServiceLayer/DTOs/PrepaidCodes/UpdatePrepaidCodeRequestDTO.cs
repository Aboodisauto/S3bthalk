using System.ComponentModel.DataAnnotations;

namespace S3bthalkServiceLayer.DTOs.PrepaidCodes
{
    /// <summary>
    /// Partial prepaid-code update (PATCH, staff). Every field is optional: omitted or blank values
    /// leave the stored value unchanged. Clearing a nullable field uses the 0 sentinel —
    /// <c>CourseId: 0</c> makes the code work for any course and <c>Type: 0</c> removes its type —
    /// because null cannot be distinguished from "omitted" in a partial update.
    /// Making a code free (<c>GiveFree: true</c>) normalizes its stored discount to 100.
    /// </summary>
    public class UpdatePrepaidCodeRequestDTO
    {
        /// <summary>New display label (max 50 chars); blank keeps the current name.</summary>
        [StringLength(50)]
        public string? CodeName { get; set; }

        /// <summary>New code number (max 50 chars, unique); blank keeps the current number.</summary>
        [StringLength(50)]
        public string? CodeNumber { get; set; }

        /// <summary>Bound course: a positive id sets it, 0 clears it to any-course, omitting leaves it unchanged.</summary>
        [Range(0, int.MaxValue, ErrorMessage = "CourseId must be 0 (any course) or a positive id.")]
        public int? CourseId { get; set; }

        /// <summary>Code type: a positive id sets it, 0 clears it, omitting leaves it unchanged.</summary>
        [Range(0, int.MaxValue, ErrorMessage = "Type must be 0 (none) or a positive id.")]
        public int? Type { get; set; }

        /// <summary>New discount percentage 0–100.</summary>
        [Range(0, 100, ErrorMessage = "PercentegeDiscount must be between 0 and 100.")]
        public int? PercentegeDiscount { get; set; }

        /// <summary>New free-course flag (true also normalizes the discount to 100).</summary>
        public bool? GiveFree { get; set; }

        /// <summary>New active flag (false deactivates the code without deleting it).</summary>
        public bool? IsActive { get; set; }
    }
}
