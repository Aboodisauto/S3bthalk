using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class Enrollment
{
    public int Id { get; set; }

    public int StudentId { get; set; }

    public int CourseId { get; set; }

    public DateTime EnrolledAt { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public decimal PaidAmount { get; set; }

    public int PaymentMethod { get; set; }

    public bool IsActive { get; set; }

    public int? ActivatedBy { get; set; }

    public bool UsedCode { get; set; }

    public int? CodeId { get; set; }

    public virtual Staff? ActivatedByNavigation { get; set; }

    public virtual PrepaidCode? Code { get; set; }

    public virtual Course Course { get; set; } = null!;

    public virtual PaymentMethod PaymentMethodNavigation { get; set; } = null!;

    public virtual Student Student { get; set; } = null!;
}
