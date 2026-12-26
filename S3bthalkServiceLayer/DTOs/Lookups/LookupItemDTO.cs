namespace S3bthalkServiceLayer.DTOs.Lookups
{
    /// <summary>
    /// One seeded lookup row (grade, academic track, payment method) as a flat id/name pair —
    /// everything a filter dropdown or a payment-method picker needs.
    /// </summary>
    public class LookupItemDTO
    {
        /// <summary>The lookup row's id (sent back as a filter or <c>paymentMethodId</c> value).</summary>
        public int Id { get; set; }

        /// <summary>The lookup row's display name.</summary>
        public string Name { get; set; } = null!;
    }
}
