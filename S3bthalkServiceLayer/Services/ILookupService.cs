using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Lookups;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Read-only seeded lookup lists (grades, academic tracks, payment methods) for filter
    /// dropdowns and the purchase payment-method picker. Rows come back in seed (id) order —
    /// the order the business presents them in — as flat id/name pairs.
    /// </summary>
    public interface ILookupService
    {
        /// <summary>Lists every grade (<c>Grades</c>), in id order.</summary>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>All grades as id/name pairs, or a 500 failure.</returns>
        Task<ServiceResult<List<LookupItemDTO>>> GetGradesAsync(CancellationToken cancellationToken = default);

        /// <summary>Lists every academic track (<c>AcademicTracks</c>), in id order.</summary>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>All academic tracks as id/name pairs, or a 500 failure.</returns>
        Task<ServiceResult<List<LookupItemDTO>>> GetAcademicTracksAsync(CancellationToken cancellationToken = default);

        /// <summary>Lists every payment method (<c>PaymentMethods</c>), in id order.</summary>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>All payment methods as id/name pairs, or a 500 failure.</returns>
        Task<ServiceResult<List<LookupItemDTO>>> GetPaymentMethodsAsync(CancellationToken cancellationToken = default);
    }
}
