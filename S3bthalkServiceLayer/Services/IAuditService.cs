using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Audit;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Persists and reviews the <c>AuditLogs</c> security trail: login successes/failures (brute-force
    /// review), authorization denials and rate-limited requests. Writing an audit event must never break
    /// the request being audited, so <see cref="LogAsync"/> logs and swallows persistence failures.
    /// </summary>
    public interface IAuditService
    {
        /// <summary>
        /// Persists one security event. Strings are trimmed and truncated to the column lengths;
        /// on any database failure the error is logged and the call completes normally.
        /// </summary>
        /// <param name="auditEvent">The event to store (never contains passwords or tokens).</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>A completed task when the event is stored (or its loss has been logged).</returns>
        /// <exception cref="ArgumentNullException"><paramref name="auditEvent"/> is <c>null</c>.</exception>
        Task LogAsync(AuditEventDTO auditEvent, CancellationToken cancellationToken = default);

        /// <summary>
        /// Returns audit rows matching the filters, newest first. Staff only.
        /// </summary>
        /// <param name="filter">Optional event/actor/email/IP/time filters plus paging.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>The requested page; 400 for invalid paging/range, 403 for a non-staff caller.</returns>
        Task<ServiceResult<List<AuditLogDTO>>> GetLogsAsync(
            AuditLogFilterDTO filter, int? requestingStaffId, CancellationToken cancellationToken = default);
    }
}
