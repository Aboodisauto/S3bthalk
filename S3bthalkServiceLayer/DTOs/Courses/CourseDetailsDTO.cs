namespace S3bthalkServiceLayer.DTOs.Courses
{
    /// <summary>
    /// Everything the course details page shows one student: the full course information, its
    /// lesson counts, and the caller's own enrollment state — so the page can render the right
    /// call to action (Buy vs Open) and how much free-preview content is available before
    /// purchase, without extra round-trips.
    /// </summary>
    public class CourseDetailsDTO
    {
        /// <summary><c>Courses.id</c>.</summary>
        public int CourseId { get; set; }

        /// <summary><c>Courses.Name</c>.</summary>
        public string Name { get; set; } = null!;

        /// <summary><c>Courses.Description</c>; may be null.</summary>
        public string? Description { get; set; }

        /// <summary><c>Courses.ThumbnailURL</c>; may be null.</summary>
        public string? ThumbnailUrl { get; set; }

        /// <summary><c>Courses.Grade</c> id.</summary>
        public int GradeId { get; set; }

        /// <summary>Name of the course grade (<c>Grades.GradeName</c>).</summary>
        public string GradeName { get; set; } = null!;

        /// <summary><c>Courses.AcademicTrack</c> id.</summary>
        public int AcademicTrackId { get; set; }

        /// <summary>Name of the course academic track (<c>AcademicTracks.TrackName</c>).</summary>
        public string AcademicTrackName { get; set; } = null!;

        /// <summary><c>Courses.Price</c>.</summary>
        public decimal Price { get; set; }

        /// <summary><c>Courses.ValidityDays</c>; null means enrollments never expire ("valid forever").</summary>
        public int? ValidityDays { get; set; }

        /// <summary><c>Courses.CreatedAt</c> — also the release date used by the catalogue filters.</summary>
        public DateTime CreatedAt { get; set; }

        /// <summary><c>Courses.IsPublished</c>; staff may view unpublished courses, students may not.</summary>
        public bool IsPublished { get; set; }

        /// <summary>Total lessons in the course.</summary>
        public int LessonsCount { get; set; }

        /// <summary>Lessons flagged <c>IsFreePreview</c> — browsable before purchase.</summary>
        public int FreePreviewLessonsCount { get; set; }

        /// <summary>
        /// True when the calling student holds a currently valid enrollment in this course.
        /// Always false for staff callers (they have no student enrollment to report).
        /// </summary>
        public bool IsEnrolled { get; set; }

        /// <summary>
        /// True when the calling student's enrollment currently grants access (active student,
        /// published course, active and unexpired enrollment). Always false for staff callers.
        /// </summary>
        public bool HasAccess { get; set; }
    }
}
