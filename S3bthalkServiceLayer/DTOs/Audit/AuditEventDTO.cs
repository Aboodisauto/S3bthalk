namespace S3bthalkServiceLayer.DTOs.Audit
{
    /// <summary>
    /// Event type names stored in <c>AuditLogs.EventType</c>. Centralized so writers (auth service,
    /// audit middleware) and reviewers share one vocabulary.
    /// </summary>
    public static class AuditEventTypes
    {
        /// <summary>A login attempt that passed.</summary>
        public const string LoginSucceeded = "LoginSucceeded";

        /// <summary>A login attempt that was rejected (unknown email, wrong password, inactive staff).</summary>
        public const string LoginFailed = "LoginFailed";

        /// <summary>A request without (valid) authentication reached a protected endpoint (401, non-login).</summary>
        public const string AuthenticationFailed = "AuthenticationFailed";

        /// <summary>An authenticated caller was denied by an authorization policy or service check (403).</summary>
        public const string AuthorizationDenied = "AuthorizationDenied";

        /// <summary>A request rejected by the login rate limiter (429).</summary>
        public const string RateLimited = "RateLimited";

        /// <summary>A new student account was registered.</summary>
        public const string StudentRegistered = "StudentRegistered";
    }

    /// <summary>Outcome names stored in <c>AuditLogs.Outcome</c>.</summary>
    public static class AuditOutcomes
    {
        /// <summary>The attempt succeeded.</summary>
        public const string Success = "Success";

        /// <summary>The attempt failed (bad credentials / unauthenticated / throttled).</summary>
        public const string Failure = "Failure";

        /// <summary>The attempt was authenticated but forbidden.</summary>
        public const string Denied = "Denied";
    }

    /// <summary>
    /// One security event to persist through <c>IAuditService.LogAsync</c>. Strings are truncated to the
    /// <c>AuditLogs</c> column lengths by the audit service; passwords and tokens are never part of an event.
    /// </summary>
    public class AuditEventDTO
    {
        /// <summary>Event kind, one of <see cref="AuditEventTypes"/> (max 50 chars).</summary>
        public string EventType { get; set; } = null!;

        /// <summary>Outcome, one of <see cref="AuditOutcomes"/> (max 20 chars).</summary>
        public string Outcome { get; set; } = null!;

        /// <summary>HTTP status code the client received (or will receive) for this attempt.</summary>
        public int StatusCode { get; set; }

        /// <summary>Machine-readable detail (e.g. UnknownEmail, WrongPassword, InactiveStaff, a policy name); may be null.</summary>
        public string? Reason { get; set; }

        /// <summary><c>People.id</c> of the authenticated/attempted actor when known; null for anonymous attempts.</summary>
        public int? ActorPersonId { get; set; }

        /// <summary>Email snapshot of the actor at event time; may be null.</summary>
        public string? ActorEmail { get; set; }

        /// <summary>Email the login attempt targeted (also when no such person exists); may be null.</summary>
        public string? TargetEmail { get; set; }

        /// <summary>Kind of resource addressed (e.g. Student, Course); may be null.</summary>
        public string? TargetType { get; set; }

        /// <summary>Id of the addressed resource when the route carried one; may be null.</summary>
        public int? TargetId { get; set; }

        /// <summary>Client IP address as seen by the server; may be null when unknown.</summary>
        public string? SourceIp { get; set; }

        /// <summary>Client user-agent header; may be null.</summary>
        public string? UserAgent { get; set; }

        /// <summary>HTTP method of the request.</summary>
        public string HttpMethod { get; set; } = null!;

        /// <summary>Request path including query string.</summary>
        public string RequestPath { get; set; } = null!;

        /// <summary>Free-form extra context (endpoint name, resolved profile ids); never secrets. May be null.</summary>
        public string? Details { get; set; }
    }
}
