namespace S3bthalkServiceLayer.DTOs.Lessons
{
    /// <summary>
    /// Lesson fields returned after create/update. Built directly from the tracked lesson entity
    /// the service already has — no re-query, and no contents (use the preview/content endpoints for those).
    /// </summary>
    public class LessonSummaryDTO
    {
        /// <summary><c>Lessons.id</c> (assigned by the database on insert).</summary>
        public int LessonId { get; set; }

        /// <summary><c>Lessons.CourseID</c>.</summary>
        public int CourseId { get; set; }

        /// <summary><c>Lessons.LessonName</c>.</summary>
        public string LessonName { get; set; } = null!;

        /// <summary><c>Lessons.LessonDescription</c>.</summary>
        public string LessonDescription { get; set; } = null!;

        /// <summary><c>Lessons.OrderIndex</c> within the course.</summary>
        public int OrderIndex { get; set; }

        /// <summary><c>Lessons.IsFreePreview</c>.</summary>
        public bool IsFreePreview { get; set; }

        /// <summary><c>Lessons.RequiredExamID</c>; null when the lesson has no prerequisite exam.</summary>
        public int? RequiredExamId { get; set; }

        /// <summary><c>Lessons.MaxViews</c>; null means unlimited views.</summary>
        public int? MaxViews { get; set; }
    }
}
