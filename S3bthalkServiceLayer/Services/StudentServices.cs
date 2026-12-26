using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using S3bthalkDataAccess.Models;
using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Audit;
using S3bthalkServiceLayer.DTOs.Students;
using S3bthalkServiceLayer.Helpers;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Student queries and deletion backed by the <c>Students</c>/<c>People</c>/<c>Enrollments</c> tables.
    /// Read paths are single projected, no-tracking round-trips (plus one existence probe where the
    /// contract distinguishes "not found" from "empty"); writes use batched <c>ExecuteDelete</c> inside
    /// an explicit transaction. Enrollment validity is computed as
    /// <c>EnrolledAt + Courses.ValidityDays</c> — a null <c>ValidityDays</c> falls back to the stored
    /// <c>Enrollments.ExpiresAt</c>, and null there too means the enrollment never expires.
    /// </summary>
    public class StudentServices(S3bthalkDbContext context, IAuditService auditService, ILogger<StudentServices> logger) : IStudentService
    {
        private readonly S3bthalkDbContext _context = context ?? throw new ArgumentNullException(nameof(context));
        private readonly IAuditService _auditService = auditService ?? throw new ArgumentNullException(nameof(auditService));
        private readonly ILogger<StudentServices> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        // Stored student statuses (database CHECK constraint). Compared ordinally to match the constraint exactly.
        private const string ActiveStatus = "active";

        /// <summary>The maximum page size accepted by the course-students listing.</summary>
        private const int MaxPageSize = 200;

        /// <summary>
        /// Lists active students of a course (staff-only). "Active" means the student status is
        /// <c>active</c>, the enrollment's <c>IsActive</c> flag is set and the computed expiry
        /// (<c>EnrolledAt + ValidityDays</c>, null validity = never expires) has not passed.
        /// </summary>
        /// <param name="courseId"><c>Courses.id</c> (must be positive).</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="page">1-based page number.</param>
        /// <param name="pageSize">Page size, clamped to <c>MaxPageSize</c>.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>One page of students, or 400/403/404/500 failures.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="courseId"/> is not positive.</exception>
        public async Task<ServiceResult<List<StudentListItemDTO>>> GetActiveStudentsByCourseAsync(
            int courseId, int? requestingStaffId, int page = 1, int pageSize = 50, CancellationToken cancellationToken = default)
        {
            if (courseId <= 0)
                throw new ArgumentOutOfRangeException(nameof(courseId), courseId, "Course id must be positive.");
            const string operation = "GetActiveStudentsByCourse";

            if (requestingStaffId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not staff");
                return ServiceResult<List<StudentListItemDTO>>.Failure(403, "Only staff members can list the students of a course.");
            }
            if (page < 1 || pageSize < 1)
            {
                FailureLogger.ReportRejection(_logger, operation, "invalid paging");
                return ServiceResult<List<StudentListItemDTO>>.Failure(400, "Page and pageSize must be at least 1.");
            }
            pageSize = Math.Min(pageSize, MaxPageSize);

            try
            {
                var courseExists = await _context.Courses
                    .AsNoTracking()
                    .AnyAsync(c => c.Id == courseId, cancellationToken);
                if (!courseExists)
                {
                    FailureLogger.ReportRejection(_logger, operation, "course not found");
                    return ServiceResult<List<StudentListItemDTO>>.Failure(404, "Course not found.");
                }

                // Enrollment/course dates are naive local datetimes in the database (GETDATE defaults),
                // so the comparison instant uses the same local clock instead of UTC.
                var now = DateTime.Now;

                var rows = await _context.Enrollments
                    .AsNoTracking()
                    .Where(e => e.CourseId == courseId
                        && e.IsActive
                        && e.Student.Status == ActiveStatus
                        && (e.ExpiresAt == null || e.ExpiresAt >= now)
                        && (e.Course.ValidityDays == null || e.EnrolledAt.AddDays(e.Course.ValidityDays.Value) >= now))
                    .OrderBy(e => e.EnrolledAt)
                    .ThenBy(e => e.StudentId)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(e => new
                    {
                        StudentId = e.Student.Id,
                        e.Student.StudentCode,
                        e.Student.Person.FirstName,
                        e.Student.Person.SecondName,
                        e.Student.Person.ThirdName,
                        e.Student.Person.LastName,
                        e.Student.Person.Email,
                        e.Student.Person.PhoneNumber,
                        GradeName = e.Student.GradeNavigation.GradeName,
                        AcademicTrackName = e.Student.AcademicTrackNavigation.TrackName,
                        e.EnrolledAt,
                        StoredExpiresAt = e.ExpiresAt,
                        e.Course.ValidityDays
                    })
                    .ToListAsync(cancellationToken);

                var students = rows.Select(r => new StudentListItemDTO
                {
                    StudentId = r.StudentId,
                    StudentCode = r.StudentCode,
                    FullName = BuildFullName(r.FirstName, r.SecondName, r.ThirdName, r.LastName),
                    Email = r.Email,
                    PhoneNumber = r.PhoneNumber,
                    GradeName = r.GradeName,
                    AcademicTrackName = r.AcademicTrackName,
                    EnrolledAt = r.EnrolledAt,
                    ExpiresAt = EnrollmentValidity.ComputeExpiresAt(r.EnrolledAt, r.ValidityDays, r.StoredExpiresAt),
                    IsCurrentlyValid = true // guaranteed by the query filters above; kept explicit for the contract
                }).ToList();

                return ServiceResult<List<StudentListItemDTO>>.Success(students);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<List<StudentListItemDTO>>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Finds an active student by id (staff-only) and returns their summary with every enrollment
        /// and each enrollment's computed validity. Inactive enrollments are included but flagged
        /// <c>IsCurrentlyValid = false</c> so staff can see the full history.
        /// </summary>
        /// <param name="studentId"><c>Students.id</c> (must be positive).</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>The summary, or 404/409/403/500 failures.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="studentId"/> is not positive.</exception>
        public Task<ServiceResult<StudentSummaryDTO>> FindStudentAsync(
            int studentId, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            if (studentId <= 0)
                throw new ArgumentOutOfRangeException(nameof(studentId), studentId, "Student id must be positive.");
            return FindStudentCoreAsync(
                _context.Students.AsNoTracking().Where(s => s.Id == studentId),
                requestingStaffId, "FindStudent", cancellationToken);
        }

        /// <summary>
        /// Finds an active student by unique student code (staff-only); same summary contract as the by-id find.
        /// </summary>
        /// <param name="studentCode"><c>Students.StudentCode</c>; trimmed before matching.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>The summary, or 404/409/403/500 failures.</returns>
        /// <exception cref="ArgumentException"><paramref name="studentCode"/> is null or whitespace.</exception>
        public Task<ServiceResult<StudentSummaryDTO>> FindStudentByCodeAsync(
            string studentCode, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(studentCode);
            var code = studentCode.Trim();
            return FindStudentCoreAsync(
                _context.Students.AsNoTracking().Where(s => s.StudentCode == code),
                requestingStaffId, "FindStudentByCode", cancellationToken);
        }

        /// <summary>
        /// Returns one student's own profile data (no enrollments). Caller must be the student or staff.
        /// </summary>
        /// <param name="studentId"><c>Students.id</c> (must be positive).</param>
        /// <param name="requestingStudentId">Student id from the caller's claims, if a student.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims, if staff.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>The profile data, or 404/403/500 failures.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="studentId"/> is not positive.</exception>
        public async Task<ServiceResult<StudentDataDTO>> GetStudentDataAsync(
            int studentId, int? requestingStudentId, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            if (studentId <= 0)
                throw new ArgumentOutOfRangeException(nameof(studentId), studentId, "Student id must be positive.");
            const string operation = "GetStudentData";

            if (!IsOwnerOrStaff(studentId, requestingStudentId, requestingStaffId))
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is neither the student nor staff");
                return ServiceResult<StudentDataDTO>.Failure(403, "You can only view your own student data, unless you are staff.");
            }

            try
            {
                var row = await _context.Students
                    .AsNoTracking()
                    .Where(s => s.Id == studentId)
                    .Select(s => new
                    {
                        StudentId = s.Id,
                        s.StudentCode,
                        s.Status,
                        s.StudentType,
                        s.WalletBalance,
                        s.CreatedAt,
                        s.Person.FirstName,
                        s.Person.SecondName,
                        s.Person.ThirdName,
                        s.Person.LastName,
                        s.Person.Email,
                        s.Person.PhoneNumber,
                        s.Person.Address,
                        s.Person.BirthDate,
                        s.ParentPhoneNumber,
                        GradeId = s.Grade,
                        s.GradeNavigation.GradeName,
                        AcademicTrackId = s.AcademicTrack,
                        s.AcademicTrackNavigation.TrackName,
                        CenterId = s.Center,
                        CenterName = s.CenterNavigation != null ? s.CenterNavigation.Name : null,
                        GovernateName = s.Person.Governate.GovernateName
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (row is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "student not found");
                    return ServiceResult<StudentDataDTO>.Failure(404, "Student not found.");
                }

                return ServiceResult<StudentDataDTO>.Success(new StudentDataDTO
                {
                    StudentId = row.StudentId,
                    StudentCode = row.StudentCode,
                    Status = row.Status,
                    StudentType = row.StudentType,
                    WalletBalance = row.WalletBalance,
                    CreatedAt = row.CreatedAt,
                    FirstName = row.FirstName,
                    SecondName = row.SecondName,
                    ThirdName = row.ThirdName,
                    LastName = row.LastName,
                    FullName = BuildFullName(row.FirstName, row.SecondName, row.ThirdName, row.LastName),
                    Email = row.Email,
                    PhoneNumber = row.PhoneNumber,
                    Address = row.Address,
                    BirthDate = row.BirthDate,
                    ParentPhoneNumber = row.ParentPhoneNumber,
                    GradeId = row.GradeId,
                    GradeName = row.GradeName,
                    AcademicTrackId = row.AcademicTrackId,
                    AcademicTrackName = row.TrackName,
                    CenterId = row.CenterId,
                    CenterName = row.CenterName,
                    GovernateName = row.GovernateName
                });
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<StudentDataDTO>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Deletes a student and everything the foreign keys would otherwise block on, in one transaction:
        /// answers (via attempts), attempts, lesson views and enrollments, then the student row. The person
        /// row (and its refresh tokens) is removed only when the person has neither a staff profile nor any
        /// remaining student profile. Caller must be the student or staff.
        /// </summary>
        /// <param name="studentId"><c>Students.id</c> (must be positive).</param>
        /// <param name="requestingStudentId">Student id from the caller's claims, if a student.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims, if staff.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>Success, or 404/403/400/409/500 failures.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="studentId"/> is not positive.</exception>
        public async Task<ServiceResult> DeleteStudentAsync(
            int studentId, int? requestingStudentId, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            if (studentId <= 0)
                throw new ArgumentOutOfRangeException(nameof(studentId), studentId, "Student id must be positive.");
            const string operation = "DeleteStudent";

            if (!IsOwnerOrStaff(studentId, requestingStudentId, requestingStaffId))
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is neither the student nor staff");
                return ServiceResult.Failure(403, "You can only delete your own student account, unless you are staff.");
            }

            try
            {
                var target = await _context.Students
                    .AsNoTracking()
                    .Where(s => s.Id == studentId)
                    .Select(s => new { s.Id, s.PersonId })
                    .FirstOrDefaultAsync(cancellationToken);

                if (target is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "student not found");
                    return ServiceResult.Failure(404, "Student not found.");
                }

                await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
                try
                {
                    // Children before parents, matching the FK graph. ExecuteDelete keeps each step to
                    // one round-trip without tracking the removed rows.
                    await _context.StudentAnswers
                        .Where(a => _context.StudentAttempts
                            .Where(at => at.StudentId == studentId)
                            .Select(at => at.Id)
                            .Contains(a.AttemptId))
                        .ExecuteDeleteAsync(cancellationToken);
                    await _context.StudentAttempts
                        .Where(a => a.StudentId == studentId)
                        .ExecuteDeleteAsync(cancellationToken);
                    await _context.LessonViews
                        .Where(v => v.StudentId == studentId)
                        .ExecuteDeleteAsync(cancellationToken);
                    await _context.Enrollments
                        .Where(e => e.StudentId == studentId)
                        .ExecuteDeleteAsync(cancellationToken);
                    await _context.Students
                        .Where(s => s.Id == studentId)
                        .ExecuteDeleteAsync(cancellationToken);

                    // The person goes away only when nothing else references them.
                    var personStillLinked =
                        await _context.Staff.AsNoTracking().AnyAsync(s => s.PersonId == target.PersonId, cancellationToken)
                        || await _context.Students.AsNoTracking().AnyAsync(s => s.PersonId == target.PersonId, cancellationToken);

                    var personRemoved = !personStillLinked;
                    if (personRemoved)
                    {
                        await _context.RefreshTokens
                            .Where(t => t.PersonId == target.PersonId)
                            .ExecuteDeleteAsync(cancellationToken);
                        await _context.People
                            .Where(p => p.Id == target.PersonId)
                            .ExecuteDeleteAsync(cancellationToken);
                    }

                    await transaction.CommitAsync(cancellationToken);
                    _logger.LogInformation("Deleted student {StudentId} (person {PersonId}, personRemoved {PersonRemoved})",
                        studentId, target.PersonId, personRemoved);
                    await _auditService.LogAsync(new AuditEventDTO
                    {
                        EventType = AuditEventTypes.StudentDeleted,
                        Outcome = AuditOutcomes.Success,
                        StatusCode = 200,
                        ActorPersonId = target.PersonId,
                        TargetType = "Student",
                        TargetId = studentId,
                        HttpMethod = "DELETE",
                        RequestPath = $"/api/Students/{studentId}",
                        Details = $"PersonId={target.PersonId};PersonRemoved={personRemoved};ByStaff={requestingStaffId is > 0}"
                    }, cancellationToken);
                    return ServiceResult.Success();
                }
                catch (DbUpdateException ex)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return DbErrorHelper.Translate(ex, _logger, operation);
                }
                catch (Exception)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    throw;
                }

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

        // Shared staff-only find logic for the by-id and by-code lookups.
        // Loads the student (404), rejects non-active students (409), then computes enrollment validity in memory.
        private async Task<ServiceResult<StudentSummaryDTO>> FindStudentCoreAsync(
            IQueryable<Student> studentQuery, int? requestingStaffId, string operation, CancellationToken cancellationToken)
        {
            if (requestingStaffId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not staff");
                return ServiceResult<StudentSummaryDTO>.Failure(403, "Only staff members can look up students this way.");
            }

            try
            {
                var row = await studentQuery
                    .Select(s => new
                    {
                        StudentId = s.Id,
                        s.StudentCode,
                        s.Status,
                        s.StudentType,
                        s.Person.FirstName,
                        s.Person.SecondName,
                        s.Person.ThirdName,
                        s.Person.LastName,
                        s.Person.Email,
                        s.Person.PhoneNumber,
                        s.GradeNavigation.GradeName,
                        s.AcademicTrackNavigation.TrackName,
                        CenterName = s.CenterNavigation != null ? s.CenterNavigation.Name : null,
                        s.WalletBalance,
                        s.CreatedAt,
                        Enrollments = s.Enrollments
                            .OrderByDescending(e => e.EnrolledAt)
                            .Select(e => new
                            {
                                EnrollmentId = e.Id,
                                CourseId = e.CourseId,
                                CourseName = e.Course.Name,
                                e.EnrolledAt,
                                StoredExpiresAt = e.ExpiresAt,
                                e.Course.ValidityDays,
                                e.IsActive,
                                e.PaidAmount,
                                PaymentMethodName = e.PaymentMethodNavigation.MethodName
                            })
                            .ToList()
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (row is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "student not found");
                    return ServiceResult<StudentSummaryDTO>.Failure(404, "Student not found.");
                }

                if (!string.Equals(row.Status, ActiveStatus, StringComparison.Ordinal))
                {
                    FailureLogger.ReportRejection(_logger, operation, "student is not active");
                    return ServiceResult<StudentSummaryDTO>.Failure(409, "Student is not active.");
                }

                var now = DateTime.Now;
                var summary = new StudentSummaryDTO
                {
                    StudentId = row.StudentId,
                    StudentCode = row.StudentCode,
                    Status = row.Status,
                    StudentType = row.StudentType,
                    FullName = BuildFullName(row.FirstName, row.SecondName, row.ThirdName, row.LastName),
                    Email = row.Email,
                    PhoneNumber = row.PhoneNumber,
                    GradeName = row.GradeName,
                    AcademicTrackName = row.TrackName,
                    CenterName = row.CenterName,
                    WalletBalance = row.WalletBalance,
                    CreatedAt = row.CreatedAt,
                    Enrollments = row.Enrollments.Select(e =>
                    {
                        var expiresAt = EnrollmentValidity.ComputeExpiresAt(e.EnrolledAt, e.ValidityDays, e.StoredExpiresAt);
                        return new EnrollmentSummaryDTO
                        {
                            EnrollmentId = e.EnrollmentId,
                            CourseId = e.CourseId,
                            CourseName = e.CourseName,
                            EnrolledAt = e.EnrolledAt,
                            ExpiresAt = expiresAt,
                            ValidityDays = e.ValidityDays,
                            IsActive = e.IsActive,
                            IsCurrentlyValid = EnrollmentValidity.IsCurrentlyValid(e.IsActive, e.EnrolledAt, e.ValidityDays, e.StoredExpiresAt, now),
                            PaidAmount = e.PaidAmount,
                            PaymentMethodName = e.PaymentMethodName
                        };
                    }).ToList()
                };

                return ServiceResult<StudentSummaryDTO>.Success(summary);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<StudentSummaryDTO>.Failure(500, "Internal server error");
            }
        }

        // True when the caller is staff or is exactly the student being accessed.
        private static bool IsOwnerOrStaff(int studentId, int? requestingStudentId, int? requestingStaffId) =>
            requestingStaffId is > 0 || requestingStudentId == studentId;

        // Joins the non-blank name parts (People.SecondName/ThirdName are nullable columns).
        private static string BuildFullName(string? firstName, string? secondName, string? thirdName, string? lastName) =>
            string.Join(" ", new[] { firstName, secondName, thirdName, lastName }
                .Where(part => !string.IsNullOrWhiteSpace(part))
                .Select(part => part!.Trim()));
    }
}
