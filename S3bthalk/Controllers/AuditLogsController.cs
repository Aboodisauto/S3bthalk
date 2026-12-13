using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using S3bthalk.Helpers;
using S3bthalkServiceLayer.DTOs.Audit;
using S3bthalkServiceLayer.Services;

namespace S3bthalkDataAccess.Controllers
{
    /// <summary>
    /// Staff-only review of the audit log: login successes/failures (brute-force review),
    /// authorization denials and rate-limited requests, newest first, with optional filters.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class AuditLogsController(IAuditService auditService) : ControllerBase
    {
        /// <summary>
        /// Returns one page of audit rows matching the optional filters. Staff role required.
        /// </summary>
        /// <param name="filter">Optional event type, actor, target email, source IP and time-range filters, plus paging.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the page; 400 invalid paging/range; 401 anonymous; 403 non-staff.</returns>
        [HttpGet]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(500)]
        public async Task<ActionResult<List<AuditLogDTO>>> GetAuditLogs(
            [FromQuery] AuditLogFilterDTO filter, CancellationToken cancellationToken = default) =>
            (await auditService.GetLogsAsync(filter, GetStaffId(), cancellationToken)).ToActionResult();

        // Staff id carried by the caller's JWT (null for student tokens), or null when absent/invalid.
        private int? GetStaffId() =>
            int.TryParse(User.FindFirst(TokenService.StaffIdClaim)?.Value, out var id) && id > 0 ? id : null;
    }
}
