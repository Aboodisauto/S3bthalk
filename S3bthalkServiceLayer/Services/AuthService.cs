using BCrypt.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using S3bthalkDataAccess.Models;
using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Audit;
using S3bthalkServiceLayer.DTOs.Auth;
using S3bthalkServiceLayer.Helpers;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Authenticates people against <c>People</c> (BCrypt password hashes) and issues
    /// a JWT access token plus a persisted opaque refresh token on success.
    /// </summary>
    public class AuthService(S3bthalkDbContext context, TokenService tokenService, IAuditService auditService, ILogger<AuthService> logger) : IAuthService
    {
        private readonly S3bthalkDbContext _context = context ?? throw new ArgumentNullException(nameof(context));
        private readonly TokenService _tokenService = tokenService ?? throw new ArgumentNullException(nameof(tokenService));
        private readonly IAuditService _auditService = auditService ?? throw new ArgumentNullException(nameof(auditService));
        private readonly ILogger<AuthService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        // Valid-format BCrypt hash used only to spend comparable time when the email does not exist,
        // so login timing does not reveal which emails are registered. The plaintext is never used.
        private const string DummyPasswordHash = "$2a$11$abcdefghijklmnopqrstuuVzvXr4y7o9mKq2w8e1r5t6y0u3i";

        /// <summary>
        /// Verifies the supplied email/password pair and, on success, persists a new refresh token
        /// and returns the access token, refresh token, expiry and resolved student/staff ids.
        /// Business decisions: unknown email, wrong password and inactive staff all return the same
        /// generic 401 (the response never reveals which check failed); a person with several student
        /// profiles resolves to the lowest student id (normally there is exactly one).
        /// </summary>
        /// <param name="dto">Login credentials (validated by the controller's model binding).</param>
        /// <param name="sourceIpAddress">Client IP recorded in the audit log; may be null when unknown.</param>
        /// <param name="userAgent">Client user-agent recorded in the audit log; may be null.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>Success with the tokens, or a failure result mapped to 401/400/409/500 by the caller.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="dto"/> is <c>null</c>.</exception>
        public async Task<ServiceResult<AuthResponseDTO>> LoginAsync(
            LoginRequestDTO dto, string? sourceIpAddress = null, string? userAgent = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(dto);
            const string operation = "Login";

            try
            {
                // Single projected round-trip: only the columns needed for the password check and token claims.
                var person = await _context.People
                    .AsNoTracking()
                    .Where(p => p.Email == dto.Email)
                    .Select(p => new
                    {
                        p.Id,
                        p.Email,
                        p.PasswordHash,
                        // Lowest student id wins when a person somehow has several student profiles.
                        StudentId = p.Students.Min(s => (int?)s.Id),
                        StaffId = p.Staff != null ? (int?)p.Staff.Id : null,
                        StaffType = p.Staff != null ? (int?)p.Staff.StaffType : null,
                        StaffIsActive = p.Staff != null && p.Staff.IsActive
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (person is null)
                {
                    // Burn one BCrypt verification so unknown-email responses take similar time to wrong-password ones.
                    VerifyPassword(dto.Password, DummyPasswordHash);
                    FailureLogger.ReportRejection(_logger, operation, "unknown email");
                    await AuditLoginAsync(AuditOutcomes.Failure, "UnknownEmail", null, null, null, dto.Email, sourceIpAddress, userAgent, cancellationToken);
                    return ServiceResult<AuthResponseDTO>.Failure(401, "Invalid email or password");
                }

                if (person.StaffId is not null && !person.StaffIsActive)
                {
                    FailureLogger.ReportRejection(_logger, operation, "inactive staff account");
                    await AuditLoginAsync(AuditOutcomes.Failure, "InactiveStaff", person.Id, person.Email, null, dto.Email, sourceIpAddress, userAgent, cancellationToken);
                    return ServiceResult<AuthResponseDTO>.Failure(401, "Invalid email or password");
                }

                if (!VerifyPassword(dto.Password, person.PasswordHash))
                {
                    FailureLogger.ReportRejection(_logger, operation, "wrong password");
                    await AuditLoginAsync(AuditOutcomes.Failure, "WrongPassword", person.Id, person.Email, null, dto.Email, sourceIpAddress, userAgent, cancellationToken);
                    return ServiceResult<AuthResponseDTO>.Failure(401, "Invalid email or password");
                }

                var access = _tokenService.CreateAccessToken(
                    person.Id, person.Email!, person.StudentId, person.StaffId, person.StaffType);
                var refresh = _tokenService.CreateRefreshToken();

                _context.RefreshTokens.Add(new RefreshToken
                {
                    PersonId = person.Id,
                    RefreshToken1 = refresh.Token,
                    ExpirationDateTime = refresh.ExpiresAtUtc
                });

                try
                {
                    await _context.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException ex)
                {
                    return DbErrorHelper.Translate<AuthResponseDTO>(ex, _logger, operation);
                }

                var response = new AuthResponseDTO
                {
                    StudentId = person.StudentId,
                    StaffId = person.StaffId,
                    AccessToken = access.Token,
                    RefreshToken = refresh.Token,
                    ExpiresAt = access.ExpiresAtUtc
                };

                await AuditLoginAsync(AuditOutcomes.Success, null, person.Id, person.Email,
                    $"StudentId={person.StudentId?.ToString() ?? "null"};StaffId={person.StaffId?.ToString() ?? "null"}",
                    dto.Email, sourceIpAddress, userAgent, cancellationToken);

                return ServiceResult<AuthResponseDTO>.Success(response);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Infrastructure failures (DB unreachable/timeout/deadlock) are escalated by FailureLogger;
                // the client only ever sees a generic 500 — never a stack trace or SQL detail.
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<AuthResponseDTO>.Failure(500, "Internal server error");
            }
        }

        // Writes one login attempt to the audit log. The detailed reason is recorded for reviewers
        // only — the client always receives the same generic 401, so the log/audit split cannot be
        // used to enumerate accounts. AuditService swallows persistence failures by design.
        private async Task AuditLoginAsync(string outcome, string? reason, int? actorPersonId, string? actorEmail,
            string? details, string attemptedEmail, string? sourceIpAddress, string? userAgent, CancellationToken cancellationToken)
        {
            await _auditService.LogAsync(new AuditEventDTO
            {
                EventType = outcome == AuditOutcomes.Success ? AuditEventTypes.LoginSucceeded : AuditEventTypes.LoginFailed,
                Outcome = outcome,
                StatusCode = outcome == AuditOutcomes.Success ? 200 : 401,
                Reason = reason,
                ActorPersonId = actorPersonId,
                ActorEmail = actorEmail,
                TargetEmail = attemptedEmail,
                SourceIp = sourceIpAddress,
                UserAgent = userAgent,
                HttpMethod = "POST",
                RequestPath = "/api/Auth/login",
                Details = details
            }, cancellationToken);
        }

        // Verifies a plaintext password against a stored BCrypt hash.
        // Returns false (and logs at Error) instead of throwing when the stored hash is not valid BCrypt —
        // e.g. legacy seed rows — so such accounts simply cannot log in.
        private bool VerifyPassword(string password, string? passwordHash)
        {
            if (string.IsNullOrWhiteSpace(passwordHash))
                return false;

            try
            {
                return BCrypt.Net.BCrypt.Verify(password, passwordHash);
            }
            catch (SaltParseException ex)
            {
                _logger.LogError(ex, "Stored password hash is not a valid BCrypt hash; login denied for that account");
                return false;
            }
        }
    }
}
