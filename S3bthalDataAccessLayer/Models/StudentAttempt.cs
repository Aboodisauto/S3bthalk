using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class StudentAttempt
{
    public int Id { get; set; }

    public int StudentId { get; set; }

    public int ExamId { get; set; }

    public DateTime StartedAt { get; set; }

    public DateTime? SubmittedAt { get; set; }

    public int Status { get; set; }

    public decimal? TotalScore { get; set; }

    public int? GradedByStaff { get; set; }

    public virtual Exam Exam { get; set; } = null!;

    public virtual Staff? GradedByStaffNavigation { get; set; }

    public virtual AttemptStatusType StatusNavigation { get; set; } = null!;

    public virtual Student Student { get; set; } = null!;

    public virtual ICollection<StudentAnswer> StudentAnswers { get; set; } = new List<StudentAnswer>();
}
