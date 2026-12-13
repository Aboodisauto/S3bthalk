namespace S3bthalkServiceLayer.DTOs.Audit
{
    /// <summary>
    /// One persisted row of the <c>AuditLogs</c> table, returned by the staff-only review endpoint.
    /// </summary>
    public class AuditLogDTO
    {
        /// <summary><c>AuditLogs.id</c>.</summary>
        public int Id { get; set; }

        /// <summary>When the event occurred (database-clock local time).</summary>
        public DateTime CreatedAt { get; set; }

        /// <summary>Event kind (see <see cref="AuditEventTypes"/>).</summary>
        public string EventType { get; set; } = null!;

        /// <summary>Outcome (see <see cref="AuditOutcomes"/>).</summary>
        public string Outcome { get; set; } = null!;

        /// <summary>HTTP status code returned to the caller.</summary>
        public int StatusCode { get; set; }

        /// <summary>Machine-readable detail/reason; may be null.</summary>
        public string? Reason { get; set; }

        /// <summary><c>People.id</c> of the actor when known; null for anonymous attempts.</summary>
        public int? ActorPersonId { get; set; }

        /// <summary>Email snapshot of the actor; may be null.</summary>
        public string? ActorEmail { get; set; }

        /// <summary>Email targeted by a login attempt; may be null.</summary>
        public string? TargetEmail { get; set; }

        /// <summary>Kind of resource addressed; may be null.</summary>
        public string? TargetType { get; set; }

        /// <summary>Id of the addressed resource; may be null.</summary>
        public int? TargetId { get; set; }

        /// <summary>Client IP address; may be null when unknown.</summary>
        public string? SourceIp { get; set; }

        /// <summary>Client user-agent; may be null.</summary>
        public string? UserAgent { get; set; }

        /// <summary>HTTP method of the request.</summary>
        public string HttpMethod { get; set; } = null!;

        /// <summary>Request path including query string.</summary>
        public string RequestPath { get; set; } = null!;

        /// <summary>Free-form extra context; may be null.</summary>
        public string? Details { get; set; }
    }
}
