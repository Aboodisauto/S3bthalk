using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Payments;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Payment flows. For now this hosts only the Development-only fake gateway (see
    /// <see cref="FakePaymentGateway"/>): a simulated charge that tops up the calling student's
    /// wallet through the same atomic update as staff wallet credits, so the browse → pay →
    /// purchase → enroll flow can be tested end to end with no real provider. A production
    /// top-up/checkout flow (provider webhook crediting the wallet) will sit behind the same
    /// <see cref="IExternalPaymentGateway"/> seam.
    /// </summary>
    public interface IPaymentService
    {
        /// <summary>
        /// Runs a fake charge against the bound gateway and, on success, credits the amount to
        /// the calling student's wallet (Development-only surface). A declined/insufficient-funds
        /// fake card is a successful result with <c>Succeeded = false</c> and no wallet change.
        /// </summary>
        /// <param name="dto">Amount to charge and the test card number deciding the fake outcome.</param>
        /// <param name="requestingStudentId">Student id from the caller's claims; required here (self top-up only).</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The charge outcome (with the new wallet balance on success), or 400/403/404/409/500 failures.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="dto"/> is <c>null</c>.</exception>
        Task<ServiceResult<FakeChargeResultDTO>> FakeChargeAsync(
            FakeChargeRequestDTO dto, int? requestingStudentId, CancellationToken cancellationToken = default);
    }
}
