using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using S3bthalk.Helpers;
using S3bthalkServiceLayer.DTOs.Payments;
using S3bthalkServiceLayer.Services;

namespace S3bthalkDataAccess.Controllers
{
    /// <summary>
    /// Development-only fake payment endpoints (no real money moves): a simulated charge that
    /// tops up the calling student's wallet, plus the deterministic test cards. Outside the
    /// Development environment every action here returns 404, so the surface cannot be
    /// used — or probed — in production.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class PaymentsDevController(IPaymentService paymentService, IWebHostEnvironment environment) : ControllerBase
    {
        private readonly IPaymentService _paymentService = paymentService ?? throw new ArgumentNullException(nameof(paymentService));
        private readonly IWebHostEnvironment _environment = environment ?? throw new ArgumentNullException(nameof(environment));

        /// <summary>
        /// Runs a fake charge against the bound gateway and, on success, credits the amount to
        /// the calling student's wallet. Development only (404 elsewhere). Declines are 200 with
        /// <c>Succeeded = false</c>; omit the card number for a successful charge.
        /// </summary>
        /// <param name="dto">Amount to charge and the optional test card number.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the charge outcome; 400 invalid amount; 401 anonymous; 403 non-student; 404 outside Development / unknown student; 409 wallet overflow.</returns>
        [HttpPost("charge")]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(409), ProducesResponseType(500)]
        public async Task<ActionResult<FakeChargeResultDTO>> FakeCharge(
            [FromBody] FakeChargeRequestDTO dto, CancellationToken cancellationToken = default)
        {
            if (!_environment.IsDevelopment())
                return NotFound();

            return (await _paymentService.FakeChargeAsync(dto, GetStudentId(), cancellationToken)).ToActionResult();
        }

        /// <summary>
        /// Lists the deterministic test cards for the fake gateway plus its webhook signature.
        /// Development only (404 elsewhere).
        /// </summary>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the test cards; 401 anonymous; 404 outside Development.</returns>
        [HttpGet("test-cards")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(404)]
        public ActionResult<object> GetTestCards(CancellationToken cancellationToken = default)
        {
            if (!_environment.IsDevelopment())
                return NotFound();

            return Ok(new
            {
                cards = new[]
                {
                    new { number = "4242 4242 4242 4242", outcome = "success", failureReason = (string?)null },
                    new { number = "4000 0000 0000 0002", outcome = "declined", failureReason = (string?)"card_declined" },
                    new { number = "4000 0000 0000 9995", outcome = "insufficient_funds", failureReason = (string?)"insufficient_funds" }
                },
                webhookSignature = FakePaymentGateway.WebhookSignature
            });
        }

        // Student id carried by the caller's JWT (null for staff-only tokens), or null when absent/invalid.
        private int? GetStudentId() =>
            int.TryParse(User.FindFirst(TokenService.StudentIdClaim)?.Value, out var id) && id > 0 ? id : null;
    }
}
