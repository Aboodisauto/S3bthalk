using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class Student
{
    public int Id { get; set; }

    public int PersonId { get; set; }

    public string ParentPhoneNumber { get; set; } = null!;

    public int Grade { get; set; }

    public int AcademicTrack { get; set; }

    public decimal WalletBalance { get; set; }

    public string Status { get; set; } = null!;

    public string StudentCode { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public string StudentType { get; set; } = null!;

    public int? Center { get; set; }

    public virtual AcademicTrack AcademicTrackNavigation { get; set; } = null!;

    public virtual Center? CenterNavigation { get; set; }

    public virtual ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();

    public virtual Grade GradeNavigation { get; set; } = null!;

    public virtual ICollection<LessonView> LessonViews { get; set; } = new List<LessonView>();

    public virtual Person Person { get; set; } = null!;

    public virtual ICollection<StudentAttempt> StudentAttempts { get; set; } = new List<StudentAttempt>();
}
