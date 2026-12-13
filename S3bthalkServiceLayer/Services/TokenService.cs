using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using S3bthalkServiceLayer.DTOs.Auth;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// The issued JWT access token and its (UTC) expiry instant.
    /// </summary>
    /// <param name="Token">The signed JWT.</param>
    /// <param name="ExpiresAtUtc">Expiry instant in UTC, matching the <c>exp</c> claim.</param>
    public sealed record AccessTokenResult(string Token, DateTime ExpiresAtUtc);

    /// <summary>
    /// The issued opaque refresh token and its (UTC) expiry instant.
    /// </summary>
    /// <param name="Token">Cryptographically random token stored in <c>RefreshTokens</c>.</param>
    /// <param name="ExpiresAtUtc">Expiry instant in UTC.</param>
    public sealed record RefreshTokenResult(string Token, DateTime ExpiresAtUtc);

    /// <summary>
    /// Creates signed JWT access tokens and opaque refresh tokens from <see cref="JwtSettings"/>.
    /// Claim-type constants are exposed here so authorization handlers and clients share one contract.
    /// Settings are validated in the constructor so a misconfigured deployment fails at startup, not at first login.
    /// </summary>
    public class TokenService
    {
        /// <summary>Claim carrying the authenticated person's id (same value as <c>sub</c>).</summary>
        public const string PersonIdClaim = "PersonId";

        /// <summary>Claim carrying the student's id; present only for student accounts.</summary>
        public const string StudentIdClaim = "StudentId";

        /// <summary>Claim carrying the staff member's id; present only for staff accounts.</summary>
        public const string StaffIdClaim = "StaffId";

        /// <summary>Claim carrying the staff type id (<c>Staff.StaffType</c>); present only for staff accounts.</summary>
        public const string StaffTypeClaim = "StaffType";

        /// <summary>Role claim value issued to student accounts.</summary>
        public const string StudentRole = "Student";

        /// <summary>Role claim value issued to staff accounts.</summary>
        public const string StaffRole = "Staff";

        /// <summary>How long a refresh token stays valid. Stored per-row in <c>RefreshTokens.ExpirationDateTime</c>.</summary>
        public static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(7);

        private readonly JwtSettings _jwt;
        private readonly SymmetricSecurityKey _signingKey;

        /// <summary>
        /// Initializes the service and validates the JWT settings.
        /// </summary>
        /// <param name="options">The JWT options wrapper from DI.</param>
        /// <exception cref="ArgumentNullException"><paramref name="options"/> or its value is <c>null</c>.</exception>
        /// <exception cref="InvalidOperationException">Secret key missing/short, expiry not positive, or issuer/audience missing.</exception>
        public TokenService(IOptions<JwtSettings> options)
        {
            ArgumentNullException.ThrowIfNull(options);
            _jwt = options.Value ?? throw new ArgumentNullException(nameof(options), "Jwt options value is missing.");

            // HS256 needs at least a 256-bit key.
            if (string.IsNullOrWhiteSpace(_jwt.SecretKey) || Encoding.UTF8.GetByteCount(_jwt.SecretKey) < 32)
                throw new InvalidOperationException("Jwt:SecretKey is missing or shorter than 32 bytes (256 bits required for HS256).");
            if (_jwt.ExpiryMinutes <= 0)
                throw new InvalidOperationException("Jwt:ExpiryMinutes must be a positive number of minutes.");
            if (string.IsNullOrWhiteSpace(_jwt.Issuer) || string.IsNullOrWhiteSpace(_jwt.Audience))
                throw new InvalidOperationException("Jwt:Issuer and Jwt:Audience must both be configured.");

            _signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.SecretKey));
        }

        /// <summary>
        /// Creates a signed JWT for an authenticated person.
        /// </summary>
        /// <param name="personId"><c>People.id</c> of the authenticated person (must be positive).</param>
        /// <param name="email">The person's email, embedded as the <c>email</c> claim.</param>
        /// <param name="studentId">Student id when the person has a student profile, otherwise <c>null</c>.</param>
        /// <param name="staffId">Staff id when the person has a staff profile, otherwise <c>null</c>.</param>
        /// <param name="staffType">Staff type id when <paramref name="staffId"/> is present, otherwise <c>null</c>.</param>
        /// <returns>The signed token and its expiry instant (UTC).</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="personId"/> is not positive.</exception>
        /// <exception cref="ArgumentException"><paramref name="email"/> is null or whitespace.</exception>
        public AccessTokenResult CreateAccessToken(int personId, string email, int? studentId, int? staffId, int? staffType)
        {
            if (personId <= 0)
                throw new ArgumentOutOfRangeException(nameof(personId), personId, "Person id must be positive.");
            if (string.IsNullOrWhiteSpace(email))
                throw new ArgumentException("Email must not be null or whitespace.", nameof(email));

            var now = DateTime.UtcNow;
            var expires = now.AddMinutes(_jwt.ExpiryMinutes);

            var claims = new List<Claim>
            {
                new(JwtRegisteredClaimNames.Sub, personId.ToString()),
                new(PersonIdClaim, personId.ToString()),
                new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new(JwtRegisteredClaimNames.Email, email)
            };
            if (studentId is > 0)
            {
                claims.Add(new Claim(StudentIdClaim, studentId.Value.ToString()));
                claims.Add(new Claim(ClaimTypes.Role, StudentRole));
            }
            if (staffId is > 0)
            {
                claims.Add(new Claim(StaffIdClaim, staffId.Value.ToString()));
                claims.Add(new Claim(ClaimTypes.Role, StaffRole));
                if (staffType is > 0)
                    claims.Add(new Claim(StaffTypeClaim, staffType.Value.ToString()));
            }

            var token = new JwtSecurityToken(
                issuer: _jwt.Issuer,
                audience: _jwt.Audience,
                claims: claims,
                notBefore: now,
                expires: expires,
                signingCredentials: new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256));

            return new AccessTokenResult(new JwtSecurityTokenHandler().WriteToken(token), expires);
        }

        /// <summary>
        /// Creates a new opaque refresh token (256 bits of randomness, base64url-encoded).
        /// Persistence is the caller's responsibility (<see cref="AuthService"/> stores it in <c>RefreshTokens</c>).
        /// </summary>
        /// <returns>The token value and its expiry instant (UTC).</returns>
        public RefreshTokenResult CreateRefreshToken()
        {
            var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                .Replace('+', '-').Replace('/', '_').TrimEnd('=');
            return new RefreshTokenResult(token, DateTime.UtcNow.Add(RefreshTokenLifetime));
        }
    }
}
