namespace S3bthalkServiceLayer.DTOs.Courses
{
    /// <summary>
    /// Catalogue entry for student browsing: just what a student needs to decide on a published course.
    /// </summary>
    public class PublishedCourseDTO
    {
        /// <summary><c>Courses.id</c>.</summary>
        public int CourseId { get; set; }

        /// <summary><c>Courses.Name</c> (the course title).</summary>
        public string Name { get; set; } = null!;

        /// <summary><c>Courses.ThumbnailURL</c>; may be null.</summary>
        public string? ThumbnailUrl { get; set; }

        /// <summary><c>Courses.Price</c>.</summary>
        public decimal Price { get; set; }

        /// <summary>
        /// <c>Courses.ValidityDays</c>: how many days an enrollment stays valid.
        /// <c>null</c> means the course never expires ("valid forever").
        /// </summary>
        public int? ValidityDays { get; set; }

        /// <summary><c>Courses.Grade</c> id (also usable as a catalogue filter value).</summary>
        public int GradeId { get; set; }

        /// <summary>Name of the course grade (<c>Grades.GradeName</c>).</summary>
        public string GradeName { get; set; } = null!;

        /// <summary><c>Courses.AcademicTrack</c> id (also usable as a catalogue filter value).</summary>
        public int AcademicTrackId { get; set; }

        /// <summary>Name of the course academic track (<c>AcademicTracks.TrackName</c>).</summary>
        public string AcademicTrackName { get; set; } = null!;

        /// <summary><c>Courses.CreatedAt</c> — the release date the catalogue filters/sorts by.</summary>
        public DateTime CreatedAt { get; set; }
    }
}
