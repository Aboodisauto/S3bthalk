using System.ComponentModel.DataAnnotations;

namespace S3bthalkServiceLayer.DTOs.Courses
{
    /// <summary>
    /// Self-purchase of a published course by the calling student. The discounted price
    /// (after an optional prepaid code) is deducted from the student's wallet balance.
    /// </summary>
    public class PurchaseCourseRequestDTO
    {
        /// <summary>Payment method id (<c>PaymentMethods.id</c>) recorded on the enrollment; must exist.</summary>
        [Range(1, int.MaxValue, ErrorMessage = "PaymentMethodId must be a positive id.")]
        public int PaymentMethodId { get; set; }

        /// <summary>
        /// Optional prepaid code number (<c>PrepaidCodes.CodeNumber</c>, max 50 chars). Percentage codes
        /// discount the price, free-course codes make it 0; a course-specific code only works for its course.
        /// Each student may redeem a given code once.
        /// </summary>
        [StringLength(50)]
        public string? PrepaidCodeNumber { get; set; }
    }
}
