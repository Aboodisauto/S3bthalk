namespace S3bthalkServiceLayer.DTOs.Lessons
{
    /// <summary>
    /// Course-contents preview: just enough to show what is inside a course —
    /// lesson name/order and its content titles, types and video durations.
    /// Deliberately excludes descriptions, URLs, view limits and exam wiring;
    /// the actual learning material comes from the lesson-content endpoint.
    /// </summary>
    public class LessonPreviewDTO
    {
        /// <summary><c>Lessons.id</c>.</summary>
        public int LessonId { get; set; }

        /// <summary><c>Lessons.LessonName</c>.</summary>
        public string LessonName { get; set; } = null!;

        /// <summary><c>Lessons.OrderIndex</c> within the course.</summary>
        public int OrderIndex { get; set; }

        /// <summary><c>Lessons.IsFreePreview</c>; free-preview lessons are visible (list and contents) even without a valid enrollment.</summary>
        public bool IsFreePreview { get; set; }

        /// <summary>The lesson's contents in order, as preview metadata.</summary>
        public List<LessonContentPreviewDTO> Contents { get; set; } = new();
    }
}
