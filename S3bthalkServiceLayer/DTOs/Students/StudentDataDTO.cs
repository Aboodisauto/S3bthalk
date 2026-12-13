namespace S3bthalkServiceLayer.DTOs.Students
{
    /// <summary>
    /// A student's own profile data, returned by the owner-or-staff "get student data" endpoint.
    /// Deliberately excludes enrollments (see <see cref="StudentSummaryDTO"/>) and sensitive
    /// person fields such as the national number and password hash.
    /// </summary>
    public class StudentDataDTO
    {
        /// <summary><c>Students.id</c>.</summary>
        public int StudentId { get; set; }

        /// <summary><c>Students.StudentCode</c> (unique).</summary>
        public string StudentCode { get; set; } = null!;

        /// <summary><c>Students.Status</c>: active, banned or pending_otp.</summary>
        public string Status { get; set; } = null!;

        /// <summary><c>Students.StudentType</c>: Online or Center.</summary>
        public string StudentType { get; set; } = null!;

        /// <summary><c>Students.WalletBalance</c>.</summary>
        public decimal WalletBalance { get; set; }

        /// <summary><c>Students.CreatedAt</c>.</summary>
        public DateTime CreatedAt { get; set; }

        /// <summary><c>People.FirstName</c>.</summary>
        public string FirstName { get; set; } = null!;

        /// <summary><c>People.SecondName</c>; may be null.</summary>
        public string? SecondName { get; set; }

        /// <summary><c>People.ThirdName</c>; may be null.</summary>
        public string? ThirdName { get; set; }

        /// <summary><c>People.LastName</c>.</summary>
        public string LastName { get; set; } = null!;

        /// <summary>Full name composed from the four name parts.</summary>
        public string FullName { get; set; } = null!;

        /// <summary><c>People.Email</c>; may be null.</summary>
        public string? Email { get; set; }

        /// <summary><c>People.PhoneNumber</c>.</summary>
        public string PhoneNumber { get; set; } = null!;

        /// <summary><c>People.Address</c>; may be null.</summary>
        public string? Address { get; set; }

        /// <summary><c>People.BirthDate</c>; may be null.</summary>
        public DateTime? BirthDate { get; set; }

        /// <summary><c>Students.ParentPhoneNumber</c>.</summary>
        public string ParentPhoneNumber { get; set; } = null!;

        /// <summary><c>Students.Grade</c> id.</summary>
        public int GradeId { get; set; }

        /// <summary>Name of the student's grade (<c>Grades.GradeName</c>).</summary>
        public string GradeName { get; set; } = null!;

        /// <summary><c>Students.AcademicTrack</c> id.</summary>
        public int AcademicTrackId { get; set; }

        /// <summary>Name of the student's academic track (<c>AcademicTracks.TrackName</c>).</summary>
        public string AcademicTrackName { get; set; } = null!;

        /// <summary><c>Students.Center</c> id; null for Online students.</summary>
        public int? CenterId { get; set; }

        /// <summary>Name of the student's center; null for Online students.</summary>
        public string? CenterName { get; set; }

        /// <summary>Name of the person's governate (<c>Governate.GovernateName</c>).</summary>
        public string GovernateName { get; set; } = null!;
    }
}
