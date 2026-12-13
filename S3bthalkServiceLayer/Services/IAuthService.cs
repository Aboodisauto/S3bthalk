using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Auth;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Authenticates people (students and staff) against the <c>People</c> table
    /// and issues JWT access/refresh tokens on success.
    /// </summary>
    public interface IAuthService
    {
        /// <summary>
        /// Verifies the supplied email/password pair.
        /// </summary>
        /// <param name="dto">Login credentials; email max 50 chars, password 8–100 chars (mirrors the <c>People</c> columns).</param>
        /// <param name="sourceIpAddress">Client IP recorded in the audit log; may be null when unknown.</param>
        /// <param name="userAgent">Client user-agent recorded in the audit log; may be null.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>
        /// Success with the access token, refresh token, expiry and resolved student/staff ids;
        /// otherwise a failure result (401 for invalid credentials, 500 for infrastructure errors).
        /// The failure message never reveals whether the email exists. Every attempt (success or
        /// failure) is written to the audit log with its reason and source IP.
        /// </returns>
        Task<ServiceResult<AuthResponseDTO>> LoginAsync(
            LoginRequestDTO dto, string? sourceIpAddress = null, string? userAgent = null, CancellationToken cancellationToken = default);
    }
}
