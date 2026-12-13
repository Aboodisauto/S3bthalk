using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using S3bthalkDataAccess.Models;
using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Audit;
using S3bthalkServiceLayer.Helpers;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Writes and reads the <c>AuditLogs</c> table. Writes are best-effort by design: a failed audit
    /// insert is logged (critical when the database itself is down) and swallowed so authentication and
    /// authorization behavior never depend on the audit trail being writable. Reads are a single
    /// projected, no-tracking, paged query.
    /// </summary>
    public class AuditService(S3bthalkDbContext context, ILogger<AuditService> logger) : IAuditService
    {
        private readonly S3bthalkDbContext _context = context ?? throw new ArgumentNullException(nameof(context));
        private readonly ILogger<AuditService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        /// <summary>The maximum page size accepted by the review endpoint.</summary>
        private const int MaxPageSize = 200;

        /// <summary>
        /// Persists one security event, truncating every string to its column length.
        /// Failures are logged and swallowed — auditing must never break the audited request.
        /// </summary>
        /// <param name="auditEvent">The event to store (never contains passwords or tokens).</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>A completed task when the event is stored (or its loss has been logged).</returns>
        /// <exception cref="ArgumentNullException"><paramref name="auditEvent"/> is <c>null</c>.</exception>
        public async Task LogAsync(AuditEventDTO auditEvent, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(auditEvent);

            try
            {
                _context.AuditLogs.Add(new AuditLog
                {
                    CreatedAt = DateTime.Now,
                    EventType = Truncate(auditEvent.EventType, 50) ?? "Unknown",
                    Outcome = Truncate(auditEvent.Outcome, 20) ?? "Unknown",
                    StatusCode = auditEvent.StatusCode,
                    Reason = Truncate(auditEvent.Reason, 200),
                    ActorPersonId = auditEvent.ActorPersonId,
                    ActorEmail = Truncate(auditEvent.ActorEmail, 50),
                    TargetEmail = Truncate(auditEvent.TargetEmail, 50),
                    TargetType = Truncate(auditEvent.TargetType, 100),
                    TargetId = auditEvent.TargetId,
                    SourceIp = Truncate(auditEvent.SourceIp, 45),
                    UserAgent = Truncate(auditEvent.UserAgent, 500),
                    HttpMethod = Truncate(auditEvent.HttpMethod, 10) ?? "GET",
                    RequestPath = Truncate(auditEvent.RequestPath, 500) ?? "/",
                    Details = Truncate(auditEvent.Details, 1000)
                });
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                // Deliberately swallowed after logging: an audit-write failure (including the database
                // being down, which FailureLogger escalates to Critical) must not fail the audited request.
                // OperationCanceledException lands here too — the caller has gone away, the log line remains.
                FailureLogger.ReportFailure(_logger, "AuditLog", ex);
            }
        }

        /// <summary>
        /// Returns audit rows matching the filters (AND-combined), newest first. Staff only.
        /// </summary>
        /// <param name="filter">Optional event/actor/email/IP/time filters plus paging.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>The requested page, or 400/403/500 failures.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="filter"/> is <c>null</c>.</exception>
        public async Task<ServiceResult<List<AuditLogDTO>>> GetLogsAsync(
            AuditLogFilterDTO filter, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(filter);
            const string operation = "GetAuditLogs";

            if (requestingStaffId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not staff");
                return ServiceResult<List<AuditLogDTO>>.Failure(403, "Only staff members can review the audit log.");
            }
            if (filter.Page < 1 || filter.PageSize < 1 || (filter.From.HasValue && filter.To.HasValue && filter.From.Value > filter.To.Value))
            {
                FailureLogger.ReportRejection(_logger, operation, "invalid paging or time range");
                return ServiceResult<List<AuditLogDTO>>.Failure(400, "Page/pageSize must be positive and From must not be after To.");
            }
            var pageSize = Math.Min(filter.PageSize, MaxPageSize);
            var eventType = Truncate(filter.EventType, 50);
            var targetEmail = Truncate(filter.TargetEmail, 50);
            var sourceIp = Truncate(filter.SourceIp, 45);

            try
            {
                var logs = await _context.AuditLogs
                    .AsNoTracking()
                    .Where(l => (eventType == null || l.EventType == eventType)
                        && (filter.ActorPersonId == null || l.ActorPersonId == filter.ActorPersonId.Value)
                        && (targetEmail == null || l.TargetEmail == targetEmail)
                        && (sourceIp == null || l.SourceIp == sourceIp)
                        && (filter.From == null || l.CreatedAt >= filter.From.Value)
                        && (filter.To == null || l.CreatedAt <= filter.To.Value))
                    .OrderByDescending(l => l.CreatedAt)
                    .ThenByDescending(l => l.Id)
                    .Skip((filter.Page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(l => new AuditLogDTO
                    {
                        Id = l.Id,
                        CreatedAt = l.CreatedAt,
                        EventType = l.EventType,
                        Outcome = l.Outcome,
                        StatusCode = l.StatusCode,
                        Reason = l.Reason,
                        ActorPersonId = l.ActorPersonId,
                        ActorEmail = l.ActorEmail,
                        TargetEmail = l.TargetEmail,
                        TargetType = l.TargetType,
                        TargetId = l.TargetId,
                        SourceIp = l.SourceIp,
                        UserAgent = l.UserAgent,
                        HttpMethod = l.HttpMethod,
                        RequestPath = l.RequestPath,
                        Details = l.Details
                    })
                    .ToListAsync(cancellationToken);

                return ServiceResult<List<AuditLogDTO>>.Success(logs);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<List<AuditLogDTO>>.Failure(500, "Internal server error");
            }
        }

        // Trims a value and caps it at the column length; blank input becomes null (stored as SQL NULL).
        private static string? Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;
            var trimmed = value.Trim();
            return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
        }
    }
}
