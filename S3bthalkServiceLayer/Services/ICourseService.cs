using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Courses;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Course reads from the student's side (active enrolled courses, enrollment access check)
    /// and staff-side course maintenance (partial update, soft delete via deactivation).
    /// Authorization is enforced here on top of the controller policies: owner operations require
    /// the owning student's id or a staff id from the caller's claims; maintenance requires staff.
    /// Enrollment validity always uses <c>EnrolledAt + Courses.ValidityDays</c> (null validity falls
    /// back to the stored <c>ExpiresAt</c>; null there too means valid forever).
    /// </summary>
    public interface ICourseService
    {
        /// <summary>
        /// Lists the published courses the student is actively enrolled in and still within validity.
        /// The caller must be the student or a staff member.
        /// </summary>
        /// <param name="studentId"><c>Students.id</c> (must be positive).</param>
        /// <param name="requestingStudentId">Student id from the caller's claims, if the caller is a student.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims, if the caller is staff.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The active courses, newest enrollment first; 404 for an unknown student, 409 for a non-active student, 403 for a caller who is neither owner nor staff.</returns>
        Task<ServiceResult<List<EnrolledCourseDTO>>> GetActiveEnrolledCoursesAsync(
            int studentId, int? requestingStudentId, int? requestingStaffId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Checks whether one student's enrollment in one course currently grants access.
        /// The caller must be the student or a staff member. Denied checks are successful results
        /// with <c>HasAccess = false</c> and a reason (StudentNotActive, CourseInactive, NotEnrolled,
        /// EnrollmentInactive or Expired); only unknown student/course ids fail (404).
        /// An expired enrollment (validity length passed) is lazily deactivated
        /// (<c>Enrollments.IsActive = false</c>) as a side effect; repeat checks still report Expired.
        /// </summary>
        /// <param name="studentId"><c>Students.id</c> (must be positive).</param>
        /// <param name="courseId"><c>Courses.id</c> (must be positive).</param>
        /// <param name="requestingStudentId">Student id from the caller's claims, if the caller is a student.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims, if the caller is staff.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The access-check result, or 404/403/500 failures.</returns>
        Task<ServiceResult<EnrollmentAccessCheckDTO>> CheckEnrollmentAccessAsync(
            int studentId, int courseId, int? requestingStudentId, int? requestingStaffId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Applies a partial update to a course (staff only). Omitted/blank fields keep their current
        /// values; <c>ValidityDays = 0</c> clears the validity window to null (never expires).
        /// </summary>
        /// <param name="courseId"><c>Courses.id</c> (must be positive).</param>
        /// <param name="dto">The fields to change; validated against the <c>Courses</c> columns/constraints.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The updated course summary; 400 for an unknown grade/track, 403 for a non-staff caller, 404 for an unknown course, 409 for a duplicate (grade, name).</returns>
        Task<ServiceResult<CourseSummaryDTO>> UpdateCourseAsync(
            int courseId, UpdateCourseRequestDTO dto, int? requestingStaffId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Soft-deletes a course by setting <c>IsPublished = false</c> (staff only). Enrollments and
        /// lessons are preserved as history; the course stops appearing in active lists and fails
        /// access checks. Idempotent: deactivating an already inactive course still succeeds.
        /// </summary>
        /// <param name="courseId"><c>Courses.id</c> (must be positive).</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>Success; 403 for a non-staff caller, 404 for an unknown course.</returns>
        Task<ServiceResult> DeleteCourseAsync(
            int courseId, int? requestingStaffId, CancellationToken cancellationToken = default);
    }
}
