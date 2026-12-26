using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using S3bthalkDataAccess.Models;
using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Audit;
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
    public class CourseService(S3bthalkDbContext context, IAuditService auditService, ILogger<CourseService> logger) : ICourseService
    {
        private readonly S3bthalkDbContext _context = context ?? throw new ArgumentNullException(nameof(context));
        private readonly IAuditService _auditService = auditService ?? throw new ArgumentNullException(nameof(auditService));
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

                // A student can have several enrollment rows for one course over time (e.g. an expired
                // enrollment deactivated at repurchase plus the new active one), so evaluate them all:
                // any currently valid row grants access, regardless of older rows.
                var enrollments = await _context.Enrollments
                    .AsNoTracking()
                    .Where(e => e.StudentId == studentId && e.CourseId == courseId)
                    .Select(e => new { e.Id, e.EnrolledAt, e.ExpiresAt, e.IsActive })
                    .ToListAsync(cancellationToken);

                var now = DateTime.Now;
                var result = new EnrollmentAccessCheckDTO
                {
                    StudentId = studentId,
                    CourseId = courseId,
                    CourseName = course.Name,
                    ValidityDays = course.ValidityDays
                };

                if (enrollments.Count == 0)
                {
                    result.HasAccess = false;
                    result.Reason = "NotEnrolled";
                    return ServiceResult<EnrollmentAccessCheckDTO>.Success(result);
                }

                var rows = enrollments
                    .Select(e =>
                    {
                        var expiresAt = EnrollmentValidity.ComputeExpiresAt(e.EnrolledAt, course.ValidityDays, e.ExpiresAt);
                        return new
                        {
                            e.Id,
                            e.EnrolledAt,
                            ExpiresAt = expiresAt,
                            e.IsActive,
                            IsCurrentlyValid = EnrollmentValidity.IsCurrentlyValid(e.IsActive, e.EnrolledAt, course.ValidityDays, e.ExpiresAt, now),
                            IsExpiredByDate = expiresAt is not null && expiresAt.Value < now
                        };
                    })
                    .OrderByDescending(r => r.EnrolledAt)
                    .ToList();

                if (!string.Equals(studentStatus, ActiveStatus, StringComparison.Ordinal))
                    result.Reason = "StudentNotActive";
                else if (!course.IsPublished)
                    result.Reason = "CourseInactive";
                else if (rows.Any(r => r.IsCurrentlyValid))
                    result.Reason = "Active";
                else if (rows.Any(r => r.IsExpiredByDate))
                    result.Reason = "Expired";
                else
                    result.Reason = "EnrollmentInactive";

                result.HasAccess = result.Reason == "Active";

                // IsEnrolled is the factual counterpart of the purchase guard: a currently valid
                // (flagged-active, unexpired) enrollment exists, regardless of student/course
                // status — so it is set even when HasAccess is denied for a reversible reason.
                var validRow = rows.FirstOrDefault(r => r.IsCurrentlyValid);
                result.IsEnrolled = validRow is not null;
                result.EnrollmentId = validRow?.Id;

                // The DTO dates describe the row that decided the outcome (valid row, else expired row, else newest).
                var representative = result.Reason == "Active"
                    ? rows.First(r => r.IsCurrentlyValid)
                    : result.Reason == "Expired"
                        ? rows.First(r => r.IsExpiredByDate)
                        : rows[0];
                result.EnrolledAt = representative.EnrolledAt;
                result.ExpiresAt = representative.ExpiresAt;
                result.RemainingDays = EnrollmentValidity.RemainingDays(representative.ExpiresAt, now);

                // Lazy deactivation: expired enrollments are terminal, so persist IsActive = false and
                // later queries can filter on the flag. Only the Expired reason flips them —
                // StudentNotActive/CourseInactive are reversible states and must leave flags untouched.
                // The conditional update makes concurrent checks idempotent. A failed flip is logged but
                // never changes the check result above, which was computed from the enrollments' dates.
                var expiredFlaggedIds = result.Reason == "Expired"
                    ? rows.Where(r => r.IsExpiredByDate && r.IsActive).Select(r => r.Id).ToList()
                    : new List<int>();
                if (expiredFlaggedIds.Count > 0)
                {
                    try
                    {
                        var flipped = await _context.Enrollments
                            .Where(e => expiredFlaggedIds.Contains(e.Id) && e.IsActive)
                            .ExecuteUpdateAsync(s => s.SetProperty(e => e.IsActive, false), cancellationToken);
                        if (flipped > 0)
                        {
                            _logger.LogInformation(
                                "Enrollments {EnrollmentIds} (student {StudentId}, course {CourseId}) deactivated after expiry",
                                string.Join(",", expiredFlaggedIds), studentId, courseId);
                            await _auditService.LogAsync(new AuditEventDTO
                            {
                                EventType = AuditEventTypes.EnrollmentDeactivated,
                                Outcome = AuditOutcomes.Success,
                                StatusCode = 200,
                                Reason = "Expired",
                                TargetType = "Enrollment",
                                TargetId = representative.Id,
                                HttpMethod = "GET",
                                RequestPath = $"/api/Courses/student/{studentId}/access/{courseId}",
                                Details = $"EnrollmentIds={string.Join(",", expiredFlaggedIds)};StudentId={studentId};CourseId={courseId}"
                            }, cancellationToken);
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

                // Snapshot for the audit trail (old -> new details) before applying the patch.
                var before = new
                {
                    course.Name,
                    course.Description,
                    course.ThumbnailUrl,
                    course.Grade,
                    course.AcademicTrack,
                    course.Price,
                    course.IsPublished,
                    course.ValidityDays
                };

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

                await _auditService.LogAsync(new AuditEventDTO
                {
                    EventType = AuditEventTypes.CourseUpdated,
                    Outcome = AuditOutcomes.Success,
                    StatusCode = 200,
                    TargetType = "Course",
                    TargetId = courseId,
                    HttpMethod = "PATCH",
                    RequestPath = $"/api/Courses/{courseId}",
                    Details = $"StaffId={requestingStaffId};Name:{before.Name}->{course.Name};Grade:{before.Grade}->{course.Grade};" +
                        $"AcademicTrack:{before.AcademicTrack}->{course.AcademicTrack};Price:{before.Price}->{course.Price};" +
                        $"IsPublished:{before.IsPublished}->{course.IsPublished};ValidityDays:{before.ValidityDays}->{course.ValidityDays}"
                }, cancellationToken);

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
                await _auditService.LogAsync(new AuditEventDTO
                {
                    EventType = AuditEventTypes.CourseDeactivated,
                    Outcome = AuditOutcomes.Success,
                    StatusCode = 200,
                    TargetType = "Course",
                    TargetId = courseId,
                    HttpMethod = "DELETE",
                    RequestPath = $"/api/Courses/{courseId}",
                    Details = $"StaffId={requestingStaffId}"
                }, cancellationToken);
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

        /// <summary>
        /// Lists every course regardless of publication state (staff only), newest catalogue order
        /// by grade then name, one page at a time.
        /// </summary>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="page">1-based page number.</param>
        /// <param name="pageSize">Page size, clamped to 200.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>One page of all courses, or 400/403/500 failures.</returns>
        public async Task<ServiceResult<List<CourseSummaryDTO>>> GetAllCoursesAsync(
            int? requestingStaffId, int page = 1, int pageSize = 50, CancellationToken cancellationToken = default)
        {
            const string operation = "GetAllCourses";

            if (requestingStaffId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not staff");
                return ServiceResult<List<CourseSummaryDTO>>.Failure(403, "Only staff members can list all courses.");
            }
            if (page < 1 || pageSize < 1)
            {
                FailureLogger.ReportRejection(_logger, operation, "invalid paging");
                return ServiceResult<List<CourseSummaryDTO>>.Failure(400, "Page and pageSize must be at least 1.");
            }
            pageSize = Math.Min(pageSize, MaxPageSize);

            try
            {
                var courses = await _context.Courses
                    .AsNoTracking()
                    .OrderBy(c => c.Grade)
                    .ThenBy(c => c.Name)
                    .ThenBy(c => c.Id)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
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
                    .ToListAsync(cancellationToken);

                return ServiceResult<List<CourseSummaryDTO>>.Success(courses);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<List<CourseSummaryDTO>>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Browses the published-course catalogue with optional filters (name contains, grade,
        /// academic track, price range, release-date range over <c>CreatedAt</c>) and ordering
        /// (name / price / newest / oldest). Available to staff and to any authenticated student.
        /// </summary>
        /// <param name="requestingStudentId">Student id from the caller's claims, if a student.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims, if staff.</param>
        /// <param name="filter">Paging plus the optional catalogue filters; every filter is optional.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>One page of published courses, or 400/403/500 failures.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="filter"/> is <c>null</c>.</exception>
        public async Task<ServiceResult<List<PublishedCourseDTO>>> GetPublishedCoursesAsync(
            int? requestingStudentId, int? requestingStaffId, PublishedCoursesFilterDTO filter, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(filter);
            const string operation = "GetPublishedCourses";

            if (requestingStaffId is not > 0 && requestingStudentId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is neither student nor staff");
                return ServiceResult<List<PublishedCourseDTO>>.Failure(403, "Only students and staff can browse courses.");
            }

            // Validate the filter up front: every rule the query below relies on is checked once,
            // here, so the EF query stays a straight-line composition of optional Where clauses.
            var page = filter.Page;
            var pageSize = Math.Min(filter.PageSize, MaxPageSize);
            var sortBy = string.IsNullOrWhiteSpace(filter.SortBy) ? "name" : filter.SortBy.Trim().ToLowerInvariant();

            if (page < 1 || filter.PageSize < 1)
            {
                FailureLogger.ReportRejection(_logger, operation, "invalid paging");
                return ServiceResult<List<PublishedCourseDTO>>.Failure(400, "Page and pageSize must be at least 1.");
            }
            if (sortBy is not ("name" or "price" or "newest" or "oldest"))
            {
                FailureLogger.ReportRejection(_logger, operation, "invalid sortBy");
                return ServiceResult<List<PublishedCourseDTO>>.Failure(400, "SortBy must be one of: name, price, newest, oldest.");
            }
            if ((filter.GradeId.HasValue && filter.GradeId.Value <= 0)
                || (filter.AcademicTrackId.HasValue && filter.AcademicTrackId.Value <= 0)
                || (filter.MinPrice.HasValue && filter.MinPrice.Value < 0)
                || (filter.MaxPrice.HasValue && filter.MaxPrice.Value < 0))
            {
                FailureLogger.ReportRejection(_logger, operation, "invalid filter value");
                return ServiceResult<List<PublishedCourseDTO>>.Failure(400, "Filter values must be positive ids / non-negative prices.");
            }
            if (filter.MinPrice.HasValue && filter.MaxPrice.HasValue && filter.MinPrice.Value > filter.MaxPrice.Value)
            {
                FailureLogger.ReportRejection(_logger, operation, "minPrice greater than maxPrice");
                return ServiceResult<List<PublishedCourseDTO>>.Failure(400, "MinPrice must not be greater than MaxPrice.");
            }
            if (filter.ReleasedFrom.HasValue && filter.ReleasedTo.HasValue && filter.ReleasedFrom.Value > filter.ReleasedTo.Value)
            {
                FailureLogger.ReportRejection(_logger, operation, "releasedFrom after releasedTo");
                return ServiceResult<List<PublishedCourseDTO>>.Failure(400, "ReleasedFrom must not be after ReleasedTo.");
            }

            try
            {
                // One projected query: start from the published catalogue, narrow by whichever
                // filters were supplied, order, page, then project only the card fields.
                var query = _context.Courses
                    .AsNoTracking()
                    .Where(c => c.IsPublished);

                if (!string.IsNullOrWhiteSpace(filter.Name))
                {
                    var name = filter.Name.Trim();
                    query = query.Where(c => c.Name.Contains(name));
                }
                if (filter.GradeId.HasValue)
                    query = query.Where(c => c.Grade == filter.GradeId.Value);
                if (filter.AcademicTrackId.HasValue)
                    query = query.Where(c => c.AcademicTrack == filter.AcademicTrackId.Value);
                if (filter.MinPrice.HasValue)
                    query = query.Where(c => c.Price >= filter.MinPrice.Value);
                if (filter.MaxPrice.HasValue)
                    query = query.Where(c => c.Price <= filter.MaxPrice.Value);
                if (filter.ReleasedFrom.HasValue)
                    query = query.Where(c => c.CreatedAt >= filter.ReleasedFrom.Value);
                if (filter.ReleasedTo.HasValue)
                    query = query.Where(c => c.CreatedAt <= filter.ReleasedTo.Value);

                // Every ordering ends with Id so paging stays stable between requests.
                var ordered = sortBy switch
                {
                    "price" => query.OrderBy(c => c.Price).ThenBy(c => c.Name),
                    "newest" => query.OrderByDescending(c => c.CreatedAt),
                    "oldest" => query.OrderBy(c => c.CreatedAt),
                    _ => query.OrderBy(c => c.Name)
                };

                var courses = await ordered
                    .ThenBy(c => c.Id)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(c => new PublishedCourseDTO
                    {
                        CourseId = c.Id,
                        Name = c.Name,
                        ThumbnailUrl = c.ThumbnailUrl,
                        Price = c.Price,
                        ValidityDays = c.ValidityDays,
                        GradeId = c.Grade,
                        GradeName = c.GradeNavigation.GradeName,
                        AcademicTrackId = c.AcademicTrack,
                        AcademicTrackName = c.AcademicTrackNavigation.TrackName,
                        CreatedAt = c.CreatedAt
                    })
                    .ToListAsync(cancellationToken);

                return ServiceResult<List<PublishedCourseDTO>>.Success(courses);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<List<PublishedCourseDTO>>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// The course details page for one course: full course information, lesson counts (total
        /// and free-preview), and — for student callers — their own enrollment state so the UI can
        /// show Buy vs Open. Staff may view unpublished courses; students may not (404, so drafts
        /// stay invisible in the catalogue).
        /// </summary>
        /// <param name="courseId"><c>Courses.id</c> (must be positive).</param>
        /// <param name="requestingStudentId">Student id from the caller's claims, if a student.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims, if staff.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The course details, or 403/404/500 failures.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="courseId"/> is not positive.</exception>
        public async Task<ServiceResult<CourseDetailsDTO>> GetCourseDetailsAsync(
            int courseId, int? requestingStudentId, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            if (courseId <= 0)
                throw new ArgumentOutOfRangeException(nameof(courseId), courseId, "Course id must be positive.");
            const string operation = "GetCourseDetails";

            if (requestingStaffId is not > 0 && requestingStudentId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is neither student nor staff");
                return ServiceResult<CourseDetailsDTO>.Failure(403, "Only students and staff can view course details.");
            }

            try
            {
                // One projected round-trip for the course itself, counts included.
                var details = await _context.Courses
                    .AsNoTracking()
                    .Where(c => c.Id == courseId)
                    .Select(c => new CourseDetailsDTO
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
                        ValidityDays = c.ValidityDays,
                        CreatedAt = c.CreatedAt,
                        IsPublished = c.IsPublished,
                        LessonsCount = c.Lessons.Count,
                        FreePreviewLessonsCount = c.Lessons.Count(l => l.IsFreePreview),
                        IsEnrolled = false,
                        HasAccess = false
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (details is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "course not found");
                    return ServiceResult<CourseDetailsDTO>.Failure(404, "Course not found.");
                }

                // Students only ever see published courses here — the same visibility rule as the
                // catalogue. Staff (who maintain drafts) pass through.
                if (requestingStaffId is not > 0 && !details.IsPublished)
                {
                    FailureLogger.ReportRejection(_logger, operation, "course is not published");
                    return ServiceResult<CourseDetailsDTO>.Failure(404, "Course not found.");
                }

                // For student callers, fold in their enrollment state by reusing the access check
                // (validity computation and lazy expiry live there, in one place). A failed check
                // (e.g. a stale token whose student no longer exists) leaves the flags false
                // rather than failing the whole details page.
                if (requestingStudentId is > 0)
                {
                    var access = await CheckEnrollmentAccessAsync(
                        requestingStudentId.Value, courseId, requestingStudentId, null, cancellationToken);
                    if (access.IsSuccess)
                    {
                        details.IsEnrolled = access.Data!.IsEnrolled;
                        details.HasAccess = access.Data.HasAccess;
                    }
                }

                return ServiceResult<CourseDetailsDTO>.Success(details);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<CourseDetailsDTO>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Purchases a published course for the calling student: an optional prepaid code discounts the
        /// price first (percentage or free, course-specific codes bound to their course, each code
        /// redeemable once per student), then the remainder is deducted from the wallet and the active
        /// enrollment is created — atomically, in one transaction. Expired-but-still-flagged enrollments
        /// are deactivated inside the transaction so repurchase can proceed.
        /// </summary>
        /// <param name="courseId"><c>Courses.id</c> (must be positive).</param>
        /// <param name="dto">Payment method id and optional prepaid code number.</param>
        /// <param name="requestingStudentId">Student id from the caller's claims; required here (self-purchase only).</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The purchase receipt, or 400/403/404/409/500 failures.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="courseId"/> is not positive.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="dto"/> is <c>null</c>.</exception>
        public async Task<ServiceResult<CoursePurchaseResultDTO>> PurchaseCourseAsync(
            int courseId, PurchaseCourseRequestDTO dto, int? requestingStudentId, CancellationToken cancellationToken = default)
        {
            if (courseId <= 0)
                throw new ArgumentOutOfRangeException(nameof(courseId), courseId, "Course id must be positive.");
            ArgumentNullException.ThrowIfNull(dto);
            const string operation = "PurchaseCourse";

            if (requestingStudentId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not a student");
                return ServiceResult<CoursePurchaseResultDTO>.Failure(403, "Only students can purchase courses.");
            }

            try
            {
                var student = await _context.Students
                    .AsNoTracking()
                    .Where(s => s.Id == requestingStudentId.Value)
                    .Select(s => new { s.Id, s.PersonId, s.Status, s.WalletBalance })
                    .FirstOrDefaultAsync(cancellationToken);
                if (student is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "student not found");
                    return ServiceResult<CoursePurchaseResultDTO>.Failure(404, "Student not found.");
                }
                if (!string.Equals(student.Status, ActiveStatus, StringComparison.Ordinal))
                {
                    FailureLogger.ReportRejection(_logger, operation, "student is not active");
                    return ServiceResult<CoursePurchaseResultDTO>.Failure(409, "Student is not active.");
                }

                var course = await _context.Courses
                    .AsNoTracking()
                    .Where(c => c.Id == courseId)
                    .Select(c => new { c.Id, c.Name, c.Price, c.IsPublished, c.ValidityDays })
                    .FirstOrDefaultAsync(cancellationToken);
                if (course is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "course not found");
                    return ServiceResult<CoursePurchaseResultDTO>.Failure(404, "Course not found.");
                }
                if (!course.IsPublished)
                {
                    FailureLogger.ReportRejection(_logger, operation, "course is not published");
                    return ServiceResult<CoursePurchaseResultDTO>.Failure(409, "This course is not available for purchase.");
                }

                var paymentMethodName = await _context.PaymentMethods
                    .AsNoTracking()
                    .Where(m => m.Id == dto.PaymentMethodId)
                    .Select(m => m.MethodName)
                    .FirstOrDefaultAsync(cancellationToken);
                if (paymentMethodName is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "payment method does not exist");
                    return ServiceResult<CoursePurchaseResultDTO>.Failure(400, "Payment method does not exist.");
                }

                var now = DateTime.Now;
                var existing = await _context.Enrollments
                    .AsNoTracking()
                    .Where(e => e.StudentId == student.Id && e.CourseId == courseId)
                    .Select(e => new { e.Id, e.EnrolledAt, e.ExpiresAt, e.IsActive })
                    .ToListAsync(cancellationToken);

                var alreadyActive = existing.Any(e => EnrollmentValidity.IsCurrentlyValid(
                    e.IsActive, e.EnrolledAt, course.ValidityDays, e.ExpiresAt, now));
                if (alreadyActive)
                {
                    FailureLogger.ReportRejection(_logger, operation, "student already enrolled");
                    return ServiceResult<CoursePurchaseResultDTO>.Failure(409, "You are already enrolled in this course.");
                }
                // Flagged active but no longer valid (expired): deactivated in the purchase transaction.
                var expiredEnrollmentIds = existing
                    .Where(e => e.IsActive && !EnrollmentValidity.IsCurrentlyValid(
                        e.IsActive, e.EnrolledAt, course.ValidityDays, e.ExpiresAt, now))
                    .Select(e => e.Id)
                    .ToList();

                var paidAmount = course.Price;
                int? prepaidCodeId = null;
                if (!string.IsNullOrWhiteSpace(dto.PrepaidCodeNumber))
                {
                    var codeNumber = dto.PrepaidCodeNumber.Trim();
                    var code = await _context.PrepaidCodes
                        .AsNoTracking()
                        .Where(c => c.CodeNumber == codeNumber)
                        .Select(c => new { c.Id, c.CourseId, c.PercentegeDiscount, c.GiveFree, c.IsActive })
                        .FirstOrDefaultAsync(cancellationToken);
                    if (code is null)
                    {
                        FailureLogger.ReportRejection(_logger, operation, "invalid prepaid code");
                        return ServiceResult<CoursePurchaseResultDTO>.Failure(400, "Invalid prepaid code.");
                    }
                    if (!code.IsActive)
                    {
                        FailureLogger.ReportRejection(_logger, operation, "inactive prepaid code");
                        return ServiceResult<CoursePurchaseResultDTO>.Failure(400, "This prepaid code is not active.");
                    }
                    if (code.CourseId.HasValue && code.CourseId.Value != courseId)
                    {
                        FailureLogger.ReportRejection(_logger, operation, "prepaid code is for another course");
                        return ServiceResult<CoursePurchaseResultDTO>.Failure(400, "This prepaid code is not valid for this course.");
                    }

                    var alreadyRedeemed = await _context.Enrollments
                        .AsNoTracking()
                        .AnyAsync(e => e.StudentId == student.Id && e.CodeId == code.Id, cancellationToken);
                    if (alreadyRedeemed)
                    {
                        FailureLogger.ReportRejection(_logger, operation, "prepaid code already redeemed by student");
                        return ServiceResult<CoursePurchaseResultDTO>.Failure(409, "This prepaid code has already been used by you.");
                    }

                    prepaidCodeId = code.Id;
                    paidAmount = code.GiveFree
                        ? 0m
                        : Math.Round(course.Price * (100 - Math.Clamp(code.PercentegeDiscount, 0, 100)) / 100m, 2, MidpointRounding.AwayFromZero);
                }

                if (student.WalletBalance < paidAmount)
                {
                    FailureLogger.ReportRejection(_logger, operation, "insufficient wallet balance");
                    return ServiceResult<CoursePurchaseResultDTO>.Failure(409, "Insufficient wallet balance.");
                }

                var enrollment = new Enrollment
                {
                    StudentId = student.Id,
                    CourseId = courseId,
                    EnrolledAt = now,
                    ExpiresAt = EnrollmentValidity.ComputeExpiresAt(now, course.ValidityDays, null),
                    PaidAmount = paidAmount,
                    PaymentMethod = dto.PaymentMethodId,
                    IsActive = true,
                    ActivatedBy = null,
                    UsedCode = prepaidCodeId.HasValue,
                    CodeId = prepaidCodeId
                };

                await using (var transaction = await _context.Database.BeginTransactionAsync(cancellationToken))
                {
                    try
                    {
                        if (expiredEnrollmentIds.Count > 0)
                        {
                            await _context.Enrollments
                                .Where(e => expiredEnrollmentIds.Contains(e.Id) && e.IsActive)
                                .ExecuteUpdateAsync(s => s.SetProperty(e => e.IsActive, false), cancellationToken);
                        }

                        // Atomic conditional deduction: only succeeds while the stored balance still covers the price.
                        var deducted = await _context.Students
                            .Where(s => s.Id == student.Id && s.WalletBalance >= paidAmount)
                            .ExecuteUpdateAsync(s => s.SetProperty(x => x.WalletBalance, x => x.WalletBalance - paidAmount), cancellationToken);
                        if (deducted == 0)
                        {
                            await transaction.RollbackAsync(cancellationToken);
                            FailureLogger.ReportRejection(_logger, operation, "insufficient wallet balance");
                            return ServiceResult<CoursePurchaseResultDTO>.Failure(409, "Insufficient wallet balance.");
                        }

                        _context.Enrollments.Add(enrollment);
                        await _context.SaveChangesAsync(cancellationToken);
                        await transaction.CommitAsync(cancellationToken);
                    }
                    catch (DbUpdateException ex)
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        return DbErrorHelper.Translate<CoursePurchaseResultDTO>(ex, _logger, operation);
                    }
                    catch (Exception)
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        throw;
                    }
                }

                _logger.LogInformation(
                    "Student {StudentId} purchased course {CourseId}: enrollment {EnrollmentId}, paid {PaidAmount} via {PaymentMethod}, prepaidCode {PrepaidCodeId}",
                    student.Id, courseId, enrollment.Id, paidAmount, dto.PaymentMethodId, prepaidCodeId);

                // Successful purchases are audited here; failed attempts (400/409) are audited by
                // AuditMiddleware. The prepaid code number itself is never logged.
                await _auditService.LogAsync(new AuditEventDTO
                {
                    EventType = AuditEventTypes.CoursePurchased,
                    Outcome = AuditOutcomes.Success,
                    StatusCode = 200,
                    ActorPersonId = student.PersonId,
                    TargetType = "Course",
                    TargetId = courseId,
                    HttpMethod = "POST",
                    RequestPath = $"/api/Courses/{courseId}/purchase",
                    Details = $"StudentId={student.Id};EnrollmentId={enrollment.Id};PaidAmount={paidAmount};" +
                        $"PaymentMethodId={dto.PaymentMethodId};UsedPrepaidCode={prepaidCodeId.HasValue}"
                }, cancellationToken);

                return ServiceResult<CoursePurchaseResultDTO>.Success(new CoursePurchaseResultDTO
                {
                    EnrollmentId = enrollment.Id,
                    StudentId = student.Id,
                    CourseId = courseId,
                    CourseName = course.Name,
                    EnrolledAt = enrollment.EnrolledAt,
                    ExpiresAt = enrollment.ExpiresAt,
                    ValidityDays = course.ValidityDays,
                    OriginalPrice = course.Price,
                    PaidAmount = paidAmount,
                    PaymentMethodName = paymentMethodName,
                    UsedPrepaidCode = prepaidCodeId.HasValue,
                    RemainingWalletBalance = student.WalletBalance - paidAmount
                });
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<CoursePurchaseResultDTO>.Failure(500, "Internal server error");
            }
        }

        private const int MaxPageSize = 200;

        // True when the caller is staff or is exactly the student being accessed.
        private static bool IsOwnerOrStaff(int studentId, int? requestingStudentId, int? requestingStaffId) =>
            requestingStaffId is > 0 || requestingStudentId == studentId;
    }
}
