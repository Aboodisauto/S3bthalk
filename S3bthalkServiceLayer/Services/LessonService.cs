using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using S3bthalkDataAccess.Models;
using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Audit;
using S3bthalkServiceLayer.DTOs.Lessons;
using S3bthalkServiceLayer.Helpers;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Lessons and their learning contents. The course listing is a slim preview (names, types and
    /// video durations only — no URLs, descriptions or limits) projected in a single query. Actual
    /// content URLs come from the gated per-lesson endpoint, which resolves access through the course
    /// access check (valid enrollment, published course, active student) plus the lesson's prerequisite
    /// exam, falling back to free-preview lessons: a student who is not (validly) enrolled in a
    /// published course may still browse its free-preview lessons and their contents, while every
    /// other lesson stays locked until purchase. Create/update responses are built from the tracked
    /// entity that was just saved — no re-query. Writes are staff-only and validate order uniqueness
    /// and same-course prerequisite exams before saving; deletion refuses lessons that still have exams.
    /// </summary>
    public class LessonService(S3bthalkDbContext context, ICourseService courseService, IAuditService auditService, ILogger<LessonService> logger) : ILessonService
    {
        private readonly S3bthalkDbContext _context = context ?? throw new ArgumentNullException(nameof(context));
        private readonly ICourseService _courseService = courseService ?? throw new ArgumentNullException(nameof(courseService));
        private readonly IAuditService _auditService = auditService ?? throw new ArgumentNullException(nameof(auditService));
        private readonly ILogger<LessonService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        // ContentTypes.TypeName of the video type (seeded id 1); matched by name so projections stay
        // correct even if lookup ids are ever reseeded. SQL comparison uses the CI collation.
        private const string VideoContentTypeName = "Video";

        // AttemptStatusTypes.StatusName of a finished, marked attempt.
        private const string GradedStatusName = "Graded";

        /// <summary>
        /// Previews a course's lessons (name, order, free-preview flag, content titles/types/video durations).
        /// Staff see all; a student with valid access sees all; a student without a currently valid
        /// enrollment (not enrolled, expired, or inactive enrollment) sees only the free previews of
        /// a published course; a non-active student is rejected (403).
        /// </summary>
        /// <param name="courseId"><c>Courses.id</c> (must be positive).</param>
        /// <param name="requestingStudentId">Student id from the caller's claims, if a student.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims, if staff.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The visible lesson previews, or 404/403/500 failures.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="courseId"/> is not positive.</exception>
        public async Task<ServiceResult<List<LessonPreviewDTO>>> GetLessonsByCourseAsync(
            int courseId, int? requestingStudentId, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            if (courseId <= 0)
                throw new ArgumentOutOfRangeException(nameof(courseId), courseId, "Course id must be positive.");
            const string operation = "GetLessonsByCourse";

            try
            {
                var isPublished = await _context.Courses
                    .AsNoTracking()
                    .Where(c => c.Id == courseId)
                    .Select(c => (bool?)c.IsPublished)
                    .FirstOrDefaultAsync(cancellationToken);
                if (isPublished is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "course not found");
                    return ServiceResult<List<LessonPreviewDTO>>.Failure(404, "Course not found.");
                }

                // Decide how much of the course this caller may see:
                // staff and validly enrolled students see everything; everyone else only the
                // free previews (and only of a published course).
                var freePreviewOnly = true;
                if (requestingStaffId is > 0)
                {
                    freePreviewOnly = false;
                }
                else if (requestingStudentId is > 0)
                {
                    // The caller checks their own enrollment (route carries no studentId on this endpoint).
                    var access = await _courseService.CheckEnrollmentAccessAsync(
                        requestingStudentId.Value, courseId, requestingStudentId, null, cancellationToken);

                    if (access.IsSuccess)
                    {
                        switch (access.Data!.Reason)
                        {
                            case "Active":
                                freePreviewOnly = false;
                                break;
                            case "StudentNotActive":
                                FailureLogger.ReportRejection(_logger, operation, "student is not active");
                                return ServiceResult<List<LessonPreviewDTO>>.Failure(403, "Student is not active.");
                            case "CourseInactive":
                                // Unpublished courses are invisible to students, previews included —
                                // reported as not found, matching the course details endpoint.
                                FailureLogger.ReportRejection(_logger, operation, "course is not published");
                                return ServiceResult<List<LessonPreviewDTO>>.Failure(404, "Course not found.");
                            default: // Expired (lazily deactivated by the check), EnrollmentInactive, NotEnrolled
                                freePreviewOnly = isPublished.Value;
                                break;
                        }
                    }
                    else
                    {
                        // A failed check (e.g. stale token whose student no longer exists) falls back
                        // to free previews of a published course — never to the full list.
                        freePreviewOnly = isPublished.Value;
                    }
                }

                // Free previews are a published-course surface: an unpublished course shows
                // students nothing at all (staff already bypassed this above).
                if (freePreviewOnly && !isPublished.Value)
                {
                    FailureLogger.ReportRejection(_logger, operation, "course is not published");
                    return ServiceResult<List<LessonPreviewDTO>>.Failure(404, "Course not found.");
                }

                var lessons = await ProjectPreviews(courseId, freePreviewOnly)
                    .OrderBy(l => l.OrderIndex)
                    .ThenBy(l => l.LessonId)
                    .ToListAsync(cancellationToken);

                return ServiceResult<List<LessonPreviewDTO>>.Success(lessons);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<List<LessonPreviewDTO>>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Returns a lesson's actual contents with URLs, gated by staff role, a valid enrollment in
        /// the lesson's course with its prerequisite exam (when set) passed, or the lesson being a
        /// free preview in a published course.
        /// </summary>
        /// <param name="lessonId"><c>Lessons.id</c> (must be positive).</param>
        /// <param name="requestingStudentId">Student id from the caller's claims, if a student.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims, if staff.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The ordered contents, or 404 unknown lesson / 403 denied.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="lessonId"/> is not positive.</exception>
        public async Task<ServiceResult<List<LessonContentDTO>>> GetLessonContentsAsync(
            int lessonId, int? requestingStudentId, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            if (lessonId <= 0)
                throw new ArgumentOutOfRangeException(nameof(lessonId), lessonId, "Lesson id must be positive.");
            const string operation = "GetLessonContents";

            try
            {
                var (access, failure) = await ResolveLessonAccessAsync(
                    lessonId, requestingStudentId, requestingStaffId, operation, cancellationToken);
                if (failure is not null)
                    return ServiceResult<List<LessonContentDTO>>.Failure(failure.Value.Code, failure.Value.Message);

                var contents = await _context.Contents
                    .AsNoTracking()
                    .Where(c => c.LessonId == lessonId)
                    .OrderBy(c => c.OrderIndex)
                    .ThenBy(c => c.Id)
                    .Select(c => new LessonContentDTO
                    {
                        ContentId = c.Id,
                        Title = c.Title,
                        ContentTypeId = c.ContentType,
                        ContentTypeName = c.ContentTypeNavigation.TypeName,
                        ContentUrl = c.ContentUrl,
                        OrderIndex = c.OrderIndex,
                        VideoDuration = c.ContentTypeNavigation.TypeName == VideoContentTypeName ? (int?)c.VideoDuration : null,
                        MaxViews = c.MaxViews
                    })
                    .ToListAsync(cancellationToken);

                return ServiceResult<List<LessonContentDTO>>.Success(contents);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<List<LessonContentDTO>>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Records one view of a lesson for the calling student (same access gate as the contents endpoint),
        /// incrementing <c>LessonViews.ViewCount</c> and enforcing the lesson's <c>MaxViews</c> limit.
        /// </summary>
        /// <param name="lessonId"><c>Lessons.id</c> (must be positive).</param>
        /// <param name="requestingStudentId">Student id from the caller's claims; required here.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims (staff preview content but record no student views).</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The updated counter, or 404/403/409 (view limit reached)/500 failures.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="lessonId"/> is not positive.</exception>
        public async Task<ServiceResult<LessonViewDTO>> RecordLessonViewAsync(
            int lessonId, int? requestingStudentId, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            if (lessonId <= 0)
                throw new ArgumentOutOfRangeException(nameof(lessonId), lessonId, "Lesson id must be positive.");
            const string operation = "RecordLessonView";

            try
            {
                var (access, failure) = await ResolveLessonAccessAsync(
                    lessonId, requestingStudentId, requestingStaffId, operation, cancellationToken);
                if (failure is not null)
                    return ServiceResult<LessonViewDTO>.Failure(failure.Value.Code, failure.Value.Message);

                if (access!.IsStaff || requestingStudentId is not > 0)
                {
                    FailureLogger.ReportRejection(_logger, operation, "only students record views");
                    return ServiceResult<LessonViewDTO>.Failure(403, "Only students can record lesson views.");
                }

                var view = await _context.LessonViews.FirstOrDefaultAsync(
                    v => v.LessonId == lessonId && v.StudentId == requestingStudentId.Value, cancellationToken);
                var currentCount = view?.ViewCount ?? 0;

                if (access.MaxViews.HasValue && currentCount >= access.MaxViews.Value)
                {
                    FailureLogger.ReportRejection(_logger, operation, "lesson view limit reached");
                    return ServiceResult<LessonViewDTO>.Failure(409, "The maximum number of views for this lesson has been reached.");
                }

                view ??= new LessonView { LessonId = lessonId, StudentId = requestingStudentId.Value, ViewCount = 0 };
                if (view.Id == 0)
                    _context.LessonViews.Add(view);
                view.ViewCount++;
                view.LastViewedAt = DateTime.Now;

                try
                {
                    await _context.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException ex)
                {
                    return DbErrorHelper.Translate<LessonViewDTO>(ex, _logger, operation);
                }

                return ServiceResult<LessonViewDTO>.Success(new LessonViewDTO
                {
                    LessonViewId = view.Id,
                    LessonId = lessonId,
                    StudentId = requestingStudentId.Value,
                    ViewCount = view.ViewCount,
                    LastViewedAt = view.LastViewedAt,
                    MaxViews = access.MaxViews,
                    RemainingViews = access.MaxViews.HasValue ? Math.Max(0, access.MaxViews.Value - view.ViewCount) : null
                });
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<LessonViewDTO>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Adds a lesson to a course (staff only). Order defaults to after the course's last lesson;
        /// a supplied prerequisite exam must belong to the same course. The response summary is built
        /// from the saved entity — no re-query.
        /// </summary>
        /// <param name="courseId"><c>Courses.id</c> (must be positive).</param>
        /// <param name="dto">Lesson fields, validated by model binding.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The created lesson summary, or 400/403/404/409/500 failures.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="courseId"/> is not positive.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="dto"/> is <c>null</c>.</exception>
        public async Task<ServiceResult<LessonSummaryDTO>> CreateLessonAsync(
            int courseId, CreateLessonRequestDTO dto, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            if (courseId <= 0)
                throw new ArgumentOutOfRangeException(nameof(courseId), courseId, "Course id must be positive.");
            ArgumentNullException.ThrowIfNull(dto);
            const string operation = "CreateLesson";

            if (requestingStaffId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not staff");
                return ServiceResult<LessonSummaryDTO>.Failure(403, "Only staff members can add lessons to a course.");
            }

            try
            {
                var courseExists = await _context.Courses
                    .AsNoTracking()
                    .AnyAsync(c => c.Id == courseId, cancellationToken);
                if (!courseExists)
                {
                    FailureLogger.ReportRejection(_logger, operation, "course not found");
                    return ServiceResult<LessonSummaryDTO>.Failure(404, "Course not found.");
                }

                var orderIndex = dto.OrderIndex
                    ?? ((await _context.Lessons.AsNoTracking()
                        .Where(l => l.CourseId == courseId)
                        .MaxAsync(l => (int?)l.OrderIndex, cancellationToken)) ?? 0) + 1;

                var orderTaken = await _context.Lessons
                    .AsNoTracking()
                    .AnyAsync(l => l.CourseId == courseId && l.OrderIndex == orderIndex, cancellationToken);
                if (orderTaken)
                {
                    FailureLogger.ReportRejection(_logger, operation, "duplicate order index in course");
                    return ServiceResult<LessonSummaryDTO>.Failure(409, "A lesson with the same order in this course already exists.");
                }

                int? requiredExamId = null;
                if (dto.RequiredExamId is > 0)
                {
                    var examCourseId = await _context.Exams
                        .AsNoTracking()
                        .Where(e => e.Id == dto.RequiredExamId.Value)
                        .Select(e => (int?)e.CourseId)
                        .FirstOrDefaultAsync(cancellationToken);
                    if (examCourseId is null)
                    {
                        FailureLogger.ReportRejection(_logger, operation, "required exam does not exist");
                        return ServiceResult<LessonSummaryDTO>.Failure(400, "Required exam does not exist.");
                    }
                    if (examCourseId.Value != courseId)
                    {
                        FailureLogger.ReportRejection(_logger, operation, "required exam belongs to another course");
                        return ServiceResult<LessonSummaryDTO>.Failure(400, "Required exam must belong to the same course.");
                    }
                    requiredExamId = dto.RequiredExamId.Value;
                }

                var lesson = new Lesson
                {
                    CourseId = courseId,
                    LessonName = dto.LessonName.Trim(),
                    LessonDescription = dto.LessonDescription.Trim(),
                    OrderIndex = orderIndex,
                    IsFreePreview = dto.IsFreePreview,
                    RequiredExamId = requiredExamId,
                    MaxViews = dto.MaxViews
                };
                _context.Lessons.Add(lesson);

                try
                {
                    await _context.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException ex)
                {
                    return DbErrorHelper.Translate<LessonSummaryDTO>(ex, _logger, operation);
                }

                _logger.LogInformation("Lesson {LessonId} created in course {CourseId} at order {OrderIndex}",
                    lesson.Id, courseId, orderIndex);
                await _auditService.LogAsync(new AuditEventDTO
                {
                    EventType = AuditEventTypes.LessonCreated,
                    Outcome = AuditOutcomes.Success,
                    StatusCode = 200,
                    TargetType = "Lesson",
                    TargetId = lesson.Id,
                    HttpMethod = "POST",
                    RequestPath = $"/api/Lessons/course/{courseId}",
                    Details = $"StaffId={requestingStaffId};CourseId={courseId};OrderIndex={orderIndex}"
                }, cancellationToken);

                return ServiceResult<LessonSummaryDTO>.Success(ToSummary(lesson));
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<LessonSummaryDTO>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Applies a partial update to a lesson (staff only): omitted/blank fields keep their current
        /// values, <c>RequiredExamId = 0</c> clears the prerequisite, <c>MaxViews = 0</c> clears the limit.
        /// The response summary is built from the tracked entity — no re-query.
        /// </summary>
        /// <param name="lessonId"><c>Lessons.id</c> (must be positive).</param>
        /// <param name="dto">Fields to change, validated by model binding.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The updated lesson summary, or 400/403/404/409/500 failures.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="lessonId"/> is not positive.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="dto"/> is <c>null</c>.</exception>
        public async Task<ServiceResult<LessonSummaryDTO>> UpdateLessonAsync(
            int lessonId, UpdateLessonRequestDTO dto, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            if (lessonId <= 0)
                throw new ArgumentOutOfRangeException(nameof(lessonId), lessonId, "Lesson id must be positive.");
            ArgumentNullException.ThrowIfNull(dto);
            const string operation = "UpdateLesson";

            if (requestingStaffId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not staff");
                return ServiceResult<LessonSummaryDTO>.Failure(403, "Only staff members can update lessons.");
            }

            try
            {
                var lesson = await _context.Lessons.FirstOrDefaultAsync(l => l.Id == lessonId, cancellationToken);
                if (lesson is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "lesson not found");
                    return ServiceResult<LessonSummaryDTO>.Failure(404, "Lesson not found.");
                }

                if (dto.OrderIndex.HasValue)
                {
                    var orderTaken = await _context.Lessons
                        .AsNoTracking()
                        .AnyAsync(l => l.CourseId == lesson.CourseId && l.OrderIndex == dto.OrderIndex.Value && l.Id != lessonId, cancellationToken);
                    if (orderTaken)
                    {
                        FailureLogger.ReportRejection(_logger, operation, "duplicate order index in course");
                        return ServiceResult<LessonSummaryDTO>.Failure(409, "A lesson with the same order in this course already exists.");
                    }
                }

                int? newRequiredExamId = lesson.RequiredExamId;
                if (dto.RequiredExamId.HasValue)
                {
                    if (dto.RequiredExamId.Value == 0)
                    {
                        newRequiredExamId = null;
                    }
                    else
                    {
                        var examCourseId = await _context.Exams
                            .AsNoTracking()
                            .Where(e => e.Id == dto.RequiredExamId.Value)
                            .Select(e => (int?)e.CourseId)
                            .FirstOrDefaultAsync(cancellationToken);
                        if (examCourseId is null)
                        {
                            FailureLogger.ReportRejection(_logger, operation, "required exam does not exist");
                            return ServiceResult<LessonSummaryDTO>.Failure(400, "Required exam does not exist.");
                        }
                        if (examCourseId.Value != lesson.CourseId)
                        {
                            FailureLogger.ReportRejection(_logger, operation, "required exam belongs to another course");
                            return ServiceResult<LessonSummaryDTO>.Failure(400, "Required exam must belong to the same course.");
                        }
                        newRequiredExamId = dto.RequiredExamId.Value;
                    }
                }

                // Snapshot for the audit trail (changed fields) before applying the patch.
                var before = (lesson.LessonName, lesson.LessonDescription, lesson.OrderIndex, lesson.IsFreePreview, lesson.RequiredExamId, lesson.MaxViews);

                lesson.LessonName = string.IsNullOrWhiteSpace(dto.LessonName) ? lesson.LessonName : dto.LessonName.Trim();
                lesson.LessonDescription = string.IsNullOrWhiteSpace(dto.LessonDescription) ? lesson.LessonDescription : dto.LessonDescription.Trim();
                if (dto.OrderIndex.HasValue)
                    lesson.OrderIndex = dto.OrderIndex.Value;
                if (dto.IsFreePreview.HasValue)
                    lesson.IsFreePreview = dto.IsFreePreview.Value;
                lesson.RequiredExamId = newRequiredExamId;
                if (dto.MaxViews.HasValue)
                    lesson.MaxViews = dto.MaxViews.Value == 0 ? null : dto.MaxViews.Value;

                try
                {
                    await _context.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException ex)
                {
                    return DbErrorHelper.Translate<LessonSummaryDTO>(ex, _logger, operation);
                }

                var changedFields = new List<string>();
                if (lesson.LessonName != before.LessonName) changedFields.Add("LessonName");
                if (lesson.LessonDescription != before.LessonDescription) changedFields.Add("LessonDescription");
                if (lesson.OrderIndex != before.OrderIndex) changedFields.Add("OrderIndex");
                if (lesson.IsFreePreview != before.IsFreePreview) changedFields.Add("IsFreePreview");
                if (lesson.RequiredExamId != before.RequiredExamId) changedFields.Add("RequiredExamId");
                if (lesson.MaxViews != before.MaxViews) changedFields.Add("MaxViews");

                await _auditService.LogAsync(new AuditEventDTO
                {
                    EventType = AuditEventTypes.LessonUpdated,
                    Outcome = AuditOutcomes.Success,
                    StatusCode = 200,
                    TargetType = "Lesson",
                    TargetId = lessonId,
                    HttpMethod = "PATCH",
                    RequestPath = $"/api/Lessons/{lessonId}",
                    Details = $"StaffId={requestingStaffId};CourseId={lesson.CourseId};ChangedFields={string.Join(",", changedFields)}"
                }, cancellationToken);

                return ServiceResult<LessonSummaryDTO>.Success(ToSummary(lesson));
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<LessonSummaryDTO>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Removes a lesson (staff only), deleting its contents and lesson views in the same transaction.
        /// A lesson that still has exams is refused (409) so exam and attempt history survives.
        /// </summary>
        /// <param name="lessonId"><c>Lessons.id</c> (must be positive).</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>Success, or 403/404/409/500 failures.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="lessonId"/> is not positive.</exception>
        public async Task<ServiceResult> DeleteLessonAsync(
            int lessonId, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            if (lessonId <= 0)
                throw new ArgumentOutOfRangeException(nameof(lessonId), lessonId, "Lesson id must be positive.");
            const string operation = "DeleteLesson";

            if (requestingStaffId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not staff");
                return ServiceResult.Failure(403, "Only staff members can remove lessons.");
            }

            try
            {
                var target = await _context.Lessons
                    .AsNoTracking()
                    .Where(l => l.Id == lessonId)
                    .Select(l => new { l.Id, l.CourseId })
                    .FirstOrDefaultAsync(cancellationToken);
                if (target is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "lesson not found");
                    return ServiceResult.Failure(404, "Lesson not found.");
                }

                var hasExams = await _context.Exams
                    .AsNoTracking()
                    .AnyAsync(e => e.LessonId == lessonId, cancellationToken);
                if (hasExams)
                {
                    FailureLogger.ReportRejection(_logger, operation, "lesson still has exams");
                    return ServiceResult.Failure(409, "This lesson cannot be removed because it still has exams.");
                }

                await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
                try
                {
                    await _context.LessonViews
                        .Where(v => v.LessonId == lessonId)
                        .ExecuteDeleteAsync(cancellationToken);
                    await _context.Contents
                        .Where(c => c.LessonId == lessonId)
                        .ExecuteDeleteAsync(cancellationToken);
                    await _context.Lessons
                        .Where(l => l.Id == lessonId)
                        .ExecuteDeleteAsync(cancellationToken);

                    await transaction.CommitAsync(cancellationToken);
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

                _logger.LogInformation("Lesson {LessonId} removed from course {CourseId} (with its contents and views)",
                    lessonId, target.CourseId);
                await _auditService.LogAsync(new AuditEventDTO
                {
                    EventType = AuditEventTypes.LessonDeleted,
                    Outcome = AuditOutcomes.Success,
                    StatusCode = 200,
                    TargetType = "Lesson",
                    TargetId = lessonId,
                    HttpMethod = "DELETE",
                    RequestPath = $"/api/Lessons/{lessonId}",
                    Details = $"StaffId={requestingStaffId};CourseId={target.CourseId}"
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

        // Resolved access for one lesson: the lesson's gating fields plus how the caller may proceed.
        private sealed record LessonAccessContext(
            int LessonId, int CourseId, bool IsFreePreview, int? RequiredExamId, int? MaxViews, bool IsStaff, bool HasFullAccess);

        // Single gate for the contents/view endpoints. Returns either the resolved context or the
        // (code, message) failure the caller should surface verbatim. Reuses the course access check
        // (valid enrollment, lazy expiry deactivation) and then applies the prerequisite-exam rule;
        // free-preview lessons remain reachable without an enrollment (the pre-purchase browse).
        private async Task<(LessonAccessContext? Context, (int Code, string Message)? Failure)> ResolveLessonAccessAsync(
            int lessonId, int? requestingStudentId, int? requestingStaffId, string operation, CancellationToken cancellationToken)
        {
            var lesson = await _context.Lessons
                .AsNoTracking()
                .Where(l => l.Id == lessonId)
                .Select(l => new { l.Id, l.CourseId, l.IsFreePreview, l.RequiredExamId, l.MaxViews })
                .FirstOrDefaultAsync(cancellationToken);
            if (lesson is null)
            {
                FailureLogger.ReportRejection(_logger, operation, "lesson not found");
                return (null, (404, "Lesson not found."));
            }

            LessonAccessContext Context(bool isStaff, bool hasFullAccess) =>
                new(lesson.Id, lesson.CourseId, lesson.IsFreePreview, lesson.RequiredExamId, lesson.MaxViews, isStaff, hasFullAccess);

            if (requestingStaffId is > 0)
                return (Context(isStaff: true, hasFullAccess: true), null);

            var enrolledAccess = false;
            if (requestingStudentId is > 0)
            {
                var access = await _courseService.CheckEnrollmentAccessAsync(
                    requestingStudentId.Value, lesson.CourseId, requestingStudentId, null, cancellationToken);

                if (access.IsSuccess)
                {
                    switch (access.Data!.Reason)
                    {
                        case "Active":
                            enrolledAccess = true;
                            break;
                        case "StudentNotActive":
                            FailureLogger.ReportRejection(_logger, operation, "student is not active");
                            return (null, (403, "Student is not active."));
                        case "CourseInactive":
                            FailureLogger.ReportRejection(_logger, operation, "course is not available");
                            return (null, (403, "This course is not available."));
                    }
                }
                // Expired / EnrollmentInactive / NotEnrolled / unknown profile: no enrolled access.
            }

            if (enrolledAccess)
            {
                if (lesson.RequiredExamId is > 0)
                {
                    var passed = await HasPassedRequiredExamAsync(requestingStudentId!.Value, lesson.RequiredExamId.Value, cancellationToken);
                    if (!passed)
                    {
                        FailureLogger.ReportRejection(_logger, operation, "required exam not passed");
                        return (null, (403, "Pass the required exam for this lesson first."));
                    }
                }
                return (Context(isStaff: false, hasFullAccess: true), null);
            }

            // Pre-purchase browse: a free-preview lesson's contents are open to any student,
            // enrolled or not (view recording then counts against this lesson like any other).
            if (lesson.IsFreePreview)
                return (Context(isStaff: false, hasFullAccess: false), null);

            FailureLogger.ReportRejection(_logger, operation, "no access to lesson content");
            return (null, (403, "You do not have access to this lesson."));
        }

        // True when the student has a graded attempt on the exam scoring at least its passing score
        // (a null passing score counts any graded attempt as a pass).
        private async Task<bool> HasPassedRequiredExamAsync(int studentId, int requiredExamId, CancellationToken cancellationToken)
        {
            var passingScore = await _context.Exams
                .AsNoTracking()
                .Where(e => e.Id == requiredExamId)
                .Select(e => (decimal?)e.PassingScore)
                .FirstOrDefaultAsync(cancellationToken);
            if (passingScore is null && !await _context.Exams.AsNoTracking().AnyAsync(e => e.Id == requiredExamId, cancellationToken))
                return false;

            var gradedStatusId = await _context.AttemptStatusTypes
                .AsNoTracking()
                .Where(s => s.StatusName == GradedStatusName)
                .Select(s => (int?)s.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (gradedStatusId is null)
                return false;

            return await _context.StudentAttempts
                .AsNoTracking()
                .AnyAsync(a => a.StudentId == studentId
                    && a.ExamId == requiredExamId
                    && a.Status == gradedStatusId.Value
                    && (passingScore == null || (a.TotalScore != null && a.TotalScore >= passingScore.Value)),
                    cancellationToken);
        }

        // The slim preview projection: only what a course browser needs, filtered before projecting.
        private IQueryable<LessonPreviewDTO> ProjectPreviews(int courseId, bool freePreviewOnly) =>
            _context.Lessons.AsNoTracking()
                .Where(l => l.CourseId == courseId && (!freePreviewOnly || l.IsFreePreview))
                .Select(l => new LessonPreviewDTO
                {
                    LessonId = l.Id,
                    LessonName = l.LessonName,
                    OrderIndex = l.OrderIndex,
                    IsFreePreview = l.IsFreePreview,
                    Contents = l.Contents
                        .OrderBy(c => c.OrderIndex)
                        .ThenBy(c => c.Id)
                        .Select(c => new LessonContentPreviewDTO
                        {
                            ContentId = c.Id,
                            Title = c.Title,
                            ContentTypeName = c.ContentTypeNavigation.TypeName,
                            VideoDuration = c.ContentTypeNavigation.TypeName == VideoContentTypeName ? (int?)c.VideoDuration : null
                        })
                        .ToList()
                });

        // Builds the create/update response from the entity that was just saved — id included, no re-query.
        private static LessonSummaryDTO ToSummary(Lesson lesson) => new()
        {
            LessonId = lesson.Id,
            CourseId = lesson.CourseId,
            LessonName = lesson.LessonName,
            LessonDescription = lesson.LessonDescription,
            OrderIndex = lesson.OrderIndex,
            IsFreePreview = lesson.IsFreePreview,
            RequiredExamId = lesson.RequiredExamId,
            MaxViews = lesson.MaxViews
        };
    }
}
