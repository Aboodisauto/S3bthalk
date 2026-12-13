using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using S3bthalkServiceLayer.DTOs.Audit;
using S3bthalkServiceLayer.Helpers;
using S3bthalkServiceLayer.Services;

namespace S3bthalk.Middleware
{
    /// <summary>
    /// Records denied requests that never reach a service (authorization-policy denials, anonymous
    /// hits on protected endpoints, rate-limited logins) so forbidden-access attempts are visible in
    /// the audit log regardless of which layer rejected them. Login outcomes are excluded because
    /// <c>AuthService</c> already audits them with their detailed reason — except 429s, which the rate
    /// limiter rejects before the service runs. The response is never modified, and audit-write
    /// failures are logged and swallowed (see <c>AuditService.LogAsync</c>).
    /// Pipeline position: after authentication/authorization, wrapping the rate limiter and endpoints.
    /// </summary>
    public sealed class AuditMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<AuditMiddleware> _logger;

        /// <summary>
        /// Initializes the middleware.
        /// </summary>
        /// <param name="next">The next pipeline stage.</param>
        /// <param name="logger">Logger for audit-capture failures.</param>
        /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
        public AuditMiddleware(RequestDelegate next, ILogger<AuditMiddleware> logger)
        {
            ArgumentNullException.ThrowIfNull(next);
            ArgumentNullException.ThrowIfNull(logger);
            _next = next;
            _logger = logger;
        }

        /// <summary>
        /// Runs the rest of the pipeline, then audits the request when it was rejected with
        /// 401 (unauthenticated), 403 (forbidden) or 429 (rate limited).
        /// </summary>
        /// <param name="context">The current HTTP context (user already authenticated by earlier middleware).</param>
        /// <returns>A task that completes when the response and any audit write have finished.</returns>
        public async Task InvokeAsync(HttpContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            await _next(context);

            var statusCode = context.Response.StatusCode;
            if (statusCode is not (401 or 403 or 429))
                return;

            var path = context.Request.Path.Value ?? "/";
            var isLoginAttempt = HttpMethods.IsPost(context.Request.Method)
                && path.Equals("/api/Auth/login", StringComparison.OrdinalIgnoreCase);
            if (isLoginAttempt && statusCode != 429)
                return; // AuthService audits login successes/failures with detailed reasons.

            try
            {
                var auditService = context.RequestServices.GetRequiredService<IAuditService>();
                var user = context.User;
                var endpoint = context.GetEndpoint();

                var routeValues = context.Request.RouteValues;
                string? targetType = null;
                int? targetId = null;
                if (routeValues.TryGetValue("studentId", out var studentValue) && int.TryParse(studentValue?.ToString(), out var studentId))
                {
                    targetType = "Student";
                    targetId = studentId;
                }
                else if (routeValues.TryGetValue("courseId", out var courseValue) && int.TryParse(courseValue?.ToString(), out var courseId))
                {
                    targetType = "Course";
                    targetId = courseId;
                }

                var policy = endpoint?.Metadata.GetMetadata<IAuthorizeData>()?.Policy;
                var reason = statusCode switch
                {
                    401 => "Unauthenticated",
                    403 => string.IsNullOrWhiteSpace(policy) ? "Forbidden" : policy,
                    429 => "RateLimited",
                    _ => "Denied"
                };

                await auditService.LogAsync(new AuditEventDTO
                {
                    EventType = statusCode switch
                    {
                        401 => AuditEventTypes.AuthenticationFailed,
                        403 => AuditEventTypes.AuthorizationDenied,
                        429 => AuditEventTypes.RateLimited,
                        _ => AuditEventTypes.AuthorizationDenied
                    },
                    Outcome = statusCode == 403 ? AuditOutcomes.Denied : AuditOutcomes.Failure,
                    StatusCode = statusCode,
                    Reason = reason,
                    ActorPersonId = ParseClaim(user, TokenService.PersonIdClaim)
                        ?? ParseClaim(user, ClaimTypes.NameIdentifier)
                        ?? ParseClaim(user, "sub"),
                    ActorEmail = FirstClaimValue(user, ClaimTypes.Email, "email"),
                    TargetType = targetType,
                    TargetId = targetId,
                    SourceIp = context.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = context.Request.Headers.UserAgent.ToString(),
                    HttpMethod = context.Request.Method,
                    RequestPath = path + context.Request.QueryString.Value,
                    Details = $"Endpoint={endpoint?.DisplayName ?? "unknown"}"
                        + $";StudentIdClaim={FirstClaimValue(user, TokenService.StudentIdClaim) ?? "null"}"
                        + $";StaffIdClaim={FirstClaimValue(user, TokenService.StaffIdClaim) ?? "null"}"
                }, CancellationToken.None);
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, "AuditMiddleware", ex);
            }
        }

        // Parses a positive integer claim, or null when absent/invalid.
        private static int? ParseClaim(ClaimsPrincipal user, string claimType) =>
            int.TryParse(user.FindFirst(claimType)?.Value, out var id) && id > 0 ? id : null;

        // Returns the first present claim value among the given claim types, or null.
        private static string? FirstClaimValue(ClaimsPrincipal user, params string[] claimTypes)
        {
            foreach (var claimType in claimTypes)
            {
                var value = user.FindFirst(claimType)?.Value;
                if (!string.IsNullOrWhiteSpace(value))
                    return value;
            }
            return null;
        }
    }
}
