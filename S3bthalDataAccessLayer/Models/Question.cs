using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class Question
{
    public int Id { get; set; }

    public int ExamId { get; set; }

    public string QuestionText { get; set; } = null!;

    public string? QuestionImageUrl { get; set; }

    public int QuestionType { get; set; }

    public decimal Marks { get; set; }

    public int OrderIndex { get; set; }

    public string? ExplanationText { get; set; }

    public string? ExplanationImageUrl { get; set; }

    public virtual Exam Exam { get; set; } = null!;

    public virtual ICollection<QuestionOption> QuestionOptions { get; set; } = new List<QuestionOption>();

    public virtual QuestionType QuestionTypeNavigation { get; set; } = null!;

    public virtual ICollection<StudentAnswer> StudentAnswers { get; set; } = new List<StudentAnswer>();
}
