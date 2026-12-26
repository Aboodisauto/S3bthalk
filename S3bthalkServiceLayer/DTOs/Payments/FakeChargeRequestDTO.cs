using System.ComponentModel.DataAnnotations;

namespace S3bthalkServiceLayer.DTOs.Payments
{
    /// <summary>
    /// Development-only fake payment: "charge this card and top up my wallet".
    /// Sent to the <c>PaymentsDev</c> endpoints, which do not exist outside Development.
    /// </summary>
    public class FakeChargeRequestDTO
    {
        /// <summary>
        /// Amount to add to the wallet (must be positive, stored at the wallet's decimal(10,2)
        /// precision; rounded to 2 decimal places, away from zero).
        /// </summary>
        [Range(typeof(decimal), "0.01", "99999999.99", ErrorMessage = "Amount must be greater than zero.")]
        public decimal Amount { get; set; }

        /// <summary>
        /// Test card number deciding the fake outcome (see <c>GET /api/PaymentsDev/test-cards</c>):
        /// the success card charges, the decline/insufficient-funds cards fail. Omit for success.
        /// Never persisted or logged in full.
        /// </summary>
        [StringLength(32)]
        public string? CardNumber { get; set; }
    }
}
