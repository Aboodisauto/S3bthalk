namespace S3bthalkServiceLayer.DTOs.Courses
{
    /// <summary>
    /// Whether a student is currently enrolled in a course — i.e. has an enrollment that is
    /// flagged active and still within its validity window. This is a factual enrollment check;
    /// whether the student may *access* the course right now (published course, active student,
    /// prerequisite exams) is answered by the access-check endpoint instead.
    /// </summary>
    public class EnrollmentCheckResultDTO
    {
        /// <summary>Student that was checked (<c>Students.id</c>).</summary>
        public int StudentId { get; set; }

        /// <summary>Course that was checked (<c>Courses.id</c>).</summary>
        public int CourseId { get; set; }

        /// <summary>True when a currently valid enrollment exists for this student in this course.</summary>
        public bool IsEnrolled { get; set; }

        /// <summary><c>Enrollments.id</c> of the valid enrollment; null when not enrolled.</summary>
        public int? EnrollmentId { get; set; }

        /// <summary><c>Enrollments.EnrolledAt</c> of the valid enrollment; null when not enrolled.</summary>
        public DateTime? EnrolledAt { get; set; }

        /// <summary>
        /// Computed expiry of the valid enrollment (`EnrolledAt + ValidityDays`, null = valid forever);
        /// null when not enrolled.
        /// </summary>
        public DateTime? ExpiresAt { get; set; }

        /// <summary><c>Courses.ValidityDays</c>; null means enrollments in this course never expire.</summary>
        public int? ValidityDays { get; set; }
    }
}
