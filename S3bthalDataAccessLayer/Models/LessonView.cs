using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class LessonView
{
    public int Id { get; set; }

    public int LessonId { get; set; }

    public int StudentId { get; set; }

    public int ViewCount { get; set; }

    public DateTime LastViewedAt { get; set; }

    public virtual Lesson Lesson { get; set; } = null!;

    public virtual Student Student { get; set; } = null!;
}
