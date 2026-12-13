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
        /// <returns>200 with the check result (HasAccess false when denied, with a Reason); 401 anonymous; 403 neither owner nor staff; 404 unknown student or course.</returns>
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

        // Student id carried by the caller's JWT (null for staff-only tokens), or null when absent/invalid.
        private int? GetStudentId() =>
            int.TryParse(User.FindFirst(TokenService.StudentIdClaim)?.Value, out var id) && id > 0 ? id : null;

        // Staff id carried by the caller's JWT (null for student tokens), or null when absent/invalid.
        private int? GetStaffId() =>
            int.TryParse(User.FindFirst(TokenService.StaffIdClaim)?.Value, out var id) && id > 0 ? id : null;
    }
}
