namespace S3bthalkServiceLayer.DTOs.Lessons
{
    /// <summary>
    /// Preview metadata for one content item — what is inside the course, without handing out
    /// the content URL itself (URLs are served only by the gated lesson-content endpoint).
    /// </summary>
    public class LessonContentPreviewDTO
    {
        /// <summary><c>Content.id</c>.</summary>
        public int ContentId { get; set; }

        /// <summary><c>Content.Title</c>.</summary>
        public string Title { get; set; } = null!;

        /// <summary>Content type name (<c>ContentTypes.TypeName</c>): Video, PDF, Image or Text.</summary>
        public string ContentTypeName { get; set; } = null!;

        /// <summary>Duration in seconds for video content; <c>null</c> for non-video content.</summary>
        public int? VideoDuration { get; set; }
    }
}
