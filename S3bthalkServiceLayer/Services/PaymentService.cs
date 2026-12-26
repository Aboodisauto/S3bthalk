using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using S3bthalkDataAccess.Models;
using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Audit;
using S3bthalkServiceLayer.DTOs.Payments;
using S3bthalkServiceLayer.Helpers;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Development-only fake payment flow: runs the charge against the bound
    /// <see cref="IExternalPaymentGateway"/> and, on success, credits the calling student's wallet
    /// with one atomic conditional update (the same shape as staff wallet credits). A declined fake
    /// card is a successful result with <c>Succeeded = false</c> and no wallet change. Card numbers
    /// are only ever handed to the gateway — never persisted or logged.
    /// </summary>
    public class PaymentService(
        S3bthalkDbContext context,
        IExternalPaymentGateway paymentGateway,
        IAuditService auditService,
        ILogger<PaymentService> logger) : IPaymentService
    {
        private readonly S3bthalkDbContext _context = context ?? throw new ArgumentNullException(nameof(context));
        private readonly IExternalPaymentGateway _paymentGateway = paymentGateway ?? throw new ArgumentNullException(nameof(paymentGateway));
        private readonly IAuditService _auditService = auditService ?? throw new ArgumentNullException(nameof(auditService));
        private readonly ILogger<PaymentService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        // Students.WalletBalance is decimal(10,2): 99999999.99 is the largest storable value.
        private const decimal MaxWalletBalance = 99999999.99m;

        /// <summary>
        /// Runs a fake charge against the bound gateway and, on success, credits the amount to the
        /// calling student's wallet. Declines are successful results with <c>Succeeded = false</c>.
        /// </summary>
        /// <param name="dto">Amount to charge and the test card number deciding the fake outcome.</param>
        /// <param name="requestingStudentId">Student id from the caller's claims; required here (self top-up only).</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The charge outcome (with the new wallet balance on success), or 400/403/404/409/500 failures.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="dto"/> is <c>null</c>.</exception>
        public async Task<ServiceResult<FakeChargeResultDTO>> FakeChargeAsync(
            FakeChargeRequestDTO dto, int? requestingStudentId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(dto);
            const string operation = "FakeCharge";

            if (requestingStudentId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not a student");
                return ServiceResult<FakeChargeResultDTO>.Failure(403, "Only students can top up their wallet.");
            }

            var amount = Math.Round(dto.Amount, 2, MidpointRounding.AwayFromZero);
            if (amount <= 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "non-positive amount");
                return ServiceResult<FakeChargeResultDTO>.Failure(400, "Amount must be greater than zero.");
            }

            try
            {
                var student = await _context.Students
                    .AsNoTracking()
                    .Where(s => s.Id == requestingStudentId.Value)
                    .Select(s => new { s.Id, s.PersonId, s.WalletBalance })
                    .FirstOrDefaultAsync(cancellationToken);
                if (student is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "student not found");
                    return ServiceResult<FakeChargeResultDTO>.Failure(404, "Student not found.");
                }

                var merchantReference = $"student-{student.Id}-{Guid.NewGuid():N}";
                var charge = await _paymentGateway.ChargeAsync(
                    new GatewayChargeRequest(amount, dto.CardNumber, merchantReference), cancellationToken);

                var result = new FakeChargeResultDTO
                {
                    Provider = charge.Provider,
                    ProviderRef = charge.ProviderRef,
                    Succeeded = charge.Succeeded,
                    Status = charge.Status,
                    FailureReason = charge.FailureReason,
                    Amount = amount,
                    WalletBalanceAfter = null
                };

                if (!charge.Succeeded)
                {
                    _logger.LogInformation(
                        "Fake charge declined for student {StudentId}: provider {Provider}, reason {FailureReason}",
                        student.Id, charge.Provider, charge.FailureReason);
                    return ServiceResult<FakeChargeResultDTO>.Success(result);
                }

                // Same atomic conditional credit as staff top-ups: only while the stored balance
                // still leaves room under the wallet column maximum.
                var credited = await _context.Students
                    .Where(s => s.Id == student.Id && s.WalletBalance <= MaxWalletBalance - amount)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.WalletBalance, x => x.WalletBalance + amount), cancellationToken);
                if (credited == 0)
                {
                    FailureLogger.ReportRejection(_logger, operation, "wallet balance would exceed the column maximum");
                    return ServiceResult<FakeChargeResultDTO>.Failure(409, "This credit would exceed the maximum wallet balance.");
                }

                var balanceAfter = await _context.Students
                    .AsNoTracking()
                    .Where(s => s.Id == student.Id)
                    .Select(s => (decimal?)s.WalletBalance)
                    .FirstOrDefaultAsync(cancellationToken) ?? student.WalletBalance + amount;

                result.WalletBalanceAfter = balanceAfter;

                _logger.LogInformation(
                    "Fake charge succeeded for student {StudentId}: provider {Provider}, ref {ProviderRef}, credited {Amount} (balance {After})",
                    student.Id, charge.Provider, charge.ProviderRef, amount, balanceAfter);

                await _auditService.LogAsync(new AuditEventDTO
                {
                    EventType = AuditEventTypes.FakePaymentCredited,
                    Outcome = AuditOutcomes.Success,
                    StatusCode = 200,
                    ActorPersonId = student.PersonId,
                    TargetType = "Student",
                    TargetId = student.Id,
                    HttpMethod = "POST",
                    RequestPath = "/api/PaymentsDev/charge",
                    Details = $"Provider={charge.Provider};ProviderRef={charge.ProviderRef};Amount={amount};BalanceAfter={balanceAfter}"
                }, cancellationToken);

                return ServiceResult<FakeChargeResultDTO>.Success(result);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<FakeChargeResultDTO>.Failure(500, "Internal server error");
            }
        }
    }
}
