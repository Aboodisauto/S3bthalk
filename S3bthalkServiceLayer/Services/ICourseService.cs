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
        /// The single enrollment check for one student in one course: whether a currently valid
        /// enrollment exists (<c>IsEnrolled</c>/<c>EnrollmentId</c>) and whether it currently grants
        /// access (<c>HasAccess</c>). The caller must be the student or a staff member. Denied checks
        /// are successful results with <c>HasAccess = false</c> and a reason (StudentNotActive,
        /// CourseInactive, NotEnrolled, EnrollmentInactive or Expired); only unknown student/course
        /// ids fail (404).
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

        /// <summary>
        /// Lists every course regardless of publication state (staff only), for management/catalogue oversight.
        /// </summary>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="page">1-based page number (must be at least 1).</param>
        /// <param name="pageSize">Page size (1–200; larger values are clamped to 200).</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>One page of all courses; 400 for invalid paging, 403 for a non-staff caller.</returns>
        Task<ServiceResult<List<CourseSummaryDTO>>> GetAllCoursesAsync(
            int? requestingStaffId, int page = 1, int pageSize = 50, CancellationToken cancellationToken = default);

        /// <summary>
        /// Browses the published-course catalogue with optional filters (name contains, grade,
        /// academic track, price range, release-date range over <c>CreatedAt</c>) and ordering
        /// (name / price / newest / oldest), one page at a time. Available to staff and to any
        /// authenticated student.
        /// </summary>
        /// <param name="requestingStudentId">Student id from the caller's claims, if the caller is a student.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims, if the caller is staff.</param>
        /// <param name="filter">Paging plus the optional catalogue filters; every filter is optional.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>One page of published courses; 400 for invalid paging/filter values or ordering, 403 when the caller is neither student nor staff.</returns>
        Task<ServiceResult<List<PublishedCourseDTO>>> GetPublishedCoursesAsync(
            int? requestingStudentId, int? requestingStaffId, PublishedCoursesFilterDTO filter, CancellationToken cancellationToken = default);

        /// <summary>
        /// The course details page for one course: full course information, lesson counts
        /// (total and free-preview), and — for student callers — their own enrollment state
        /// (<c>IsEnrolled</c>/<c>HasAccess</c>) so the UI can show Buy vs Open correctly.
        /// Staff may view any course; students only published ones (unpublished courses are
        /// reported as not found, so drafts stay invisible in the catalogue).
        /// </summary>
        /// <param name="courseId"><c>Courses.id</c> (must be positive).</param>
        /// <param name="requestingStudentId">Student id from the caller's claims, if the caller is a student.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims, if the caller is staff.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The course details; 403 when the caller is neither student nor staff, 404 for an unknown course (or an unpublished course requested by a student).</returns>
        Task<ServiceResult<CourseDetailsDTO>> GetCourseDetailsAsync(
            int courseId, int? requestingStudentId, int? requestingStaffId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Purchases a published course for the calling student (self-service only): an optional prepaid
        /// code discounts the price first (percentage or free; course-specific codes only for their course,
        /// each code redeemable once per student), and the remainder is deducted from the student's wallet
        /// in the same transaction that creates the active enrollment. An already-active enrollment is a
        /// conflict; expired enrollments are deactivated in the transaction so repurchase can proceed.
        /// </summary>
        /// <param name="courseId"><c>Courses.id</c> (must be positive).</param>
        /// <param name="dto">Payment method id and optional prepaid code number.</param>
        /// <param name="requestingStudentId">Student id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The purchase receipt; 400 invalid payment method/code, 403 non-student caller, 404 unknown student/course, 409 already enrolled / not active / unpublished / insufficient wallet / code already redeemed.</returns>
        Task<ServiceResult<CoursePurchaseResultDTO>> PurchaseCourseAsync(
            int courseId, PurchaseCourseRequestDTO dto, int? requestingStudentId, CancellationToken cancellationToken = default);
    }
}
