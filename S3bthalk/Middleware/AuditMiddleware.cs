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
    /// hits on protected endpoints, rate-limited logins) and failed purchase attempts (400/409 on the
    /// purchase route: invalid code/payment method, insufficient wallet, already enrolled), so
    /// forbidden-access and payment-abuse attempts are visible in the audit log regardless of which
    /// layer rejected them. Login outcomes are excluded because <c>AuthService</c> already audits them
    /// with their detailed reason — except 429s, which the rate limiter rejects before the service runs.
    /// Successful purchases are audited by <c>CourseService</c> itself. The response is never modified,
    /// and audit-write failures are logged and swallowed (see <c>AuditService.LogAsync</c>).
    /// Pipeline position: before authentication/authorization, wrapping them plus the rate limiter and
    /// endpoints, because those layers short-circuit rejected requests without calling downstream middleware.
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
        /// 401 (unauthenticated), 403 (forbidden) or 429 (rate limited), or when a purchase
        /// attempt failed with 400/409.
        /// </summary>
        /// <param name="context">The current HTTP context (user already authenticated by earlier middleware).</param>
        /// <returns>A task that completes when the response and any audit write have finished.</returns>
        public async Task InvokeAsync(HttpContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            await _next(context);

            var statusCode = context.Response.StatusCode;

            var path = context.Request.Path.Value ?? "/";

            var isLoginAttempt =
                HttpMethods.IsPost(context.Request.Method)
                && path.Equals("/api/Auth/login", StringComparison.OrdinalIgnoreCase);

            if (isLoginAttempt && statusCode != 429)
                return; // AuthService audits login successes/failures with detailed reasons.

            var isPurchaseAttempt = IsPurchasePath(context.Request.Method, path);

            var isAuditedStatus = statusCode is 401 or 403 or 429;

            var isFailedPurchase =
                isPurchaseAttempt
                && statusCode is 400 or 409;

            if (!isAuditedStatus && !isFailedPurchase)
                return;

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
                    400 => "BadRequest",
                    401 => "Unauthenticated",
                    403 => string.IsNullOrWhiteSpace(policy) ? "Forbidden" : policy,
                    409 => "Conflict",
                    429 => "RateLimited",
                    _ => "Denied"
                };

                string eventType;
                string outcome;

                if (isFailedPurchase)
                {
                    eventType = AuditEventTypes.PurchaseFailed;
                    outcome = AuditOutcomes.Failure;
                }
                else if (statusCode == 401)
                {
                    eventType = AuditEventTypes.AuthenticationFailed;
                    outcome = AuditOutcomes.Failure;
                }
                else if (statusCode == 403)
                {
                    eventType = AuditEventTypes.AuthorizationDenied;
                    outcome = AuditOutcomes.Denied;
                }
                else if (statusCode == 429)
                {
                    eventType = AuditEventTypes.RateLimited;
                    outcome = AuditOutcomes.Failure;
                }
                else
                {
                    eventType = AuditEventTypes.AuthorizationDenied;
                    outcome = AuditOutcomes.Denied;
                }

                await auditService.LogAsync(new AuditEventDTO
                {
                    EventType = eventType,
                    Outcome = outcome,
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

        // True when the request targets POST /api/Courses/{courseId}/purchase.
        private static bool IsPurchasePath(string method, string path)
        {
            if (!HttpMethods.IsPost(method))
                return false;

            var parts = path.Trim('/').Split('/');

            if (parts.Length != 4)
                return false;

            if (!parts[0].Equals("api", StringComparison.OrdinalIgnoreCase))
                return false;

            if (!parts[1].Equals("Courses", StringComparison.OrdinalIgnoreCase))
                return false;

            if (!int.TryParse(parts[2], out _))
                return false;

            return parts[3].Equals("purchase", StringComparison.OrdinalIgnoreCase);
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
