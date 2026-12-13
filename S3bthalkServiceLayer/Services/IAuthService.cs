using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Auth;
using S3bthalkServiceLayer.DTOs.Students;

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

        /// <summary>
        /// Registers a new student account: creates the <c>People</c> row (BCrypt-hashed password) and its
        /// <c>Students</c> profile (<c>pending_otp</c>, Online, wallet 0, code derived from the new person id)
        /// in one transaction, then returns the created student's information.
        /// </summary>
        /// <param name="dto">Registration fields, validated against the <c>People</c>/<c>Students</c> columns and uniqueness rules.</param>
        /// <param name="sourceIpAddress">Client IP recorded in the audit log; may be null when unknown.</param>
        /// <param name="userAgent">Client user-agent recorded in the audit log; may be null.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>
        /// The created student's data; 400 for a future birth date or unknown governate/grade/track,
        /// 409 when email/phone/national number is already registered. No tokens are issued here —
        /// the new student then logs in through the normal login endpoint.
        /// </returns>
        Task<ServiceResult<StudentDataDTO>> RegisterStudentAsync(
            RegisterStudentRequestDTO dto, string? sourceIpAddress = null, string? userAgent = null, CancellationToken cancellationToken = default);
    }
}
