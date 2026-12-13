using System.ComponentModel.DataAnnotations;

namespace S3bthalkServiceLayer.DTOs.Courses
{
    /// <summary>
    /// Partial course update (PATCH). Every field is optional: omitted or blank values leave the
    /// stored value unchanged. The single exception is <see cref="ValidityDays"/>, where 0 clears the
    /// validity window (the database CHECK requires null or a positive value, and null cannot be
    /// distinguished from "omitted" in a partial update).
    /// Validation mirrors the <c>Courses</c> columns and constraints.
    /// </summary>
    public class UpdateCourseRequestDTO
    {
        /// <summary>New name (max 50 chars, unique per grade); blank keeps the current name.</summary>
        [StringLength(50)]
        public string? Name { get; set; }

        /// <summary>New description (nvarchar max); blank keeps the current description.</summary>
        public string? Description { get; set; }

        /// <summary>New thumbnail URL (nvarchar max); blank keeps the current thumbnail.</summary>
        public string? ThumbnailUrl { get; set; }

        /// <summary>New grade id (<c>Grades.id</c>); must exist when supplied.</summary>
        [Range(1, int.MaxValue, ErrorMessage = "Grade must be a positive id.")]
        public int? Grade { get; set; }

        /// <summary>New academic track id (<c>AcademicTracks.id</c>); must exist when supplied.</summary>
        [Range(1, int.MaxValue, ErrorMessage = "AcademicTrack must be a positive id.")]
        public int? AcademicTrack { get; set; }

        /// <summary>New price (decimal 10,2; database CHECK requires &gt;= 0).</summary>
        [Range(0, 99999999.99, ErrorMessage = "Price must be between 0 and 99999999.99.")]
        public decimal? Price { get; set; }

        /// <summary>New published flag; false soft-deletes (deactivates) the course.</summary>
        public bool? IsPublished { get; set; }

        /// <summary>
        /// New validity window in days: a positive value sets it, 0 clears it to null (enrollments never
        /// expire), and omitting it leaves the current window unchanged.
        /// </summary>
        [Range(0, int.MaxValue, ErrorMessage = "ValidityDays must be 0 (clear) or a positive number of days.")]
        public int? ValidityDays { get; set; }
    }
}
