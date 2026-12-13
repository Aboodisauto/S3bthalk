using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class AuditLog
{
    public int Id { get; set; }

    public DateTime CreatedAt { get; set; }

    public string EventType { get; set; } = null!;

    public string Outcome { get; set; } = null!;

    public int StatusCode { get; set; }

    public string? Reason { get; set; }

    public int? ActorPersonId { get; set; }

    public string? ActorEmail { get; set; }

    public string? TargetEmail { get; set; }

    public string? TargetType { get; set; }

    public int? TargetId { get; set; }

    public string? SourceIp { get; set; }

    public string? UserAgent { get; set; }

    public string HttpMethod { get; set; } = null!;

    public string RequestPath { get; set; } = null!;

    public string? Details { get; set; }
}
