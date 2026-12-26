using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using S3bthalk.Helpers;
using S3bthalkServiceLayer.DTOs.Courses;
using S3bthalkServiceLayer.Services;

namespace S3bthalkDataAccess.Controllers
{
    /// <summary>
    /// Course endpoints: the student's active enrolled courses and enrollment access check
    /// (owner or staff, via the StudentOwnership policy), plus staff-only course maintenance
    /// (partial update and soft delete by deactivation).
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class CoursesController(ICourseService courseService) : ControllerBase
    {
        /// <summary>
        /// Lists the published courses the student is actively enrolled in and still within validity.
        /// </summary>
        /// <param name="studentId">The student id from the route (used by the StudentOwnership policy).</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the active courses; 401 anonymous; 403 neither owner nor staff; 404 unknown student; 409 student is not active.</returns>
        [HttpGet("student/{studentId:int}")]
        [Authorize(Policy = "StudentOwnership")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(409), ProducesResponseType(500)]
        public async Task<ActionResult<List<EnrolledCourseDTO>>> GetActiveEnrolledCourses(
            int studentId, CancellationToken cancellationToken = default) =>
            (await courseService.GetActiveEnrolledCoursesAsync(studentId, GetStudentId(), GetStaffId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Checks whether the student's enrollment in one course currently grants access
        /// (validity from the course's ValidityDays and the enrollment date; null validity = never expires).
        /// </summary>
        /// <param name="studentId">The student id from the route (used by the StudentOwnership policy).</param>
        /// <param name="courseId">The course id from the route.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the check result (IsEnrolled/EnrollmentId for Buy/Enrolled toggles, HasAccess/Reason for "can I learn now?" — denied checks are still 200); 401 anonymous; 403 neither owner nor staff; 404 unknown student or course.</returns>
        [HttpGet("student/{studentId:int}/access/{courseId:int}")]
        [Authorize(Policy = "StudentOwnership")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(500)]
        public async Task<ActionResult<EnrollmentAccessCheckDTO>> CheckEnrollmentAccess(
            int studentId, int courseId, CancellationToken cancellationToken = default) =>
            (await courseService.CheckEnrollmentAccessAsync(studentId, courseId, GetStudentId(), GetStaffId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Partially updates a course. Staff role required. Omitted/blank fields stay unchanged;
        /// ValidityDays 0 clears the validity window (never expires).
        /// </summary>
        /// <param name="courseId">The course id from the route.</param>
        /// <param name="dto">The fields to change, validated against the Courses columns/constraints.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the updated course; 400 invalid field values or unknown grade/track; 401 anonymous; 403 non-staff; 404 unknown course; 409 duplicate name for the grade.</returns>
        [HttpPatch("{courseId:int}")]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(409), ProducesResponseType(500)]
        public async Task<ActionResult<CourseSummaryDTO>> UpdateCourse(
            int courseId, [FromBody] UpdateCourseRequestDTO dto, CancellationToken cancellationToken = default) =>
            (await courseService.UpdateCourseAsync(courseId, dto, GetStaffId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Soft-deletes a course by deactivating it (IsPublished = false). Staff role required.
        /// Enrollments are preserved; the course stops appearing in active lists and fails access checks.
        /// </summary>
        /// <param name="courseId">The course id from the route.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 on deactivation (idempotent); 401 anonymous; 403 non-staff; 404 unknown course.</returns>
        [HttpDelete("{courseId:int}")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(500)]
        public async Task<IActionResult> DeleteCourse(
            int courseId, CancellationToken cancellationToken = default) =>
            (await courseService.DeleteCourseAsync(courseId, GetStaffId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Lists every course regardless of publication state. Staff role required.
        /// </summary>
        /// <param name="page">1-based page number (default 1).</param>
        /// <param name="pageSize">Page size, 1–200 (default 50).</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the page of all courses; 400 invalid paging; 401 anonymous; 403 non-staff.</returns>
        [HttpGet("all")]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(500)]
        public async Task<ActionResult<List<CourseSummaryDTO>>> GetAllCourses(
            [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default) =>
            (await courseService.GetAllCoursesAsync(GetStaffId(), page, pageSize, cancellationToken)).ToActionResult();

        /// <summary>
        /// Browses the published-course catalogue with optional filters (name contains, grade,
        /// academic track, price range, release-date range) and ordering (name/price/newest/oldest).
        /// Each card carries its grade/track names and release date (<c>CreatedAt</c>), plus the
        /// validity window (null means valid forever).
        /// </summary>
        /// <param name="filter">Paging plus the optional catalogue filters; every filter is optional.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the page of published courses; 400 invalid paging/filter values or ordering; 401 anonymous; 403 neither student nor staff.</returns>
        [HttpGet("published")]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(500)]
        public async Task<ActionResult<List<PublishedCourseDTO>>> GetPublishedCourses(
            [FromQuery] PublishedCoursesFilterDTO filter, CancellationToken cancellationToken = default) =>
            (await courseService.GetPublishedCoursesAsync(GetStudentId(), GetStaffId(), filter, cancellationToken)).ToActionResult();

        /// <summary>
        /// The course details page: full course information, lesson counts (total and free-preview),
        /// and the calling student's enrollment state (<c>IsEnrolled</c>/<c>HasAccess</c> — always
        /// false for staff). Students only see published courses; unpublished ones return 404.
        /// </summary>
        /// <param name="courseId">The course id from the route.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the course details; 401 anonymous; 403 neither student nor staff; 404 unknown course (or unpublished for students).</returns>
        [HttpGet("{courseId:int}")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(500)]
        public async Task<ActionResult<CourseDetailsDTO>> GetCourseDetails(
            int courseId, CancellationToken cancellationToken = default) =>
            (await courseService.GetCourseDetailsAsync(courseId, GetStudentId(), GetStaffId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Purchases a published course for the calling student: an optional prepaid code discounts the
        /// price, and the remainder is deducted from the student's wallet.
        /// </summary>
        /// <param name="courseId">The course id from the route.</param>
        /// <param name="dto">Payment method id and optional prepaid code number.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the purchase receipt; 400 invalid payment method/code; 401 anonymous; 403 staff token; 404 unknown course; 409 already enrolled / not active / unpublished / insufficient wallet / code reused.</returns>
        [HttpPost("{courseId:int}/purchase")]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(409), ProducesResponseType(500)]
        public async Task<ActionResult<CoursePurchaseResultDTO>> PurchaseCourse(
            int courseId, [FromBody] PurchaseCourseRequestDTO dto, CancellationToken cancellationToken = default) =>
            (await courseService.PurchaseCourseAsync(courseId, dto, GetStudentId(), cancellationToken)).ToActionResult();

        // Student id carried by the caller's JWT (null for staff-only tokens), or null when absent/invalid.
        private int? GetStudentId() =>
            int.TryParse(User.FindFirst(TokenService.StudentIdClaim)?.Value, out var id) && id > 0 ? id : null;

        // Staff id carried by the caller's JWT (null for student tokens), or null when absent/invalid.
        private int? GetStaffId() =>
            int.TryParse(User.FindFirst(TokenService.StaffIdClaim)?.Value, out var id) && id > 0 ? id : null;
    }
}
