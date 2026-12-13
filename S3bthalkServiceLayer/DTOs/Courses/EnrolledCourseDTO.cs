namespace S3bthalkServiceLayer.DTOs.Courses
{
    /// <summary>
    /// A published course the student is actively enrolled in and still within validity,
    /// with the enrollment window computed from <c>Courses.ValidityDays</c> and <c>Enrollments.EnrolledAt</c>.
    /// </summary>
    public class EnrolledCourseDTO
    {
        /// <summary><c>Enrollments.id</c>.</summary>
        public int EnrollmentId { get; set; }

        /// <summary><c>Courses.id</c>.</summary>
        public int CourseId { get; set; }

        /// <summary><c>Courses.Name</c>.</summary>
        public string Name { get; set; } = null!;

        /// <summary><c>Courses.Description</c>; may be null.</summary>
        public string? Description { get; set; }

        /// <summary><c>Courses.ThumbnailURL</c>; may be null.</summary>
        public string? ThumbnailUrl { get; set; }

        /// <summary>Name of the course grade (<c>Grades.GradeName</c>).</summary>
        public string GradeName { get; set; } = null!;

        /// <summary>Name of the course academic track (<c>AcademicTracks.TrackName</c>).</summary>
        public string AcademicTrackName { get; set; } = null!;

        /// <summary><c>Courses.Price</c>.</summary>
        public decimal Price { get; set; }

        /// <summary><c>Courses.ValidityDays</c>; null means the enrollment never expires.</summary>
        public int? ValidityDays { get; set; }

        /// <summary><c>Enrollments.EnrolledAt</c>.</summary>
        public DateTime EnrolledAt { get; set; }

        /// <summary>
        /// Computed expiry: <c>EnrolledAt + ValidityDays</c> when the course sets a validity,
        /// otherwise the stored <c>Enrollments.ExpiresAt</c>; null means valid forever.
        /// </summary>
        public DateTime? ExpiresAt { get; set; }

        /// <summary>Whole days until <see cref="ExpiresAt"/> (rounded up); null when the enrollment never expires.</summary>
        public int? RemainingDays { get; set; }

        /// <summary>Always true in a successful response — the query filters to currently valid enrollments.</summary>
        public bool IsCurrentlyValid { get; set; }
    }
}
