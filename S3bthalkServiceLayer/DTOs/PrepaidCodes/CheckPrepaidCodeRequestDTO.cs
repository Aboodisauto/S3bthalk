using System.ComponentModel.DataAnnotations;

namespace S3bthalkServiceLayer.DTOs.PrepaidCodes
{
    /// <summary>
    /// Asks whether a prepaid code exists and what it would do (free course or percentage discount).
    /// Checking never redeems the code — redemption happens only at purchase.
    /// </summary>
    public class CheckPrepaidCodeRequestDTO
    {
        /// <summary>Prepaid code number to check (<c>PrepaidCodes.CodeNumber</c>, max 50 chars).</summary>
        [Required, StringLength(50)]
        public string CodeNumber { get; set; } = null!;

        /// <summary>
        /// Optional course the caller intends to buy (<c>Courses.id</c>). When supplied, course-specific
        /// codes are also validated against it; when omitted, the result just reports the code's own course scope.
        /// </summary>
        [Range(1, int.MaxValue, ErrorMessage = "CourseId must be a positive id.")]
        public int? CourseId { get; set; }
    }
}
