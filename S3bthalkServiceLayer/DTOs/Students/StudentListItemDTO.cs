namespace S3bthalkServiceLayer.DTOs.Students
{
    /// <summary>
    /// One row of the staff-only "active students in a course" list.
    /// </summary>
    public class StudentListItemDTO
    {
        /// <summary><c>Students.id</c>.</summary>
        public int StudentId { get; set; }

        /// <summary><c>Students.StudentCode</c> (unique).</summary>
        public string StudentCode { get; set; } = null!;

        /// <summary>Person's full name composed from the four name parts.</summary>
        public string FullName { get; set; } = null!;

        /// <summary><c>People.Email</c>; null when the person has no email on file.</summary>
        public string? Email { get; set; }

        /// <summary><c>People.PhoneNumber</c>.</summary>
        public string PhoneNumber { get; set; } = null!;

        /// <summary>Name of the student's grade (<c>Grades.GradeName</c>).</summary>
        public string GradeName { get; set; } = null!;

        /// <summary>Name of the student's academic track (<c>AcademicTracks.TrackName</c>).</summary>
        public string AcademicTrackName { get; set; } = null!;

        /// <summary>When the course enrollment started (<c>Enrollments.EnrolledAt</c>).</summary>
        public DateTime EnrolledAt { get; set; }

        /// <summary>
        /// Computed enrollment expiry: <c>EnrolledAt + Courses.ValidityDays</c> when the course sets a validity,
        /// otherwise the enrollment's stored <c>ExpiresAt</c>; null means "valid forever".
        /// </summary>
        public DateTime? ExpiresAt { get; set; }

        /// <summary>True when the enrollment's DB-active flag is set and the computed expiry has not passed.</summary>
        public bool IsCurrentlyValid { get; set; }
    }
}
