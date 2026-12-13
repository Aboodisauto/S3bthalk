using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class StudentAnswer
{
    public int Id { get; set; }

    public int AttemptId { get; set; }

    public int QuestionId { get; set; }

    public int? SelectedOption { get; set; }

    public string? EssayText { get; set; }

    public string? EssayImageUrl { get; set; }

    public decimal? AwardedMarks { get; set; }

    public string? StaffFeedback { get; set; }

    public virtual StudentAttempt Attempt { get; set; } = null!;

    public virtual Question Question { get; set; } = null!;

    public virtual QuestionOption? SelectedOptionNavigation { get; set; }
}
