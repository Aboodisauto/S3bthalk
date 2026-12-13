namespace S3bthalkServiceLayer.DTOs.Lessons
{
    /// <summary>
    /// One content item of a lesson (video, PDF, image or text) as returned to learners and staff.
    /// </summary>
    public class LessonContentDTO
    {
        /// <summary><c>Content.id</c>.</summary>
        public int ContentId { get; set; }

        /// <summary><c>Content.Title</c>.</summary>
        public string Title { get; set; } = null!;

        /// <summary><c>Content.ContentType</c> id.</summary>
        public int ContentTypeId { get; set; }

        /// <summary>Content type name (<c>ContentTypes.TypeName</c>): Video, PDF, Image or Text.</summary>
        public string ContentTypeName { get; set; } = null!;

        /// <summary><c>Content.ContentURL</c> — where the learning material itself lives.</summary>
        public string ContentUrl { get; set; } = null!;

        /// <summary><c>Content.OrderIndex</c> within the lesson.</summary>
        public int OrderIndex { get; set; }

        /// <summary>
        /// Duration in seconds (<c>Content.VideoDuration</c>) for video content;
        /// <c>null</c> for non-video content, whose stored duration is meaningless.
        /// </summary>
        public int? VideoDuration { get; set; }

        /// <summary><c>Content.MaxViews</c>; null means unlimited views.</summary>
        public int? MaxViews { get; set; }
    }
}
