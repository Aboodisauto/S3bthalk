using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using S3bthalk.Helpers;
using S3bthalkServiceLayer.DTOs.PrepaidCodes;
using S3bthalkServiceLayer.Services;

namespace S3bthalkDataAccess.Controllers
{
    /// <summary>
    /// Prepaid-code inspection before purchase, for logged-in students only: whether a code exists,
    /// whether it makes a course completely free or grants a percentage discount, and whether the
    /// calling student has already used it. Checking never redeems a code — redemption happens only
    /// through course purchase.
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

        // Student id carried by the caller's JWT (null for staff-only tokens), or null when absent/invalid.
        private int? GetStudentId() =>
            int.TryParse(User.FindFirst(TokenService.StudentIdClaim)?.Value, out var id) && id > 0 ? id : null;
    }
}
