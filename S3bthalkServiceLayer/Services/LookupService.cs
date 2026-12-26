using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using S3bthalkDataAccess.Models;
using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Lookups;
using S3bthalkServiceLayer.Helpers;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Read-only seeded lookup lists for filter dropdowns and the purchase payment-method
    /// picker. Each list is one projected, no-tracking query returning flat id/name pairs in
    /// seed (id) order — the order the business presents them in.
    /// </summary>
    public class LookupService(S3bthalkDbContext context, ILogger<LookupService> logger) : ILookupService
    {
        private readonly S3bthalkDbContext _context = context ?? throw new ArgumentNullException(nameof(context));
        private readonly ILogger<LookupService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        /// <summary>Lists every grade (<c>Grades</c>), in id order.</summary>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>All grades as id/name pairs, or a 500 failure.</returns>
        public Task<ServiceResult<List<LookupItemDTO>>> GetGradesAsync(CancellationToken cancellationToken = default) =>
            GetListAsync(
                _context.Grades.AsNoTracking().Select(g => new LookupItemDTO { Id = g.Id, Name = g.GradeName }),
                nameof(GetGradesAsync), cancellationToken);

        /// <summary>Lists every academic track (<c>AcademicTracks</c>), in id order.</summary>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>All academic tracks as id/name pairs, or a 500 failure.</returns>
        public Task<ServiceResult<List<LookupItemDTO>>> GetAcademicTracksAsync(CancellationToken cancellationToken = default) =>
            GetListAsync(
                _context.AcademicTracks.AsNoTracking().Select(t => new LookupItemDTO { Id = t.Id, Name = t.TrackName }),
                nameof(GetAcademicTracksAsync), cancellationToken);

        /// <summary>Lists every payment method (<c>PaymentMethods</c>), in id order.</summary>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>All payment methods as id/name pairs, or a 500 failure.</returns>
        public Task<ServiceResult<List<LookupItemDTO>>> GetPaymentMethodsAsync(CancellationToken cancellationToken = default) =>
            GetListAsync(
                _context.PaymentMethods.AsNoTracking().Select(m => new LookupItemDTO { Id = m.Id, Name = m.MethodName }),
                nameof(GetPaymentMethodsAsync), cancellationToken);

        // Shared execution for the three lists: order by id, materialize, wrap — with the usual
        // cancellation passthrough and failure logging every other service uses.
        private async Task<ServiceResult<List<LookupItemDTO>>> GetListAsync(
            IQueryable<LookupItemDTO> query, string operation, CancellationToken cancellationToken)
        {
            try
            {
                var items = await query.OrderBy(i => i.Id).ToListAsync(cancellationToken);
                return ServiceResult<List<LookupItemDTO>>.Success(items);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<List<LookupItemDTO>>.Failure(500, "Internal server error");
            }
        }
    }
}
