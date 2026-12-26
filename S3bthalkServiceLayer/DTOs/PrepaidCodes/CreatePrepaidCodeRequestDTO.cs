using System.ComponentModel.DataAnnotations;

namespace S3bthalkServiceLayer.DTOs.PrepaidCodes
{
    /// <summary>
    /// Staff request to create a prepaid code. The id is assigned by the server (the column has no
    /// identity). Validation mirrors the <c>PrepaidCodes</c> columns: name/number max 50, discount
    /// 0–100 (database CHECK), course/type must exist when supplied.
    /// </summary>
    public class CreatePrepaidCodeRequestDTO
    {
        /// <summary>Display label for the code (required, max 50 chars).</summary>
        [Required, StringLength(50)]
        public string CodeName { get; set; } = null!;

        /// <summary>The redeemable code string (required, max 50 chars, unique).</summary>
        [Required, StringLength(50)]
        public string CodeNumber { get; set; } = null!;

        /// <summary>
        /// Bound course id (<c>Courses.id</c>); omit or 0 for a code that works for any course.
        /// </summary>
        [Range(0, int.MaxValue, ErrorMessage = "CourseId must be 0 (any course) or a positive id.")]
        public int? CourseId { get; set; }

        /// <summary>
        /// Code type id (<c>PrepaidCodesTypes.id</c>); omit or 0 for no type.
        /// </summary>
        [Range(0, int.MaxValue, ErrorMessage = "Type must be 0 (none) or a positive id.")]
        public int? Type { get; set; }

        /// <summary>
        /// Discount percentage 0–100. For free-course codes set <c>GiveFree</c> (the stored
        /// percentage is then normalized to 100).
        /// </summary>
        [Range(0, 100, ErrorMessage = "PercentegeDiscount must be between 0 and 100.")]
        public int PercentegeDiscount { get; set; }

        /// <summary>Whether this code makes the course completely free.</summary>
        public bool GiveFree { get; set; }

        /// <summary>Whether the code starts active. Defaults to active when omitted.</summary>
        public bool? IsActive { get; set; }
    }
}
