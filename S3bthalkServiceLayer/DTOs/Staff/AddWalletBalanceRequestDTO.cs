using System.ComponentModel.DataAnnotations;

namespace S3bthalkServiceLayer.DTOs.Staff
{
    /// <summary>
    /// Staff request to add money to a student's wallet balance.
    /// </summary>
    public class AddWalletBalanceRequestDTO
    {
        /// <summary>
        /// Amount to add (must be positive, stored at the wallet's decimal(10,2) precision;
        /// values are rounded to 2 decimal places, away from zero).
        /// </summary>
        [Range(typeof(decimal), "0.01", "99999999.99", ErrorMessage = "Amount must be greater than zero.")]
        public decimal Amount { get; set; }

        /// <summary>
        /// Optional free-text reason recorded in the audit log (max 200 chars),
        /// e.g. a payment reference or "cash received at center".
        /// </summary>
        [StringLength(200)]
        public string? Reason { get; set; }
    }
}
