using System.ComponentModel.DataAnnotations;

namespace S3bthalkServiceLayer.DTOs.Audit
{
    /// <summary>
    /// Optional filters and paging for the staff-only audit-log review endpoint.
    /// All filters combine with AND; omitted filters match everything.
    /// </summary>
    public class AuditLogFilterDTO
    {
        /// <summary>Exact event type to match (see <see cref="AuditEventTypes"/>); may be null.</summary>
        [StringLength(50)]
        public string? EventType { get; set; }

        /// <summary>Only events by this actor (<c>People.id</c>); may be null.</summary>
        [Range(1, int.MaxValue, ErrorMessage = "ActorPersonId must be a positive id.")]
        public int? ActorPersonId { get; set; }

        /// <summary>Only login attempts targeting this email; may be null.</summary>
        [StringLength(50)]
        public string? TargetEmail { get; set; }

        /// <summary>Only events from this source IP (max 45 chars, IPv6); may be null.</summary>
        [StringLength(45)]
        public string? SourceIp { get; set; }

        /// <summary>Only events at or after this instant (database-clock local time); may be null.</summary>
        public DateTime? From { get; set; }

        /// <summary>Only events at or before this instant (database-clock local time); may be null.</summary>
        public DateTime? To { get; set; }

        /// <summary>1-based page number (default 1).</summary>
        [Range(1, int.MaxValue, ErrorMessage = "Page must be at least 1.")]
        public int Page { get; set; } = 1;

        /// <summary>Page size 1–200 (default 50; larger values are clamped to 200).</summary>
        [Range(1, int.MaxValue, ErrorMessage = "PageSize must be at least 1.")]
        public int PageSize { get; set; } = 50;
    }
}
