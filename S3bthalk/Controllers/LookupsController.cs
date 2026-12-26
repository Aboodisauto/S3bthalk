using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using S3bthalk.Helpers;
using S3bthalkServiceLayer.DTOs.Lookups;
using S3bthalkServiceLayer.Services;

namespace S3bthalkDataAccess.Controllers
{
    /// <summary>
    /// Seeded lookup lists (grades, academic tracks, payment methods) as flat id/name pairs,
    /// for catalogue filter dropdowns and the purchase payment-method picker. Any authenticated
    /// caller may read them (the fallback authorization policy applies).
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class LookupsController(ILookupService lookupService) : ControllerBase
    {
        /// <summary>
        /// Lists every grade, in id order.
        /// </summary>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with all grades; 401 anonymous.</returns>
        [HttpGet("grades")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(500)]
        public async Task<ActionResult<List<LookupItemDTO>>> GetGrades(CancellationToken cancellationToken = default) =>
            (await lookupService.GetGradesAsync(cancellationToken)).ToActionResult();

        /// <summary>
        /// Lists every academic track, in id order.
        /// </summary>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with all academic tracks; 401 anonymous.</returns>
        [HttpGet("academic-tracks")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(500)]
        public async Task<ActionResult<List<LookupItemDTO>>> GetAcademicTracks(CancellationToken cancellationToken = default) =>
            (await lookupService.GetAcademicTracksAsync(cancellationToken)).ToActionResult();

        /// <summary>
        /// Lists every payment method, in id order — the ids are what course purchase accepts
        /// as <c>paymentMethodId</c>.
        /// </summary>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with all payment methods; 401 anonymous.</returns>
        [HttpGet("payment-methods")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(500)]
        public async Task<ActionResult<List<LookupItemDTO>>> GetPaymentMethods(CancellationToken cancellationToken = default) =>
            (await lookupService.GetPaymentMethodsAsync(cancellationToken)).ToActionResult();
    }
}
