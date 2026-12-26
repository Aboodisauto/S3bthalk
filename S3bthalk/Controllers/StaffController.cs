using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using S3bthalk.Helpers;
using S3bthalkServiceLayer.DTOs.Staff;
using S3bthalkServiceLayer.Services;

namespace S3bthalkDataAccess.Controllers
{
    /// <summary>
    /// Staff-side system controls (every action requires a staff caller and is audit-logged):
    /// crediting a student's wallet balance, located by student id or by student code.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class StaffController(IStaffService staffService) : ControllerBase
    {
        /// <summary>
        /// Adds money to a student's wallet balance (staff only) and audits the credit with the
        /// balances before and after.
        /// </summary>
        /// <param name="studentId">The student id from the route.</param>
        /// <param name="dto">Amount to add and an optional reason recorded in the audit log.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the credit receipt; 400 non-positive amount; 401 anonymous; 403 non-staff; 404 unknown student; 409 wallet would exceed the column maximum.</returns>
        [HttpPost("students/{studentId:int}/wallet-credit")]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(409), ProducesResponseType(500)]
        public async Task<ActionResult<WalletCreditResultDTO>> AddWalletBalance(
            int studentId, [FromBody] AddWalletBalanceRequestDTO dto, CancellationToken cancellationToken = default) =>
            (await staffService.AddWalletBalanceAsync(studentId, dto, GetStaffId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Adds money to a student's wallet balance (staff only), locating the student by their
        /// unique student code (e.g. <c>STU-26-000049</c>) instead of their id. Audited exactly
        /// like the by-id credit, with the balances before and after.
        /// </summary>
        /// <param name="studentCode">The student's unique code from the route (case-insensitive).</param>
        /// <param name="dto">Amount to add and an optional reason recorded in the audit log.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the credit receipt; 400 non-positive amount; 401 anonymous; 403 non-staff; 404 unknown student code; 409 wallet would exceed the column maximum.</returns>
        [HttpPost("students/by-code/{studentCode}/wallet-credit")]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(409), ProducesResponseType(500)]
        public async Task<ActionResult<WalletCreditResultDTO>> AddWalletBalanceByStudentCode(
            string studentCode, [FromBody] AddWalletBalanceRequestDTO dto, CancellationToken cancellationToken = default) =>
            (await staffService.AddWalletBalanceByStudentCodeAsync(studentCode, dto, GetStaffId(), cancellationToken)).ToActionResult();

        // Staff id carried by the caller's JWT (null for student tokens), or null when absent/invalid.
        private int? GetStaffId() =>
            int.TryParse(User.FindFirst(TokenService.StaffIdClaim)?.Value, out var id) && id > 0 ? id : null;
    }
}
