using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class Content
{
    public int Id { get; set; }

    public int LessonId { get; set; }

    public int ContentType { get; set; }

    public string ContentUrl { get; set; } = null!;

    public string Title { get; set; } = null!;

    public int OrderIndex { get; set; }

    public int VideoDuration { get; set; }

    public int? MaxViews { get; set; }

    public virtual ContentType ContentTypeNavigation { get; set; } = null!;

    public virtual Lesson Lesson { get; set; } = null!;
}
