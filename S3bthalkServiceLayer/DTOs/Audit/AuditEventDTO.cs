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

        /// <summary>A course purchase completed (wallet charged at most the discounted price, enrollment created).</summary>
        public const string CoursePurchased = "CoursePurchased";

        /// <summary>A purchase attempt was rejected (invalid code/payment method, insufficient wallet, already enrolled, inactive student/course).</summary>
        public const string PurchaseFailed = "PurchaseFailed";

        /// <summary>Staff changed course fields (details list old → new values).</summary>
        public const string CourseUpdated = "CourseUpdated";

        /// <summary>Staff deactivated a course (soft delete).</summary>
        public const string CourseDeactivated = "CourseDeactivated";

        /// <summary>Staff created a lesson.</summary>
        public const string LessonCreated = "LessonCreated";

        /// <summary>Staff changed lesson fields (details list the changed fields).</summary>
        public const string LessonUpdated = "LessonUpdated";

        /// <summary>Staff removed a lesson (with its contents and views).</summary>
        public const string LessonDeleted = "LessonDeleted";

        /// <summary>A student account was deleted (by the student or staff).</summary>
        public const string StudentDeleted = "StudentDeleted";

        /// <summary>An expired enrollment was lazily deactivated (IsActive set to false) by an access/purchase check.</summary>
        public const string EnrollmentDeactivated = "EnrollmentDeactivated";

        /// <summary>A prepaid-code check came back invalid (not found, inactive, wrong course, or already used by this student) — possible code guessing.</summary>
        public const string PrepaidCodeCheckFailed = "PrepaidCodeCheckFailed";

        /// <summary>Staff added money to a student's wallet balance.</summary>
        public const string StaffWalletCredited = "StaffWalletCredited";

        /// <summary>The Development-only fake gateway credited a student's wallet (no real money moved).</summary>
        public const string FakePaymentCredited = "FakePaymentCredited";

        /// <summary>Staff created a prepaid code (the code number itself is never logged).</summary>
        public const string PrepaidCodeCreated = "PrepaidCodeCreated";

        /// <summary>Staff changed prepaid code fields (details list the changed fields).</summary>
        public const string PrepaidCodeUpdated = "PrepaidCodeUpdated";

        /// <summary>Staff removed a prepaid code by deactivating it (the code had redemptions, so history is preserved).</summary>
        public const string PrepaidCodeDeactivated = "PrepaidCodeDeactivated";

        /// <summary>Staff removed a prepaid code that had never been redeemed (row deleted).</summary>
        public const string PrepaidCodeDeleted = "PrepaidCodeDeleted";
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
