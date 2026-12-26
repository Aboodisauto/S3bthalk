using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using S3bthalk.Helpers;
using S3bthalkServiceLayer.DTOs.Lessons;
using S3bthalkServiceLayer.Services;

namespace S3bthalkDataAccess.Controllers
{
    /// <summary>
    /// Course lessons: a slim contents preview for browsing a course, the gated endpoint that serves
    /// the actual learning material (videos/PDFs/…) and records views, plus staff-only maintenance.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class LessonsController(ILessonService lessonService) : ControllerBase
    {
        /// <summary>
        /// Previews a course's lessons: names, order, and each content's title, type and video duration.
        /// No content URLs are exposed here.
        /// </summary>
        /// <param name="courseId">The course id from the route.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the visible lesson previews; 401 anonymous; 403 non-active student; 404 unknown course.</returns>
        [HttpGet("course/{courseId:int}")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(500)]
        public async Task<ActionResult<List<LessonPreviewDTO>>> GetLessonsByCourse(
            int courseId, CancellationToken cancellationToken = default) =>
            (await lessonService.GetLessonsByCourseAsync(courseId, GetStudentId(), GetStaffId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Gets a lesson's actual contents (URLs) for learning. Requires staff role, a valid enrollment
        /// in the lesson's course with the prerequisite exam (when set) passed, or a free-preview lesson.
        /// </summary>
        /// <param name="lessonId">The lesson id from the route.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the ordered contents; 401 anonymous; 403 no access / prerequisite not passed / student not active; 404 unknown lesson.</returns>
        [HttpGet("{lessonId:int}/contents")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(500)]
        public async Task<ActionResult<List<LessonContentDTO>>> GetLessonContents(
            int lessonId, CancellationToken cancellationToken = default) =>
            (await lessonService.GetLessonContentsAsync(lessonId, GetStudentId(), GetStaffId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Records that the calling student viewed a lesson, enforcing its MaxViews limit.
        /// </summary>
        /// <param name="lessonId">The lesson id from the route.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the updated view counter; 401 anonymous; 403 staff/non-student or no access; 404 unknown lesson; 409 view limit reached.</returns>
        [HttpPost("{lessonId:int}/view")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(409), ProducesResponseType(500)]
        public async Task<ActionResult<LessonViewDTO>> RecordLessonView(
            int lessonId, CancellationToken cancellationToken = default) =>
            (await lessonService.RecordLessonViewAsync(lessonId, GetStudentId(), GetStaffId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Adds a lesson to a course. Staff role required.
        /// </summary>
        /// <param name="courseId">The course id from the route.</param>
        /// <param name="dto">Lesson fields (order index auto-assigned when omitted).</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the created lesson summary; 400 invalid prerequisite exam; 401 anonymous; 403 non-staff; 404 unknown course; 409 duplicate order.</returns>
        [HttpPost("course/{courseId:int}")]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(409), ProducesResponseType(500)]
        public async Task<ActionResult<LessonSummaryDTO>> CreateLesson(
            int courseId, [FromBody] CreateLessonRequestDTO dto, CancellationToken cancellationToken = default) =>
            (await lessonService.CreateLessonAsync(courseId, dto, GetStaffId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Partially updates a lesson. Staff role required.
        /// </summary>
        /// <param name="lessonId">The lesson id from the route.</param>
        /// <param name="dto">Fields to change (0 clears RequiredExamId/MaxViews).</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 with the updated lesson summary; 400 invalid prerequisite exam; 401 anonymous; 403 non-staff; 404 unknown lesson; 409 duplicate order.</returns>
        [HttpPatch("{lessonId:int}")]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(409), ProducesResponseType(500)]
        public async Task<ActionResult<LessonSummaryDTO>> UpdateLesson(
            int lessonId, [FromBody] UpdateLessonRequestDTO dto, CancellationToken cancellationToken = default) =>
            (await lessonService.UpdateLessonAsync(lessonId, dto, GetStaffId(), cancellationToken)).ToActionResult();

        /// <summary>
        /// Removes a lesson from its course, with its contents and lesson views. Staff role required.
        /// A lesson that still has exams cannot be removed (409).
        /// </summary>
        /// <param name="lessonId">The lesson id from the route.</param>
        /// <param name="cancellationToken">Token used to cancel the request.</param>
        /// <returns>200 on removal; 401 anonymous; 403 non-staff; 404 unknown lesson; 409 lesson still has exams.</returns>
        [HttpDelete("{lessonId:int}")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404), ProducesResponseType(409), ProducesResponseType(500)]
        public async Task<IActionResult> DeleteLesson(
            int lessonId, CancellationToken cancellationToken = default) =>
            (await lessonService.DeleteLessonAsync(lessonId, GetStaffId(), cancellationToken)).ToActionResult();

        // Student id carried by the caller's JWT (null for staff-only tokens), or null when absent/invalid.
        private int? GetStudentId() =>
            int.TryParse(User.FindFirst(TokenService.StudentIdClaim)?.Value, out var id) && id > 0 ? id : null;

        // Staff id carried by the caller's JWT (null for student tokens), or null when absent/invalid.
        private int? GetStaffId() =>
            int.TryParse(User.FindFirst(TokenService.StaffIdClaim)?.Value, out var id) && id > 0 ? id : null;
    }
}
