namespace S3bthalkServiceLayer.DTOs.Courses
{
    /// <summary>
    /// Catalogue summary of one course, returned after a staff update.
    /// </summary>
    public class CourseSummaryDTO
    {
        /// <summary><c>Courses.id</c>.</summary>
        public int CourseId { get; set; }

        /// <summary><c>Courses.Name</c> (unique per grade).</summary>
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

        /// <summary><c>Courses.IsPublished</c>; false means the course is inactive (soft-deleted).</summary>
        public bool IsPublished { get; set; }

        /// <summary><c>Courses.ValidityDays</c>; null means enrollments never expire.</summary>
        public int? ValidityDays { get; set; }

        /// <summary><c>Courses.CreatedAt</c>.</summary>
        public DateTime CreatedAt { get; set; }
    }
}
