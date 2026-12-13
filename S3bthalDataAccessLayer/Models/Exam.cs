using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class Exam
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public int LessonId { get; set; }

    public DateTime StartDate { get; set; }

    public DateTime? ExpireDate { get; set; }

    public bool IsAvaliable { get; set; }

    public int CourseId { get; set; }

    public int ExamType { get; set; }

    public int? DurationMinutes { get; set; }

    public decimal? PassingScore { get; set; }

    public int MaxAttemtps { get; set; }

    public bool ShuffleQuestions { get; set; }

    public bool ShowAnswerAfter { get; set; }

    public virtual Course Course { get; set; } = null!;

    public virtual ExamType ExamTypeNavigation { get; set; } = null!;

    public virtual Lesson Lesson { get; set; } = null!;

    public virtual ICollection<QuestionOption> QuestionOptions { get; set; } = new List<QuestionOption>();

    public virtual ICollection<Question> Questions { get; set; } = new List<Question>();

    public virtual ICollection<StudentAttempt> StudentAttempts { get; set; } = new List<StudentAttempt>();
}
