namespace S3bthalkServiceLayer.DTOs.Lessons
{
    /// <summary>
    /// Result of recording one lesson view for a student.
    /// </summary>
    public class LessonViewDTO
    {
        /// <summary><c>LessonViews.id</c>.</summary>
        public int LessonViewId { get; set; }

        /// <summary><c>LessonViews.LessonID</c>.</summary>
        public int LessonId { get; set; }

        /// <summary><c>LessonViews.StudentID</c>.</summary>
        public int StudentId { get; set; }

        /// <summary><c>LessonViews.ViewCount</c> after this view.</summary>
        public int ViewCount { get; set; }

        /// <summary><c>LessonViews.LastViewedAt</c>.</summary>
        public DateTime LastViewedAt { get; set; }

        /// <summary><c>Lessons.MaxViews</c>; null means unlimited views.</summary>
        public int? MaxViews { get; set; }

        /// <summary>Views remaining before the limit; null when unlimited.</summary>
        public int? RemainingViews { get; set; }
    }
}
