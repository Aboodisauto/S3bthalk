using System.ComponentModel.DataAnnotations;

namespace S3bthalkServiceLayer.DTOs.Lessons
{
    /// <summary>
    /// Partial lesson update (PATCH, staff). Every field is optional: omitted or blank values leave
    /// the stored value unchanged. Clearing a nullable field uses the 0 sentinel — <c>RequiredExamId: 0</c>
    /// removes the prerequisite and <c>MaxViews: 0</c> removes the view limit — because null cannot be
    /// distinguished from "omitted" in a partial update. Validation mirrors the <c>Lessons</c> columns.
    /// A lesson cannot be moved to another course through this endpoint.
    /// </summary>
    public class UpdateLessonRequestDTO
    {
        /// <summary>New lesson name (max 100 chars); blank keeps the current name.</summary>
        [StringLength(100)]
        public string? LessonName { get; set; }

        /// <summary>New lesson description (nvarchar max); blank keeps the current description.</summary>
        public string? LessonDescription { get; set; }

        /// <summary>New position within the course (positive, unique per course).</summary>
        [Range(1, int.MaxValue, ErrorMessage = "OrderIndex must be a positive number.")]
        public int? OrderIndex { get; set; }

        /// <summary>New free-preview flag.</summary>
        public bool? IsFreePreview { get; set; }

        /// <summary>
        /// New prerequisite exam: a positive id sets it (must belong to the same course),
        /// 0 clears it, omitting it leaves it unchanged.
        /// </summary>
        [Range(0, int.MaxValue, ErrorMessage = "RequiredExamId must be 0 (clear) or a positive id.")]
        public int? RequiredExamId { get; set; }

        /// <summary>
        /// New view limit: a positive value sets it, 0 clears it to unlimited,
        /// omitting it leaves it unchanged.
        /// </summary>
        [Range(0, int.MaxValue, ErrorMessage = "MaxViews must be 0 (clear) or a positive number.")]
        public int? MaxViews { get; set; }
    }
}
