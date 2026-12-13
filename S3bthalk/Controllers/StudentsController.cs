using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using S3bthalk.Helpers;
using S3bthalkServiceLayer.DTOs.Students;
using S3bthalkServiceLayer.Services;

namespace S3bthalkDataAccess.Controllers
{
    /// <summary>
    /// Student endpoints. Every endpoint requires an authenticated caller (forced fallback policy);
    /// staff-only operations additionally check the <c>StaffId</c> claim in the service layer, and the
    /// owner operations use the <c>StudentOwnership</c> policy (owner student or staff) plus the same
    /// check in the service layer.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class StudentsController(IStudentService studentService) : ControllerBase
    {
        /// <summary>
        /// Lists the active students of a course. Staff role required.
        /// </summary>
        /// <param name="courseId">The course id from the route.</param>
        /// <param name="page">1-based page number (default 1).</param>
        /// <param name="pageSize">Page size, 1–200 (default 50).</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the page of active students; 400 for invalid paging; 401 anonymous; 403 non-staff; 404 unknown course.</returns>
        [HttpGet("all/{courseId:int}")]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(500)]
        public async Task<ActionResult<List<StudentListItemDTO>>> GetActiveStudentsInCourse(
            int courseId, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default) =>
            (await studentService.GetActiveStudentsByCourseAsync(courseId, GetStaffId(), page, pageSize, cancellationToken)).ToActionResult();

        /// <summary>
        /// Finds an active student by id and returns the student's summary with every enrollment's computed validity. Staff role required.
        /// </summary>
        /// <param name="studentId">The student id from the route.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the summary; 401 anonymous; 403 non-staff; 404 unknown student; 409 student not active.</returns>
        [HttpGet("find/{studentId:int}")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(409), ProducesResponseType(500)]
        public async Task<ActionResult<StudentSummaryDTO>> FindStudent(
            int studentId, CancellationToken cancellationToken = default) =>
            (await studentService.FindStudentAsync(studentId, GetStaffId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Finds an active student by unique student code (query parameter) and returns the same summary as the by-id find. Staff role required.
        /// </summary>
        /// <param name="studentCode">The student code to look up, e.g. <c>?studentCode=STU-001</c>.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the summary; 400 missing code; 401 anonymous; 403 non-staff; 404 unknown code; 409 student not active.</returns>
        [HttpGet("find")]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(409), ProducesResponseType(500)]
        public async Task<ActionResult<StudentSummaryDTO>> FindStudentByCode(
            [FromQuery] string studentCode, CancellationToken cancellationToken = default) =>
            (await studentService.FindStudentByCodeAsync(studentCode, GetStaffId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Returns a student's own profile data (no enrollments). The caller must be that student or a staff member.
        /// </summary>
        /// <param name="studentId">The student id from the route (used by the StudentOwnership policy).</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the student data; 401 anonymous; 403 neither owner nor staff; 404 unknown student.</returns>
        [HttpGet("{studentId:int}")]
        [Authorize(Policy = "StudentOwnership")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(500)]
        public async Task<ActionResult<StudentDataDTO>> GetStudentData(
            int studentId, CancellationToken cancellationToken = default) =>
            (await studentService.GetStudentDataAsync(studentId, GetStudentId(), GetStaffId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Deletes a student (with their attempts, lesson views and enrollments; the person row too when nothing else references it).
        /// The caller must be that student or a staff member.
        /// </summary>
        /// <param name="studentId">The student id from the route (used by the StudentOwnership policy).</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 on deletion; 401 anonymous; 403 neither owner nor staff; 404 unknown student.</returns>
        [HttpDelete("{studentId:int}")]
        [Authorize(Policy = "StudentOwnership")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(500)]
        public async Task<IActionResult> DeleteStudent(
            int studentId, CancellationToken cancellationToken = default) =>
            (await studentService.DeleteStudentAsync(studentId, GetStudentId(), GetStaffId(), cancellationToken)).ToActionResult();

        // Student id carried by the caller's JWT (null for staff-only tokens), or null when absent/invalid.
        private int? GetStudentId() =>
            int.TryParse(User.FindFirst(TokenService.StudentIdClaim)?.Value, out var id) && id > 0 ? id : null;

        // Staff id carried by the caller's JWT (null for student tokens), or null when absent/invalid.
        private int? GetStaffId() =>
            int.TryParse(User.FindFirst(TokenService.StaffIdClaim)?.Value, out var id) && id > 0 ? id : null;
    }
}
