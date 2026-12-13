using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class Lesson
{
    public int Id { get; set; }

    public string LessonName { get; set; } = null!;

    public string LessonDescription { get; set; } = null!;

    public int CourseId { get; set; }

    public int OrderIndex { get; set; }

    public bool IsFreePreview { get; set; }

    public int? RequiredExamId { get; set; }

    public int? MaxViews { get; set; }

    public virtual ICollection<Content> Contents { get; set; } = new List<Content>();

    public virtual Course Course { get; set; } = null!;

    public virtual ICollection<Exam> Exams { get; set; } = new List<Exam>();

    public virtual ICollection<LessonView> LessonViews { get; set; } = new List<LessonView>();
}
