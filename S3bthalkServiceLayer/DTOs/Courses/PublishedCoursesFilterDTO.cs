using System.ComponentModel.DataAnnotations;

namespace S3bthalkServiceLayer.DTOs.Courses
{
    /// <summary>
    /// Query filters for browsing the published-course catalogue. Every filter is optional:
    /// omitted filters simply do not narrow the result. Bounds mirror the <c>Courses</c> columns
    /// (<c>Name</c> max 100 chars, <c>Price</c> stored as decimal(10,2)); the release-date range
    /// applies to <c>Courses.CreatedAt</c> (there is no separate publish-date column).
    /// </summary>
    public class PublishedCoursesFilterDTO
    {
        /// <summary>1-based page number (default 1).</summary>
        [Range(1, int.MaxValue, ErrorMessage = "Page must be at least 1.")]
        public int Page { get; set; } = 1;

        /// <summary>Page size (default 50; the service clamps values above 200).</summary>
        [Range(1, int.MaxValue, ErrorMessage = "PageSize must be at least 1.")]
        public int PageSize { get; set; } = 50;

        /// <summary>Keep only courses whose name contains this text (case-insensitive).</summary>
        [StringLength(100)]
        public string? Name { get; set; }

        /// <summary>Keep only courses of this grade (<c>Courses.Grade</c> id).</summary>
        [Range(1, int.MaxValue, ErrorMessage = "GradeId must be a positive id.")]
        public int? GradeId { get; set; }

        /// <summary>Keep only courses of this academic track (<c>Courses.AcademicTrack</c> id).</summary>
        [Range(1, int.MaxValue, ErrorMessage = "AcademicTrackId must be a positive id.")]
        public int? AcademicTrackId { get; set; }

        /// <summary>Keep only courses priced at or above this amount.</summary>
        [Range(typeof(decimal), "0", "99999999.99", ErrorMessage = "MinPrice must be 0 or more.")]
        public decimal? MinPrice { get; set; }

        /// <summary>Keep only courses priced at or below this amount.</summary>
        [Range(typeof(decimal), "0", "99999999.99", ErrorMessage = "MaxPrice must be 0 or more.")]
        public decimal? MaxPrice { get; set; }

        /// <summary>Keep only courses released (created) at or after this date.</summary>
        public DateTime? ReleasedFrom { get; set; }

        /// <summary>Keep only courses released (created) at or before this date.</summary>
        public DateTime? ReleasedTo { get; set; }

        /// <summary>
        /// Ordering: <c>name</c> (default, A–Z), <c>price</c> (cheapest first),
        /// <c>newest</c> (release date descending) or <c>oldest</c> (release date ascending).
        /// </summary>
        [StringLength(20)]
        public string? SortBy { get; set; }
    }
}
