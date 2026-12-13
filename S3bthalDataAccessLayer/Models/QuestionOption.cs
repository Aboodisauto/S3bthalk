using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class QuestionOption
{
    public int Id { get; set; }

    public int QuestionId { get; set; }

    public int ExamId { get; set; }

    public bool IsCorrect { get; set; }

    public string Text { get; set; } = null!;

    public string? ImageUrl { get; set; }

    public virtual Exam Exam { get; set; } = null!;

    public virtual Question Question { get; set; } = null!;

    public virtual ICollection<StudentAnswer> StudentAnswers { get; set; } = new List<StudentAnswer>();
}
