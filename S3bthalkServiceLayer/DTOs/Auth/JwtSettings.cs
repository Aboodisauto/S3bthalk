namespace S3bthalkServiceLayer.DTOs.Auth
{
    // Bound from the "Jwt" section of appsettings.json.
    public class JwtSettings
    {
        public string SecretKey { get; set; } = null!;
        public string Issuer { get; set; } = null!;
        public string Audience { get; set; } = null!;
        public int ExpiryMinutes { get; set; } = 480;
    }
}
