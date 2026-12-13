using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Students;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Student queries and deletion. Authorization is enforced here (defense in depth on top of
    /// controller policies): staff-only operations require a staff id from the caller's claims,
    /// owner operations require the owning student's id or a staff id.
    /// </summary>
    public interface IStudentService
    {
        /// <summary>
        /// Lists the active students of one course: student status <c>active</c>, enrollment DB-active
        /// and still within its validity window (<c>EnrolledAt + Courses.ValidityDays</c>; a null
        /// <c>ValidityDays</c> means the enrollment never expires).
        /// </summary>
        /// <param name="courseId"><c>Courses.id</c> to list students for (must be positive).</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; null/non-positive is rejected with 403.</param>
        /// <param name="page">1-based page number (must be at least 1).</param>
        /// <param name="pageSize">Page size (1–200; larger values are clamped to 200).</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>The requested page, a 404 for an unknown course, or a 403 for a non-staff caller.</returns>
        Task<ServiceResult<List<StudentListItemDTO>>> GetActiveStudentsByCourseAsync(
            int courseId, int? requestingStaffId, int page = 1, int pageSize = 50, CancellationToken cancellationToken = default);

        /// <summary>
        /// Finds an active student by id and returns their summary plus all enrollments with computed validity.
        /// Staff-only.
        /// </summary>
        /// <param name="studentId"><c>Students.id</c> (must be positive).</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; null/non-positive is rejected with 403.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>The summary, a 404 when no such student exists, a 409 when the student is not active, or a 403 for a non-staff caller.</returns>
        Task<ServiceResult<StudentSummaryDTO>> FindStudentAsync(
            int studentId, int? requestingStaffId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Finds an active student by their unique student code; same contract as
        /// <see cref="FindStudentAsync(int, int?, CancellationToken)"/>.
        /// </summary>
        /// <param name="studentCode"><c>Students.StudentCode</c> (max 25 chars; matched case-insensitively by the database collation).</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; null/non-positive is rejected with 403.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>The summary, a 404 when no such student exists, a 409 when the student is not active, or a 403 for a non-staff caller.</returns>
        Task<ServiceResult<StudentSummaryDTO>> FindStudentByCodeAsync(
            string studentCode, int? requestingStaffId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Returns one student's own profile data (no enrollments). The caller must be that student
        /// or a staff member.
        /// </summary>
        /// <param name="studentId"><c>Students.id</c> (must be positive).</param>
        /// <param name="requestingStudentId">Student id from the caller's claims, if the caller is a student.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims, if the caller is staff.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>The profile data, a 404 for an unknown student, or a 403 when the caller is neither owner nor staff.</returns>
        Task<ServiceResult<StudentDataDTO>> GetStudentDataAsync(
            int studentId, int? requestingStudentId, int? requestingStaffId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Deletes a student together with their attempts/answers, lesson views, enrollments and —
        /// when the person has no staff profile and no other student profile — their person row and
        /// refresh tokens, all in one transaction. The caller must be that student or a staff member.
        /// </summary>
        /// <param name="studentId"><c>Students.id</c> (must be positive).</param>
        /// <param name="requestingStudentId">Student id from the caller's claims, if the caller is a student.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims, if the caller is staff.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>Success, a 404 for an unknown student, or a 403 when the caller is neither owner nor staff.</returns>
        Task<ServiceResult> DeleteStudentAsync(
            int studentId, int? requestingStudentId, int? requestingStaffId, CancellationToken cancellationToken = default);
    }
}
