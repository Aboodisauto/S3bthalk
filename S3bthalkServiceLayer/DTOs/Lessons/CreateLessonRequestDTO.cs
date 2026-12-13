using System.ComponentModel.DataAnnotations;

namespace S3bthalkServiceLayer.DTOs.Lessons
{
    /// <summary>
    /// Staff request to add a lesson to a course. Validation mirrors the <c>Lessons</c> columns
    /// (name max 100; description is NOT NULL nvarchar(max); order unique per course).
    /// </summary>
    public class CreateLessonRequestDTO
    {
        /// <summary>Lesson name (required, max 100 chars).</summary>
        [Required, StringLength(100)]
        public string LessonName { get; set; } = null!;

        /// <summary>Lesson description (required, nvarchar max).</summary>
        [Required]
        public string LessonDescription { get; set; } = null!;

        /// <summary>
        /// Position within the course (must be positive and unique per course).
        /// Omit to append after the course's current last lesson.
        /// </summary>
        [Range(1, int.MaxValue, ErrorMessage = "OrderIndex must be a positive number.")]
        public int? OrderIndex { get; set; }

        /// <summary>Whether anyone (even without a valid enrollment) may preview this lesson. Defaults to false.</summary>
        public bool IsFreePreview { get; set; }

        /// <summary>
        /// Prerequisite exam id; when supplied it must belong to the same course.
        /// Omit (or 0) for no prerequisite.
        /// </summary>
        [Range(0, int.MaxValue, ErrorMessage = "RequiredExamId must be 0 (none) or a positive id.")]
        public int? RequiredExamId { get; set; }

        /// <summary>Maximum views of this lesson; omit for unlimited.</summary>
        [Range(1, int.MaxValue, ErrorMessage = "MaxViews must be a positive number.")]
        public int? MaxViews { get; set; }
    }
}
