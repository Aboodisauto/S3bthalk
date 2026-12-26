namespace S3bthalkServiceLayer.DTOs.Payments
{
    /// <summary>
    /// Outcome of a Development-only fake charge (successful response even when the simulated
    /// card is declined — <see cref="Succeeded"/> carries the verdict).
    /// </summary>
    public class FakeChargeResultDTO
    {
        /// <summary>Gateway that produced the outcome (<c>Fake</c>).</summary>
        public string Provider { get; set; } = null!;

        /// <summary>Provider reference of the attempt (<c>fake_s_…</c> on success).</summary>
        public string ProviderRef { get; set; } = null!;

        /// <summary>True when the fake charge succeeded and <see cref="WalletBalanceAfter"/> was credited.</summary>
        public bool Succeeded { get; set; }

        /// <summary>Machine-readable status: <c>Succeeded</c>, <c>Declined</c> or <c>Failed</c>.</summary>
        public string Status { get; set; } = null!;

        /// <summary>Machine-readable failure reason (<c>card_declined</c>/<c>insufficient_funds</c>); null on success.</summary>
        public string? FailureReason { get; set; }

        /// <summary>Amount of the attempt, at wallet precision (2 decimal places).</summary>
        public decimal Amount { get; set; }

        /// <summary>Wallet balance after crediting; null when the charge did not succeed.</summary>
        public decimal? WalletBalanceAfter { get; set; }
    }
}
