using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Lessons;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Course lessons and their learning contents. The course listing is a slim preview (lesson names,
    /// content titles/types/video durations — no URLs). Actual content URLs are served only by the gated
    /// lesson-content endpoint. Students are checked first through the course access check (including
    /// prerequisite-exam and lazy-expiry rules): a currently valid enrollment grants full access, while
    /// a student without one may still browse the free-preview lessons of a published course (list and
    /// contents) before purchase — every other lesson stays locked. Staff bypass the enrollment gate.
    /// Writes are staff-only.
    /// </summary>
    public interface ILessonService
    {
        /// <summary>
        /// Previews a course's lessons in order: lesson name/order/free-preview flag and each content's
        /// title, type name and video duration. No content URLs are exposed here.
        /// </summary>
        /// <param name="courseId"><c>Courses.id</c> (must be positive).</param>
        /// <param name="requestingStudentId">Student id from the caller's claims, if the caller is a student.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims, if the caller is staff.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The visible lesson previews (all for staff/validly enrolled, free previews only otherwise); 404 unknown or unpublished course, 403 non-active student.</returns>
        Task<ServiceResult<List<LessonPreviewDTO>>> GetLessonsByCourseAsync(
            int courseId, int? requestingStudentId, int? requestingStaffId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Returns the actual contents (URLs) of one lesson for learning, ordered by content order.
        /// Access: staff always; a student with a valid enrollment granting access to the course whose
        /// prerequisite exam (when the lesson has one) is passed; or any student when the lesson is a
        /// free preview — otherwise denied.
        /// </summary>
        /// <param name="lessonId"><c>Lessons.id</c> (must be positive).</param>
        /// <param name="requestingStudentId">Student id from the caller's claims, if the caller is a student.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims, if the caller is staff.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The lesson's contents with URLs, or 404 unknown lesson / 403 denied (inactive student, unpublished course, prerequisite not passed, or no access).</returns>
        Task<ServiceResult<List<LessonContentDTO>>> GetLessonContentsAsync(
            int lessonId, int? requestingStudentId, int? requestingStaffId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Records one view of a lesson for the caller (students only), enforcing the lesson's
        /// <c>MaxViews</c> limit. Access rules are the same as <see cref="GetLessonContentsAsync"/>.
        /// </summary>
        /// <param name="lessonId"><c>Lessons.id</c> (must be positive).</param>
        /// <param name="requestingStudentId">Student id from the caller's claims; required here.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims (staff may preview content but do not record student views).</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The updated view counter; 409 when the lesson's view limit is reached, 403 when not a student or no access, 404 unknown lesson.</returns>
        Task<ServiceResult<LessonViewDTO>> RecordLessonViewAsync(
            int lessonId, int? requestingStudentId, int? requestingStaffId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Adds a lesson to a course (staff only). The order index defaults to after the course's last
        /// lesson when omitted; a supplied prerequisite exam must belong to the same course.
        /// </summary>
        /// <param name="courseId"><c>Courses.id</c> (must be positive).</param>
        /// <param name="dto">Lesson fields, validated against the <c>Lessons</c> columns.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The created lesson summary (built from the saved entity, no re-query); 400 invalid prerequisite, 403 non-staff, 404 unknown course, 409 duplicate order.</returns>
        Task<ServiceResult<LessonSummaryDTO>> CreateLessonAsync(
            int courseId, CreateLessonRequestDTO dto, int? requestingStaffId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Applies a partial update to a lesson (staff only). Omitted/blank fields keep their current
        /// values; <c>RequiredExamId = 0</c> clears the prerequisite and <c>MaxViews = 0</c> clears the limit.
        /// </summary>
        /// <param name="lessonId"><c>Lessons.id</c> (must be positive).</param>
        /// <param name="dto">Fields to change, validated against the <c>Lessons</c> columns.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The updated lesson summary (built from the tracked entity, no re-query); 400/403/404/409 failures.</returns>
        Task<ServiceResult<LessonSummaryDTO>> UpdateLessonAsync(
            int lessonId, UpdateLessonRequestDTO dto, int? requestingStaffId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Removes a lesson from its course (staff only), deleting its contents and lesson views in the
        /// same transaction. A lesson that still has exams cannot be removed (409).
        /// </summary>
        /// <param name="lessonId"><c>Lessons.id</c> (must be positive).</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>Success; 403 non-staff, 404 unknown lesson, 409 lesson still has exams.</returns>
        Task<ServiceResult> DeleteLessonAsync(
            int lessonId, int? requestingStaffId, CancellationToken cancellationToken = default);
    }
}
