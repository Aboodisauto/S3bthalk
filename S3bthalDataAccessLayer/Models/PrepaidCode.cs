using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class PrepaidCode
{
    public int Id { get; set; }

    public string CodeName { get; set; } = null!;

    public string CodeNumber { get; set; } = null!;

    public int? CourseId { get; set; }

    public int? Type { get; set; }

    public int PercentegeDiscount { get; set; }

    public bool GiveFree { get; set; }

    public bool IsActive { get; set; }

    public virtual Course? Course { get; set; }

    public virtual ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();

    public virtual PrepaidCodesType? TypeNavigation { get; set; }
}
