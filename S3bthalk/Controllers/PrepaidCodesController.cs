using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using S3bthalk.Helpers;
using S3bthalkServiceLayer.DTOs.PrepaidCodes;
using S3bthalkServiceLayer.Services;

namespace S3bthalkDataAccess.Controllers
{
    /// <summary>
    /// Prepaid codes: inspection before purchase, for logged-in students only (whether a code exists,
    /// whether it makes a course completely free or grants a percentage discount, and whether the
    /// calling student has already used it — checking never redeems a code, redemption happens only
    /// through course purchase), plus staff-only code management (create, list, usages, update, remove).
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class PrepaidCodesController(IPrepaidCodeService prepaidCodeService) : ControllerBase
    {
        /// <summary>
        /// Checks a prepaid code by number, optionally against the course the caller intends to buy.
        /// </summary>
        /// <param name="dto">Code number and optional course id.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>
        /// 200 with the check result (Exists/IsValid/IsFree/DiscountPercentage/course scope/Reason/Message —
        /// a missing code is a successful result with Exists=false, and an already-redeemed code says so in the message);
        /// 400 missing code; 401 anonymous; 403 not a logged-in student (e.g. staff token).
        /// </returns>
        [HttpPost("check")]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(500)]
        public async Task<ActionResult<PrepaidCodeCheckResultDTO>> CheckPrepaidCode(
            [FromBody] CheckPrepaidCodeRequestDTO dto, CancellationToken cancellationToken = default) =>
            (await prepaidCodeService.CheckPrepaidCodeAsync(dto, GetStudentId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Creates a prepaid code (staff only). The id is assigned server-side (the column has no
        /// identity) and the code number must be unique; a free code's discount is normalized to 100.
        /// </summary>
        /// <param name="dto">Code fields, validated against the PrepaidCodes columns.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the created code; 400 invalid fields or unknown course/type; 401 anonymous; 403 non-staff; 409 duplicate code number.</returns>
        [HttpPost]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(409), ProducesResponseType(500)]
        public async Task<ActionResult<PrepaidCodeDTO>> CreatePrepaidCode(
            [FromBody] CreatePrepaidCodeRequestDTO dto, CancellationToken cancellationToken = default) =>
            (await prepaidCodeService.CreatePrepaidCodeAsync(dto, GetStaffId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Lists all prepaid codes with redemption counts (staff only), ordered by name, paged.
        /// </summary>
        /// <param name="page">1-based page number (default 1).</param>
        /// <param name="pageSize">Page size, 1–200 (default 50).</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the page of codes; 400 invalid paging; 401 anonymous; 403 non-staff.</returns>
        [HttpGet]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(500)]
        public async Task<ActionResult<List<PrepaidCodeDTO>>> GetPrepaidCodes(
            [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default) =>
            (await prepaidCodeService.GetPrepaidCodesAsync(GetStaffId(), page, pageSize, cancellationToken)).ToActionResult();

        /// <summary>
        /// Lists the students who redeemed a given code (staff only), newest redemption first, paged.
        /// </summary>
        /// <param name="codeId">The prepaid code id from the route.</param>
        /// <param name="page">1-based page number (default 1).</param>
        /// <param name="pageSize">Page size, 1–200 (default 50).</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the redemptions; 400 invalid paging; 401 anonymous; 403 non-staff; 404 unknown code.</returns>
        [HttpGet("{codeId:int}/students")]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(500)]
        public async Task<ActionResult<List<PrepaidCodeUsageDTO>>> GetPrepaidCodeStudents(
            int codeId, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default) =>
            (await prepaidCodeService.GetPrepaidCodeStudentsAsync(codeId, GetStaffId(), page, pageSize, cancellationToken)).ToActionResult();

        /// <summary>
        /// Partially updates a prepaid code (staff only). Omitted/blank fields stay unchanged;
        /// CourseId/Type 0 clears those fields; GiveFree true normalizes the discount to 100.
        /// </summary>
        /// <param name="codeId">The prepaid code id from the route.</param>
        /// <param name="dto">Fields to change, validated against the PrepaidCodes columns.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the updated code; 400 invalid fields or unknown course/type; 401 anonymous; 403 non-staff; 404 unknown code; 409 duplicate code number.</returns>
        [HttpPatch("{codeId:int}")]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(409), ProducesResponseType(500)]
        public async Task<ActionResult<PrepaidCodeDTO>> UpdatePrepaidCode(
            int codeId, [FromBody] UpdatePrepaidCodeRequestDTO dto, CancellationToken cancellationToken = default) =>
            (await prepaidCodeService.UpdatePrepaidCodeAsync(codeId, dto, GetStaffId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Removes a prepaid code (staff only): a never-redeemed code is deleted outright, a redeemed
        /// code is deactivated so enrollment history stays intact. Idempotent for inactive codes.
        /// </summary>
        /// <param name="codeId">The prepaid code id from the route.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 on removal/deactivation; 401 anonymous; 403 non-staff; 404 unknown code.</returns>
        [HttpDelete("{codeId:int}")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(500)]
        public async Task<IActionResult> DeletePrepaidCode(
            int codeId, CancellationToken cancellationToken = default) =>
            (await prepaidCodeService.DeletePrepaidCodeAsync(codeId, GetStaffId(), cancellationToken)).ToActionResult();

        // Student id carried by the caller's JWT (null for staff-only tokens), or null when absent/invalid.
        private int? GetStudentId() =>
            int.TryParse(User.FindFirst(TokenService.StudentIdClaim)?.Value, out var id) && id > 0 ? id : null;

        // Staff id carried by the caller's JWT (null for student tokens), or null when absent/invalid.
        private int? GetStaffId() =>
            int.TryParse(User.FindFirst(TokenService.StaffIdClaim)?.Value, out var id) && id > 0 ? id : null;
    }
}
