using System.ComponentModel.DataAnnotations;

namespace S3bthalkServiceLayer.DTOs.Auth
{
    /// <summary>
    /// Self-registration of a new student account (creates the <c>People</c> + <c>Students</c> rows).
    /// Validation mirrors the columns: names max 50, email max 50 and unique, Egyptian phone
    /// (<c>+20…</c> or <c>01…</c>, normalized to <c>+20…</c>), 14-digit national number (unique),
    /// password 8–100 chars (stored only as a BCrypt hash). New students start as
    /// <c>pending_otp</c>, type <c>Online</c>, wallet 0.
    /// </summary>
    public class RegisterStudentRequestDTO
    {
        /// <summary>First name (required, max 50).</summary>
        [Required, StringLength(50)]
        public string FirstName { get; set; } = null!;

        /// <summary>Second name (max 50); may be omitted.</summary>
        [StringLength(50)]
        public string? SecondName { get; set; }

        /// <summary>Third name (max 50); may be omitted.</summary>
        [StringLength(50)]
        public string? ThirdName { get; set; }

        /// <summary>Last name (required, max 50).</summary>
        [Required, StringLength(50)]
        public string LastName { get; set; } = null!;

        /// <summary>Login email (required, unique, max 50).</summary>
        [Required, EmailAddress, StringLength(50)]
        public string Email { get; set; } = null!;

        /// <summary>Plain password at registration only (8–100 chars); never stored or returned — BCrypt-hashed immediately.</summary>
        [Required, StringLength(100, MinimumLength = 8)]
        public string Password { get; set; } = null!;

        /// <summary>Egyptian phone: <c>+20</c> followed by 10 digits, or <c>01</c> followed by 9 digits (normalized to <c>+20…</c>).</summary>
        [Required, RegularExpression(@"^(\+20|0)1\d{9}$", ErrorMessage = "PhoneNumber must be an Egyptian number (+20xxxxxxxxxx or 01xxxxxxxxx).")]
        public string PhoneNumber { get; set; } = null!;

        /// <summary>National number: exactly 14 digits, unique.</summary>
        [Required, RegularExpression(@"^\d{14}$", ErrorMessage = "NationalNumber must be exactly 14 digits.")]
        public string NationalNumber { get; set; } = null!;

        /// <summary>Address (max 100); may be omitted.</summary>
        [StringLength(100)]
        public string? Address { get; set; }

        /// <summary>Birth date; when supplied it must not be in the future.</summary>
        public DateTime? BirthDate { get; set; }

        /// <summary>Governate id (<c>Governate.id</c>); must exist.</summary>
        [Range(1, int.MaxValue, ErrorMessage = "GovernateId must be a positive id.")]
        public int GovernateId { get; set; }

        /// <summary>Parent phone (Egyptian format as above); stored on the student profile.</summary>
        [Required, RegularExpression(@"^(\+20|0)1\d{9}$", ErrorMessage = "ParentPhoneNumber must be an Egyptian number (+20xxxxxxxxxx or 01xxxxxxxxx).")]
        public string ParentPhoneNumber { get; set; } = null!;

        /// <summary>Grade id (<c>Grades.id</c>); must exist.</summary>
        [Range(1, int.MaxValue, ErrorMessage = "Grade must be a positive id.")]
        public int Grade { get; set; }

        /// <summary>Academic track id (<c>AcademicTracks.id</c>); must exist.</summary>
        [Range(1, int.MaxValue, ErrorMessage = "AcademicTrack must be a positive id.")]
        public int AcademicTrack { get; set; }
    }
}
