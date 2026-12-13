using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class Course
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public int Grade { get; set; }

    public int AcademicTrack { get; set; }

    public string? ThumbnailUrl { get; set; }

    public decimal Price { get; set; }

    public bool IsPublished { get; set; }

    public int CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; }

    public int? ValidityDays { get; set; }

    public virtual AcademicTrack AcademicTrackNavigation { get; set; } = null!;

    public virtual ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();

    public virtual ICollection<Exam> Exams { get; set; } = new List<Exam>();

    public virtual Grade GradeNavigation { get; set; } = null!;

    public virtual ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();

    public virtual ICollection<PrepaidCode> PrepaidCodes { get; set; } = new List<PrepaidCode>();
}
