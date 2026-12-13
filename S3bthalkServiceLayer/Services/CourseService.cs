using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using S3bthalkDataAccess.Models;
using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Courses;
using S3bthalkServiceLayer.Helpers;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Course reads for students and staff-side maintenance, backed by <c>Courses</c>/<c>Enrollments</c>.
    /// Read paths are single projected, no-tracking round-trips (plus existence probes where the contract
    /// distinguishes "not found" from "empty"/"denied"); writes load the tracked course, validate foreign
    /// keys and the (grade, name) uniqueness before saving, and translate constraint violations.
    /// Validity is computed through <see cref="EnrollmentValidity"/> and compared against
    /// <see cref="DateTime.Now"/> because the database stores naive local datetimes.
    /// </summary>
    public class CourseService(S3bthalkDbContext context, ILogger<CourseService> logger) : ICourseService
    {
        private readonly S3bthalkDbContext _context = context ?? throw new ArgumentNullException(nameof(context));
        private readonly ILogger<CourseService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        // Stored student status (database CHECK constraint). Compared ordinally to match the constraint exactly.
        private const string ActiveStatus = "active";

        /// <summary>
        /// Lists the published courses the student is actively enrolled in and still within validity
        /// (enrollment flag set, computed expiry not passed). Caller must be the student or staff.
        /// </summary>
        /// <param name="studentId"><c>Students.id</c> (must be positive).</param>
        /// <param name="requestingStudentId">Student id from the caller's claims, if a student.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims, if staff.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The active courses, newest enrollment first, or 404/409/403/500 failures.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="studentId"/> is not positive.</exception>
        public async Task<ServiceResult<List<EnrolledCourseDTO>>> GetActiveEnrolledCoursesAsync(
            int studentId, int? requestingStudentId, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            if (studentId <= 0)
                throw new ArgumentOutOfRangeException(nameof(studentId), studentId, "Student id must be positive.");
            const string operation = "GetActiveEnrolledCourses";

            if (!IsOwnerOrStaff(studentId, requestingStudentId, requestingStaffId))
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is neither the student nor staff");
                return ServiceResult<List<EnrolledCourseDTO>>.Failure(403, "You can only view your own courses, unless you are staff.");
            }

            try
            {
                var studentStatus = await _context.Students
                    .AsNoTracking()
                    .Where(s => s.Id == studentId)
                    .Select(s => s.Status)
                    .FirstOrDefaultAsync(cancellationToken);

                if (studentStatus is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "student not found");
                    return ServiceResult<List<EnrolledCourseDTO>>.Failure(404, "Student not found.");
                }
                if (!string.Equals(studentStatus, ActiveStatus, StringComparison.Ordinal))
                {
                    FailureLogger.ReportRejection(_logger, operation, "student is not active");
                    return ServiceResult<List<EnrolledCourseDTO>>.Failure(409, "Student is not active.");
                }

                var now = DateTime.Now;

                var rows = await _context.Enrollments
                    .AsNoTracking()
                    .Where(e => e.StudentId == studentId
                        && e.IsActive
                        && e.Course.IsPublished
                        && (e.ExpiresAt == null || e.ExpiresAt >= now)
                        && (e.Course.ValidityDays == null || e.EnrolledAt.AddDays(e.Course.ValidityDays.Value) >= now))
                    .OrderByDescending(e => e.EnrolledAt)
                    .ThenBy(e => e.CourseId)
                    .Select(e => new
                    {
                        EnrollmentId = e.Id,
                        CourseId = e.CourseId,
                        e.Course.Name,
                        e.Course.Description,
                        ThumbnailUrl = e.Course.ThumbnailUrl,
                        GradeName = e.Course.GradeNavigation.GradeName,
                        AcademicTrackName = e.Course.AcademicTrackNavigation.TrackName,
                        e.Course.Price,
                        e.Course.ValidityDays,
                        e.EnrolledAt,
                        StoredExpiresAt = e.ExpiresAt
                    })
                    .ToListAsync(cancellationToken);

                var courses = rows.Select(r =>
                {
                    var expiresAt = EnrollmentValidity.ComputeExpiresAt(r.EnrolledAt, r.ValidityDays, r.StoredExpiresAt);
                    return new EnrolledCourseDTO
                    {
                        EnrollmentId = r.EnrollmentId,
                        CourseId = r.CourseId,
                        Name = r.Name,
                        Description = r.Description,
                        ThumbnailUrl = r.ThumbnailUrl,
                        GradeName = r.GradeName,
                        AcademicTrackName = r.AcademicTrackName,
                        Price = r.Price,
                        ValidityDays = r.ValidityDays,
                        EnrolledAt = r.EnrolledAt,
                        ExpiresAt = expiresAt,
                        RemainingDays = EnrollmentValidity.RemainingDays(expiresAt, now),
                        IsCurrentlyValid = true // guaranteed by the query filters above; kept explicit for the contract
                    };
                }).ToList();

                return ServiceResult<List<EnrolledCourseDTO>>.Success(courses);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<List<EnrolledCourseDTO>>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Checks whether one student's enrollment in one course currently grants access.
        /// A missing enrollment reports NotEnrolled; otherwise denial reasons are evaluated in order:
        /// StudentNotActive, CourseInactive, Expired, EnrollmentInactive — otherwise Active.
        /// An expired enrollment is lazily deactivated (<c>Enrollments.IsActive = false</c>) so later
        /// list/filter queries can rely on the flag; expiry is evaluated before the flag so repeat checks
        /// still report Expired. Caller must be the student or staff.
        /// </summary>
        /// <param name="studentId"><c>Students.id</c> (must be positive).</param>
        /// <param name="courseId"><c>Courses.id</c> (must be positive).</param>
        /// <param name="requestingStudentId">Student id from the caller's claims, if a student.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims, if staff.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The access-check result (200 even when access is denied), or 404/403/500 failures.</returns>
        /// <exception cref="ArgumentOutOfRangeException">An id is not positive.</exception>
        public async Task<ServiceResult<EnrollmentAccessCheckDTO>> CheckEnrollmentAccessAsync(
            int studentId, int courseId, int? requestingStudentId, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            if (studentId <= 0)
                throw new ArgumentOutOfRangeException(nameof(studentId), studentId, "Student id must be positive.");
            if (courseId <= 0)
                throw new ArgumentOutOfRangeException(nameof(courseId), courseId, "Course id must be positive.");
            const string operation = "CheckEnrollmentAccess";

            if (!IsOwnerOrStaff(studentId, requestingStudentId, requestingStaffId))
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is neither the student nor staff");
                return ServiceResult<EnrollmentAccessCheckDTO>.Failure(403, "You can only check your own enrollments, unless you are staff.");
            }

            try
            {
                var studentStatus = await _context.Students
                    .AsNoTracking()
                    .Where(s => s.Id == studentId)
                    .Select(s => s.Status)
                    .FirstOrDefaultAsync(cancellationToken);
                if (studentStatus is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "student not found");
                    return ServiceResult<EnrollmentAccessCheckDTO>.Failure(404, "Student not found.");
                }

                var course = await _context.Courses
                    .AsNoTracking()
                    .Where(c => c.Id == courseId)
                    .Select(c => new { c.Name, c.IsPublished, c.ValidityDays })
                    .FirstOrDefaultAsync(cancellationToken);
                if (course is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "course not found");
                    return ServiceResult<EnrollmentAccessCheckDTO>.Failure(404, "Course not found.");
                }

                var enrollment = await _context.Enrollments
                    .AsNoTracking()
                    .Where(e => e.StudentId == studentId && e.CourseId == courseId)
                    .Select(e => new { e.Id, e.EnrolledAt, e.ExpiresAt, e.IsActive })
                    .FirstOrDefaultAsync(cancellationToken);

                var now = DateTime.Now;
                var result = new EnrollmentAccessCheckDTO
                {
                    StudentId = studentId,
                    CourseId = courseId,
                    CourseName = course.Name,
                    ValidityDays = course.ValidityDays
                };

                if (enrollment is null)
                {
                    result.HasAccess = false;
                    result.Reason = "NotEnrolled";
                    return ServiceResult<EnrollmentAccessCheckDTO>.Success(result);
                }

                var expiresAt = EnrollmentValidity.ComputeExpiresAt(enrollment.EnrolledAt, course.ValidityDays, enrollment.ExpiresAt);
                result.EnrolledAt = enrollment.EnrolledAt;
                result.ExpiresAt = expiresAt;
                result.RemainingDays = EnrollmentValidity.RemainingDays(expiresAt, now);

                if (!string.Equals(studentStatus, ActiveStatus, StringComparison.Ordinal))
                    result.Reason = "StudentNotActive";
                else if (!course.IsPublished)
                    result.Reason = "CourseInactive";
                else if (expiresAt is not null && expiresAt.Value < now)
                    result.Reason = "Expired";
                else if (!enrollment.IsActive)
                    result.Reason = "EnrollmentInactive";
                else
                    result.Reason = "Active";

                result.HasAccess = result.Reason == "Active";

                // Lazy deactivation: an expired enrollment is terminal, so persist IsActive = false and
                // later queries can filter on the flag. Only the Expired reason flips the enrollment —
                // StudentNotActive/CourseInactive are reversible states and must leave the flag untouched.
                // The conditional update makes concurrent checks idempotent. A failed flip is logged but
                // never changes the check result above, which was computed from the enrollment's dates.
                if (result.Reason == "Expired" && enrollment.IsActive)
                {
                    try
                    {
                        var flipped = await _context.Enrollments
                            .Where(e => e.Id == enrollment.Id && e.IsActive)
                            .ExecuteUpdateAsync(s => s.SetProperty(e => e.IsActive, false), cancellationToken);
                        if (flipped > 0)
                        {
                            _logger.LogInformation(
                                "Enrollment {EnrollmentId} (student {StudentId}, course {CourseId}) deactivated after expiry",
                                enrollment.Id, studentId, courseId);
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        FailureLogger.ReportFailure(_logger, "DeactivateExpiredEnrollment", ex);
                    }
                }
                return ServiceResult<EnrollmentAccessCheckDTO>.Success(result);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<EnrollmentAccessCheckDTO>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Applies a partial update to a course (staff only): omitted/blank fields keep their current
        /// values, <c>ValidityDays = 0</c> clears the validity window to null (never expires).
        /// Grade/track existence and the unique (grade, name) are validated before saving.
        /// </summary>
        /// <param name="courseId"><c>Courses.id</c> (must be positive).</param>
        /// <param name="dto">Fields to change, already validated by model binding.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The updated course summary, or 400/403/404/409/500 failures.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="courseId"/> is not positive.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="dto"/> is <c>null</c>.</exception>
        public async Task<ServiceResult<CourseSummaryDTO>> UpdateCourseAsync(
            int courseId, UpdateCourseRequestDTO dto, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            if (courseId <= 0)
                throw new ArgumentOutOfRangeException(nameof(courseId), courseId, "Course id must be positive.");
            ArgumentNullException.ThrowIfNull(dto);
            const string operation = "UpdateCourse";

            if (requestingStaffId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not staff");
                return ServiceResult<CourseSummaryDTO>.Failure(403, "Only staff members can update courses.");
            }

            try
            {
                var course = await _context.Courses.FirstOrDefaultAsync(c => c.Id == courseId, cancellationToken);
                if (course is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "course not found");
                    return ServiceResult<CourseSummaryDTO>.Failure(404, "Course not found.");
                }

                // Effective identity after the patch, used for the FK probes and the uniqueness check.
                var newName = string.IsNullOrWhiteSpace(dto.Name) ? course.Name : dto.Name.Trim();
                var newGrade = dto.Grade ?? course.Grade;
                var newTrack = dto.AcademicTrack ?? course.AcademicTrack;

                if (dto.Grade.HasValue
                    && !await _context.Grades.AsNoTracking().AnyAsync(g => g.Id == dto.Grade.Value, cancellationToken))
                {
                    FailureLogger.ReportRejection(_logger, operation, "grade does not exist");
                    return ServiceResult<CourseSummaryDTO>.Failure(400, "Grade does not exist.");
                }
                if (dto.AcademicTrack.HasValue
                    && !await _context.AcademicTracks.AsNoTracking().AnyAsync(t => t.Id == dto.AcademicTrack.Value, cancellationToken))
                {
                    FailureLogger.ReportRejection(_logger, operation, "academic track does not exist");
                    return ServiceResult<CourseSummaryDTO>.Failure(400, "AcademicTrack does not exist.");
                }

                var duplicate = await _context.Courses
                    .AsNoTracking()
                    .AnyAsync(c => c.Id != courseId && c.Grade == newGrade && c.Name == newName, cancellationToken);
                if (duplicate)
                {
                    FailureLogger.ReportRejection(_logger, operation, "duplicate course name for grade");
                    return ServiceResult<CourseSummaryDTO>.Failure(409, "A course with the same name already exists for this grade.");
                }

                course.Name = newName;
                course.Description = string.IsNullOrWhiteSpace(dto.Description) ? course.Description : dto.Description.Trim();
                course.ThumbnailUrl = string.IsNullOrWhiteSpace(dto.ThumbnailUrl) ? course.ThumbnailUrl : dto.ThumbnailUrl.Trim();
                course.Grade = newGrade;
                course.AcademicTrack = newTrack;
                if (dto.Price.HasValue)
                    course.Price = dto.Price.Value;
                if (dto.IsPublished.HasValue)
                    course.IsPublished = dto.IsPublished.Value;
                if (dto.ValidityDays.HasValue)
                    course.ValidityDays = dto.ValidityDays.Value == 0 ? null : dto.ValidityDays.Value;

                try
                {
                    await _context.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException ex)
                {
                    return DbErrorHelper.Translate<CourseSummaryDTO>(ex, _logger, operation);
                }

                var summary = await _context.Courses
                    .AsNoTracking()
                    .Where(c => c.Id == courseId)
                    .Select(c => new CourseSummaryDTO
                    {
                        CourseId = c.Id,
                        Name = c.Name,
                        Description = c.Description,
                        ThumbnailUrl = c.ThumbnailUrl,
                        GradeId = c.Grade,
                        GradeName = c.GradeNavigation.GradeName,
                        AcademicTrackId = c.AcademicTrack,
                        AcademicTrackName = c.AcademicTrackNavigation.TrackName,
                        Price = c.Price,
                        IsPublished = c.IsPublished,
                        ValidityDays = c.ValidityDays,
                        CreatedAt = c.CreatedAt
                    })
                    .FirstAsync(cancellationToken);

                return ServiceResult<CourseSummaryDTO>.Success(summary);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<CourseSummaryDTO>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Soft-deletes a course by setting <c>IsPublished = false</c> (staff only). Enrollments and
        /// lessons are preserved; the course stops appearing in active lists and fails access checks.
        /// Idempotent: an already inactive course still succeeds without a write.
        /// </summary>
        /// <param name="courseId"><c>Courses.id</c> (must be positive).</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>Success, or 403/404/500 failures.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="courseId"/> is not positive.</exception>
        public async Task<ServiceResult> DeleteCourseAsync(
            int courseId, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            if (courseId <= 0)
                throw new ArgumentOutOfRangeException(nameof(courseId), courseId, "Course id must be positive.");
            const string operation = "DeleteCourse";

            if (requestingStaffId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not staff");
                return ServiceResult.Failure(403, "Only staff members can delete courses.");
            }

            try
            {
                var course = await _context.Courses.FirstOrDefaultAsync(c => c.Id == courseId, cancellationToken);
                if (course is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "course not found");
                    return ServiceResult.Failure(404, "Course not found.");
                }

                if (!course.IsPublished)
                {
                    _logger.LogInformation("Course {CourseId} is already inactive; delete is a no-op", courseId);
                    return ServiceResult.Success();
                }

                course.IsPublished = false;

                try
                {
                    await _context.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException ex)
                {
                    return DbErrorHelper.Translate(ex, _logger, operation);
                }

                _logger.LogInformation("Course {CourseId} deactivated (soft delete)", courseId);
                return ServiceResult.Success();
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult.Failure(500, "Internal server error");
            }
        }

        // True when the caller is staff or is exactly the student being accessed.
        private static bool IsOwnerOrStaff(int studentId, int? requestingStudentId, int? requestingStaffId) =>
            requestingStaffId is > 0 || requestingStudentId == studentId;
    }
}
