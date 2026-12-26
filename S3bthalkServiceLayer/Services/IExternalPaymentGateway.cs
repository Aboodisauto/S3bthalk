namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// An external payment provider (Paymob, Kashier, Fawry, …) behind a single seam, so the
    /// payment flow can be developed against <see cref="FakePaymentGateway"/> and later pointed
    /// at a real provider by binding a different implementation in DI — callers never change.
    /// Production code must credit money only from a verified webhook result
    /// (<see cref="VerifyWebhookAsync"/>), never from a client-side redirect/return URL.
    /// </summary>
    public interface IExternalPaymentGateway
    {
        /// <summary>Stable provider name recorded on results/audit (e.g. <c>Fake</c>, <c>Paymob</c>).</summary>
        string Provider { get; }

        /// <summary>
        /// Attempts a charge (or creates a hosted checkout, provider-dependent) for a
        /// server-computed amount. <paramref name="request"/>'s card number is only ever sent to
        /// the provider (real gateways use a hosted page/token so raw card data stays off our
        /// servers); it must never be persisted or logged in full.
        /// </summary>
        /// <param name="request">Amount, optional card number and the caller's unique merchant reference.</param>
        /// <param name="cancellationToken">Token used to cancel the provider call.</param>
        /// <returns>The provider outcome: succeeded flag, status and a provider reference.</returns>
        Task<GatewayChargeResult> ChargeAsync(GatewayChargeRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Verifies a provider webhook/callback signature and parses its outcome.
        /// </summary>
        /// <param name="providerRef">Provider transaction/reference identifier from the callback.</param>
        /// <param name="signature">Signature/header value sent by the provider with the callback.</param>
        /// <param name="cancellationToken">Token used to cancel the provider call, if any.</param>
        /// <returns>The parsed outcome, or <c>null</c> when the signature/reference is not trusted.</returns>
        Task<GatewayChargeResult?> VerifyWebhookAsync(string providerRef, string signature, CancellationToken cancellationToken = default);
    }

    /// <summary>Charge input handed to an <see cref="IExternalPaymentGateway"/>.</summary>
    /// <param name="Amount">Amount to charge, in wallet currency units (2-decimal precision, must be positive).</param>
    /// <param name="CardNumber">Optional card number as entered (may contain spaces/dashes); fake gateways key their outcome off it.</param>
    /// <param name="MerchantReference">Unique caller-side reference (idempotency key) for this attempt.</param>
    public sealed record GatewayChargeRequest(decimal Amount, string? CardNumber, string MerchantReference);

    /// <summary>Outcome reported by an <see cref="IExternalPaymentGateway"/>.</summary>
    /// <param name="Provider">Provider that produced the outcome (see <see cref="IExternalPaymentGateway.Provider"/>).</param>
    /// <param name="ProviderRef">Provider-side transaction/reference identifier.</param>
    /// <param name="Succeeded">True only when the charge actually succeeded (money moved at the provider).</param>
    /// <param name="Status">Machine-readable status: <c>Succeeded</c>, <c>Declined</c> or <c>Failed</c>.</param>
    /// <param name="FailureReason">Machine-readable failure reason when <paramref name="Succeeded"/> is false; otherwise null.</param>
    public sealed record GatewayChargeResult(string Provider, string ProviderRef, bool Succeeded, string Status, string? FailureReason);
}
