using System.ComponentModel.DataAnnotations;

namespace S3bthalkServiceLayer.DTOs.Auth
{
    public class LoginRequestDTO
    {
        // People.Email is nvarchar(50) and has a unique index.
        [Required, EmailAddress, StringLength(50)]
        public string Email { get; set; } = null!;

        [Required, StringLength(100, MinimumLength = 8)]
        public string Password { get; set; } = null!;
    }
}
