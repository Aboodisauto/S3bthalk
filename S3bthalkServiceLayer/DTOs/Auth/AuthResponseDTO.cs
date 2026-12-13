namespace S3bthalkServiceLayer.DTOs.Auth
{
    // Identity snapshot returned after a successful login, including role ids for the caller.
    public class AuthResponseDTO
    {
        public int? StudentId { get; set; }
        public int? StaffId { get; set; }
        public string AccessToken { get; set; } = null!;
        public string RefreshToken { get; set; } = null!;
        public DateTime ExpiresAt { get; set; }
    }
}
