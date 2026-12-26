using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using S3bthalkDataAccess.Models;
using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Audit;
using S3bthalkServiceLayer.DTOs.Staff;
using S3bthalkServiceLayer.Helpers;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Staff-side system controls.
    ///
    /// Wallet credits are the only operation here: staff add money to a student's wallet, locating
    /// the student either by id (<c>Students.id</c>) or by student code (<c>Students.StudentCode</c>).
    /// Both entry points share one credit path so the money movement and its audit trail can never
    /// drift apart:
    /// 1. the caller must be staff (checked again here, defense in depth on top of the controller);
    /// 2. the amount is rounded to the wallet's 2-decimal precision and must stay positive;
    /// 3. the credit is one atomic conditional update — it only lands while the stored balance
    ///    still leaves room under the wallet column maximum, so concurrent credits/purchases
    ///    cannot lose an update;
    /// 4. every successful credit is written to the audit log with balances before/after.
    /// </summary>
    public class StaffService(S3bthalkDbContext context, IAuditService auditService, ILogger<StaffService> logger) : IStaffService
    {
        private readonly S3bthalkDbContext _context = context ?? throw new ArgumentNullException(nameof(context));
        private readonly IAuditService _auditService = auditService ?? throw new ArgumentNullException(nameof(auditService));
        private readonly ILogger<StaffService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        // Students.WalletBalance is decimal(10,2): 99999999.99 is the largest storable value.
        private const decimal MaxWalletBalance = 99999999.99m;

        /// <summary>
        /// Adds money to a student's wallet balance (staff only), locating the student by id.
        /// </summary>
        /// <param name="studentId"><c>Students.id</c> to credit (must be positive).</param>
        /// <param name="dto">Amount to add and an optional reason recorded in the audit log.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The credit receipt; 400/403/404/409/500 failures as documented on the interface.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="studentId"/> is not positive.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="dto"/> is <c>null</c>.</exception>
        public async Task<ServiceResult<WalletCreditResultDTO>> AddWalletBalanceAsync(
            int studentId,
            AddWalletBalanceRequestDTO dto,
            int? requestingStaffId,
            CancellationToken cancellationToken = default)
        {
            if (studentId <= 0)
                throw new ArgumentOutOfRangeException(nameof(studentId), studentId, "Student id must be positive.");
            ArgumentNullException.ThrowIfNull(dto);

            var operation = nameof(AddWalletBalanceAsync);
            var rejection = ValidateCreditRequest(dto, requestingStaffId, operation, out var amount);
            if (rejection is not null)
                return rejection;

            try
            {
                // Resolve the student by id, then run the shared credit path.
                var target = await FindStudentTargetByIdAsync(studentId, cancellationToken);
                if (target is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "student not found");
                    return ServiceResult<WalletCreditResultDTO>.Failure(404, "Student not found.");
                }

                return await CreditWalletAsync(
                    target, amount, dto, requestingStaffId!.Value,
                    $"/api/Staff/students/{studentId}/wallet-credit", cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<WalletCreditResultDTO>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Adds money to a student's wallet balance (staff only), locating the student by student code.
        /// </summary>
        /// <param name="studentCode"><c>Students.StudentCode</c> (matched case-insensitively by the database collation).</param>
        /// <param name="dto">Amount to add and an optional reason recorded in the audit log.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The credit receipt; 400/403/404/409/500 failures as documented on the interface.</returns>
        /// <exception cref="ArgumentException"><paramref name="studentCode"/> is null or whitespace.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="dto"/> is <c>null</c>.</exception>
        public async Task<ServiceResult<WalletCreditResultDTO>> AddWalletBalanceByStudentCodeAsync(
            string studentCode,
            AddWalletBalanceRequestDTO dto,
            int? requestingStaffId,
            CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(studentCode);
            ArgumentNullException.ThrowIfNull(dto);

            var operation = nameof(AddWalletBalanceByStudentCodeAsync);
            var rejection = ValidateCreditRequest(dto, requestingStaffId, operation, out var amount);
            if (rejection is not null)
                return rejection;

            try
            {
                // Resolve the student by code, then run the same shared credit path.
                var target = await FindStudentTargetByCodeAsync(studentCode.Trim(), cancellationToken);
                if (target is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "student code not found");
                    return ServiceResult<WalletCreditResultDTO>.Failure(404, "Student not found.");
                }

                return await CreditWalletAsync(
                    target, amount, dto, requestingStaffId!.Value,
                    $"/api/Staff/students/by-code/{target.StudentCode}/wallet-credit", cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<WalletCreditResultDTO>.Failure(500, "Internal server error");
            }
        }

        // The student being credited, resolved up front so the credit path never re-queries identity.
        private sealed record StudentWalletTarget(int StudentId, int PersonId, string StudentCode, decimal WalletBalance);

        // Shared pre-checks for both entry points. Returns the failure result to send back, or null
        // when the request may proceed (with the amount rounded to wallet precision in <paramref name="amount"/>).
        private ServiceResult<WalletCreditResultDTO>? ValidateCreditRequest(
            AddWalletBalanceRequestDTO dto, int? requestingStaffId, string operation, out decimal amount)
        {
            amount = Math.Round(dto.Amount, 2, MidpointRounding.AwayFromZero);

            if (requestingStaffId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not staff");
                return ServiceResult<WalletCreditResultDTO>.Failure(403, "Only staff members can add wallet balance.");
            }
            if (amount <= 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "non-positive amount");
                return ServiceResult<WalletCreditResultDTO>.Failure(400, "Amount must be greater than zero.");
            }

            return null;
        }

        // Looks up the credit target by Students.Id (single projected round-trip, no tracking).
        private Task<StudentWalletTarget?> FindStudentTargetByIdAsync(int studentId, CancellationToken cancellationToken) =>
            _context.Students
                .AsNoTracking()
                .Where(s => s.Id == studentId)
                .Select(s => new StudentWalletTarget(s.Id, s.PersonId, s.StudentCode, s.WalletBalance))
                .FirstOrDefaultAsync(cancellationToken);

        // Looks up the credit target by the unique Students.StudentCode. The database collation
        // matches case-insensitively, so "stu-26-000049" and "STU-26-000049" are the same student.
        private Task<StudentWalletTarget?> FindStudentTargetByCodeAsync(string studentCode, CancellationToken cancellationToken) =>
            _context.Students
                .AsNoTracking()
                .Where(s => s.StudentCode == studentCode)
                .Select(s => new StudentWalletTarget(s.Id, s.PersonId, s.StudentCode, s.WalletBalance))
                .FirstOrDefaultAsync(cancellationToken);

        // The one credit path used by both entry points: atomic conditional update, balance re-read,
        // structured log, audit event, receipt. Returns 409 (instead of throwing) when the stored
        // balance no longer leaves room for the amount; database errors bubble up to the caller.
        private async Task<ServiceResult<WalletCreditResultDTO>> CreditWalletAsync(
            StudentWalletTarget target,
            decimal amount,
            AddWalletBalanceRequestDTO dto,
            int requestingStaffId,
            string requestPath,
            CancellationToken cancellationToken)
        {
            // Atomic credit: only lands while the stored balance still leaves room for the amount.
            var credited = await _context.Students
                .Where(s => s.Id == target.StudentId && s.WalletBalance <= MaxWalletBalance - amount)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.WalletBalance, x => x.WalletBalance + amount), cancellationToken);
            if (credited == 0)
            {
                FailureLogger.ReportRejection(_logger, "CreditWallet", "wallet balance would exceed the column maximum");
                return ServiceResult<WalletCreditResultDTO>.Failure(409, "This credit would exceed the maximum wallet balance.");
            }

            var balanceAfter = await _context.Students
                .AsNoTracking()
                .Where(s => s.Id == target.StudentId)
                .Select(s => (decimal?)s.WalletBalance)
                .FirstOrDefaultAsync(cancellationToken) ?? target.WalletBalance + amount;

            var staffPersonId = await _context.Staff
                .AsNoTracking()
                .Where(s => s.Id == requestingStaffId)
                .Select(s => (int?)s.PersonId)
                .FirstOrDefaultAsync(cancellationToken);

            _logger.LogInformation(
                "Staff {StaffId} credited student {StudentId} ({StudentCode}) wallet by {Amount} (balance {Before} -> {After})",
                requestingStaffId, target.StudentId, target.StudentCode, amount, target.WalletBalance, balanceAfter);

            await _auditService.LogAsync(new AuditEventDTO
            {
                EventType = AuditEventTypes.StaffWalletCredited,
                Outcome = AuditOutcomes.Success,
                StatusCode = 200,
                ActorPersonId = staffPersonId,
                TargetType = "Student",
                TargetId = target.StudentId,
                HttpMethod = "POST",
                RequestPath = requestPath,
                Details = $"StaffId={requestingStaffId};StudentCode={target.StudentCode};Amount={amount};" +
                    $"BalanceBefore={target.WalletBalance};BalanceAfter={balanceAfter};Reason={dto.Reason?.Trim()}"
            }, cancellationToken);

            return ServiceResult<WalletCreditResultDTO>.Success(new WalletCreditResultDTO
            {
                StudentId = target.StudentId,
                AmountCredited = amount,
                BalanceBefore = target.WalletBalance,
                BalanceAfter = balanceAfter,
                CreditedByStaffId = requestingStaffId
            });
        }
    }
}
