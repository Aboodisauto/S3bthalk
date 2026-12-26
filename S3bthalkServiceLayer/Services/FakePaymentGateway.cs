namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Deterministic Development-only stand-in for a real payment provider (Paymob/Kashier/Fawry).
    /// The outcome is keyed off well-known test card numbers: omit the card (or use the success
    /// card) to charge successfully, the decline and insufficient-funds cards are refused with
    /// machine-readable reasons. Card numbers are compared digit-only here and never persisted
    /// or logged by callers.
    /// </summary>
    public class FakePaymentGateway : IExternalPaymentGateway
    {
        /// <summary>Fake webhook signature listed by <c>GET /api/PaymentsDev/test-cards</c> (Development only).</summary>
        public const string WebhookSignature = "fake-webhook-signature";

        private const string DeclinedCardNumber = "4000000000000002";
        private const string InsufficientFundsCardNumber = "4000000000009995";

        /// <inheritdoc />
        public string Provider => "Fake";

        /// <summary>
        /// Simulates a charge: the success card (or no card) succeeds; the decline and
        /// insufficient-funds test cards fail with their documented reasons.
        /// </summary>
        /// <param name="request">Amount, optional card number and the caller's unique merchant reference.</param>
        /// <param name="cancellationToken">Token used to cancel the provider call.</param>
        /// <returns>The provider outcome: succeeded flag, status and a provider reference.</returns>
        public Task<GatewayChargeResult> ChargeAsync(GatewayChargeRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var cardNumber = NormalizeCardNumber(request.CardNumber);
            var suffix = Guid.NewGuid().ToString("N");

            if (cardNumber == DeclinedCardNumber)
            {
                return Task.FromResult(new GatewayChargeResult(
                    Provider, $"fake_d_{suffix}", false, "Declined", "card_declined"));
            }
            if (cardNumber == InsufficientFundsCardNumber)
            {
                return Task.FromResult(new GatewayChargeResult(
                    Provider, $"fake_d_{suffix}", false, "Declined", "insufficient_funds"));
            }

            // No card, the success card (4242…), and any other card succeed in the fake gateway.
            return Task.FromResult(new GatewayChargeResult(
                Provider, $"fake_s_{suffix}", true, "Succeeded", null));
        }

        /// <summary>
        /// Verifies the fake webhook: only the documented fake signature is trusted, and the
        /// outcome is read back from the provider reference prefix (<c>fake_s_</c>/<c>fake_d_</c>).
        /// </summary>
        /// <param name="providerRef">Provider transaction/reference identifier from the callback.</param>
        /// <param name="signature">Signature/header value sent by the provider with the callback.</param>
        /// <param name="cancellationToken">Token used to cancel the provider call, if any.</param>
        /// <returns>The parsed outcome, or <c>null</c> when the signature/reference is not trusted.</returns>
        public Task<GatewayChargeResult?> VerifyWebhookAsync(string providerRef, string signature, CancellationToken cancellationToken = default)
        {
            if (!string.Equals(signature, WebhookSignature, StringComparison.Ordinal)
                || string.IsNullOrWhiteSpace(providerRef))
            {
                return Task.FromResult<GatewayChargeResult?>(null);
            }

            if (providerRef.StartsWith("fake_s_", StringComparison.Ordinal))
            {
                return Task.FromResult<GatewayChargeResult?>(
                    new GatewayChargeResult(Provider, providerRef, true, "Succeeded", null));
            }
            if (providerRef.StartsWith("fake_d_", StringComparison.Ordinal))
            {
                return Task.FromResult<GatewayChargeResult?>(
                    DeclinedResult(providerRef));
            }

            return Task.FromResult<GatewayChargeResult?>(null);
        }

        // Strips spaces/dashes and any non-digit separators so test cards match however they were typed.
        private static string NormalizeCardNumber(string? cardNumber) =>
            cardNumber is null ? string.Empty : new string(cardNumber.Where(char.IsDigit).ToArray());

        // Small factory kept separate so the declined-webhook shape is defined in one place.
        private GatewayChargeResult DeclinedResult(string providerRef) =>
            new(Provider, providerRef, false, "Declined", "card_declined");
    }
}
