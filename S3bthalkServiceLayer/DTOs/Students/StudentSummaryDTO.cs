namespace S3bthalkServiceLayer.DTOs.Students
{
    /// <summary>
    /// Staff-oriented summary of one student plus every course they are enrolled in,
    /// returned by the "find student" endpoint. Only active students can be found this way.
    /// </summary>
    public class StudentSummaryDTO
    {
        /// <summary><c>Students.id</c>.</summary>
        public int StudentId { get; set; }

        /// <summary><c>Students.StudentCode</c> (unique).</summary>
        public string StudentCode { get; set; } = null!;

        /// <summary><c>Students.Status</c>; always <c>active</c> in a successful response.</summary>
        public string Status { get; set; } = null!;

        /// <summary><c>Students.StudentType</c>: Online or Center.</summary>
        public string StudentType { get; set; } = null!;

        /// <summary>Person's full name composed from the four name parts.</summary>
        public string FullName { get; set; } = null!;

        /// <summary><c>People.Email</c>; may be null.</summary>
        public string? Email { get; set; }

        /// <summary><c>People.PhoneNumber</c>.</summary>
        public string PhoneNumber { get; set; } = null!;

        /// <summary>Name of the student's grade (<c>Grades.GradeName</c>).</summary>
        public string GradeName { get; set; } = null!;

        /// <summary>Name of the student's academic track (<c>AcademicTracks.TrackName</c>).</summary>
        public string AcademicTrackName { get; set; } = null!;

        /// <summary>Name of the student's center; null for Online students.</summary>
        public string? CenterName { get; set; }

        /// <summary><c>Students.WalletBalance</c>.</summary>
        public decimal WalletBalance { get; set; }

        /// <summary><c>Students.CreatedAt</c>.</summary>
        public DateTime CreatedAt { get; set; }

        /// <summary>All of the student's enrollments, newest first, each with its computed validity.</summary>
        public List<EnrollmentSummaryDTO> Enrollments { get; set; } = new();
    }
}
