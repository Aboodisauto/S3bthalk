using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using S3bthalkDataAccess.Models;
using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Audit;
using S3bthalkServiceLayer.DTOs.PrepaidCodes;
using S3bthalkServiceLayer.Helpers;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Read-only prepaid-code inspection backed by <c>PrepaidCodes</c>. Usage is never stored as a
    /// counter on the code itself: each redemption is an <c>Enrollments</c> row with <c>CodeID</c> set
    /// (and <c>UsedCode = true</c>), so "times used" is the count of those rows — codes stay active and
    /// reusable across students, with at most one redemption per student (enforced at purchase).
    /// </summary>
    public class PrepaidCodeService(S3bthalkDbContext context, IAuditService auditService, ILogger<PrepaidCodeService> logger) : IPrepaidCodeService
    {
        private readonly S3bthalkDbContext _context = context ?? throw new ArgumentNullException(nameof(context));
        private readonly IAuditService _auditService = auditService ?? throw new ArgumentNullException(nameof(auditService));
        private readonly ILogger<PrepaidCodeService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        /// <summary>The maximum page size accepted by the paged prepaid-code listings.</summary>
        private const int MaxPageSize = 200;

        /// <summary>
        /// Checks a prepaid code: existence, free (100%) vs percentage discount, course scope, and —
        /// for student callers — whether they have already redeemed it. Reasons are evaluated in order:
        /// NotFound, Inactive, WrongCourse, AlreadyRedeemed, Valid. Checking never redeems the code.
        /// </summary>
        /// <param name="dto">Code number and optionally the course the caller intends to buy.</param>
        /// <param name="requestingStudentId">Student id from the caller's claims; required here (logged-in students only).</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The check result (missing code → Exists=false), or 403/500 failures.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="dto"/> is <c>null</c>.</exception>
        /// <exception cref="ArgumentException">The code number is null or whitespace.</exception>
        public async Task<ServiceResult<PrepaidCodeCheckResultDTO>> CheckPrepaidCodeAsync(
            CheckPrepaidCodeRequestDTO dto, int? requestingStudentId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(dto);
            ArgumentException.ThrowIfNullOrWhiteSpace(dto.CodeNumber);
            const string operation = "CheckPrepaidCode";

            if (requestingStudentId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not a logged-in student");
                return ServiceResult<PrepaidCodeCheckResultDTO>.Failure(403, "Only logged-in students can check prepaid codes.");
            }

            var codeNumber = dto.CodeNumber.Trim();

            try
            {
                var code = await _context.PrepaidCodes
                    .AsNoTracking()
                    .Where(c => c.CodeNumber == codeNumber)
                    .Select(c => new
                    {
                        c.Id,
                        TypeName = c.TypeNavigation != null ? c.TypeNavigation.TypeName : null,
                        c.CourseId,
                        CourseName = c.Course != null ? c.Course.Name : null,
                        c.PercentegeDiscount,
                        c.GiveFree,
                        c.IsActive
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (code is null)
                {
                    await LogCheckFailedAsync(requestingStudentId.Value, "NotFound", dto.CourseId, cancellationToken);
                    return ServiceResult<PrepaidCodeCheckResultDTO>.Success(new PrepaidCodeCheckResultDTO
                    {
                        CodeNumber = codeNumber,
                        Exists = false,
                        IsValid = false,
                        Reason = "NotFound",
                        Message = "This prepaid code does not exist.",
                        IsFree = false,
                        DiscountPercentage = 0
                    });
                }

                var isFree = code.GiveFree || code.PercentegeDiscount >= 100;
                var result = new PrepaidCodeCheckResultDTO
                {
                    CodeNumber = codeNumber,
                    Exists = true,
                    IsFree = isFree,
                    DiscountPercentage = isFree ? 100 : Math.Clamp(code.PercentegeDiscount, 0, 100),
                    CodeTypeName = code.TypeName,
                    CourseId = code.CourseId,
                    CourseName = code.CourseName
                };

                if (!code.IsActive)
                {
                    await LogCheckFailedAsync(requestingStudentId.Value, "Inactive", dto.CourseId, cancellationToken);
                    result.Reason = "Inactive";
                    result.Message = "This prepaid code is not active.";
                    return ServiceResult<PrepaidCodeCheckResultDTO>.Success(result);
                }

                if (dto.CourseId.HasValue && code.CourseId.HasValue && code.CourseId.Value != dto.CourseId.Value)
                {
                    await LogCheckFailedAsync(requestingStudentId.Value, "WrongCourse", dto.CourseId, cancellationToken);
                    result.Reason = "WrongCourse";
                    result.Message = "This prepaid code is not valid for this course.";
                    return ServiceResult<PrepaidCodeCheckResultDTO>.Success(result);
                }

                var alreadyRedeemed = await _context.Enrollments
                    .AsNoTracking()
                    .AnyAsync(e => e.StudentId == requestingStudentId.Value && e.CodeId == code.Id, cancellationToken);
                if (alreadyRedeemed)
                {
                    await LogCheckFailedAsync(requestingStudentId.Value, "AlreadyRedeemed", dto.CourseId, cancellationToken);
                    result.Reason = "AlreadyRedeemed";
                    result.Message = "This prepaid code is already used by you.";
                    return ServiceResult<PrepaidCodeCheckResultDTO>.Success(result);
                }

                result.IsValid = true;
                result.Reason = "Valid";
                result.Message = result.IsFree
                    ? "This prepaid code makes the course free."
                    : $"This prepaid code gives {result.DiscountPercentage}% off.";
                return ServiceResult<PrepaidCodeCheckResultDTO>.Success(result);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<PrepaidCodeCheckResultDTO>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Creates a prepaid code (staff only). The id is assigned as max(id)+1 because the column has
        /// no identity; the code number must be unique (enforced here). A free code's discount is
        /// normalized to 100. The code number is never written to the audit log.
        /// </summary>
        /// <param name="dto">Code fields, validated against the <c>PrepaidCodes</c> columns.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The created code summary; 400 unknown course/type, 403 non-staff, 409 duplicate code number, 500 on failure.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="dto"/> is <c>null</c>.</exception>
        public async Task<ServiceResult<PrepaidCodeDTO>> CreatePrepaidCodeAsync(
            CreatePrepaidCodeRequestDTO dto, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(dto);
            const string operation = "CreatePrepaidCode";

            if (requestingStaffId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not staff");
                return ServiceResult<PrepaidCodeDTO>.Failure(403, "Only staff members can create prepaid codes.");
            }

            try
            {
                if (dto.CourseId is > 0
                    && !await _context.Courses.AsNoTracking().AnyAsync(c => c.Id == dto.CourseId.Value, cancellationToken))
                {
                    FailureLogger.ReportRejection(_logger, operation, "course does not exist");
                    return ServiceResult<PrepaidCodeDTO>.Failure(400, "Course does not exist.");
                }
                if (dto.Type is > 0
                    && !await _context.PrepaidCodesTypes.AsNoTracking().AnyAsync(t => t.Id == dto.Type.Value, cancellationToken))
                {
                    FailureLogger.ReportRejection(_logger, operation, "prepaid code type does not exist");
                    return ServiceResult<PrepaidCodeDTO>.Failure(400, "Prepaid code type does not exist.");
                }

                var codeNumber = dto.CodeNumber.Trim();
                var duplicate = await _context.PrepaidCodes
                    .AsNoTracking()
                    .AnyAsync(c => c.CodeNumber == codeNumber, cancellationToken);
                if (duplicate)
                {
                    FailureLogger.ReportRejection(_logger, operation, "duplicate prepaid code number");
                    return ServiceResult<PrepaidCodeDTO>.Failure(409, "A prepaid code with this number already exists.");
                }

                var discount = dto.GiveFree ? 100 : Math.Clamp(dto.PercentegeDiscount, 0, 100);
                var nextId = ((await _context.PrepaidCodes
                    .AsNoTracking()
                    .MaxAsync(c => (int?)c.Id, cancellationToken)) ?? 0) + 1;

                var code = new PrepaidCode
                {
                    Id = nextId,
                    CodeName = dto.CodeName.Trim(),
                    CodeNumber = codeNumber,
                    CourseId = dto.CourseId is > 0 ? dto.CourseId : null,
                    Type = dto.Type is > 0 ? dto.Type : null,
                    PercentegeDiscount = discount,
                    GiveFree = dto.GiveFree,
                    IsActive = dto.IsActive ?? true
                };
                _context.PrepaidCodes.Add(code);

                try
                {
                    await _context.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException ex)
                {
                    return DbErrorHelper.Translate<PrepaidCodeDTO>(ex, _logger, operation);
                }

                await _auditService.LogAsync(new AuditEventDTO
                {
                    EventType = AuditEventTypes.PrepaidCodeCreated,
                    Outcome = AuditOutcomes.Success,
                    StatusCode = 200,
                    TargetType = "PrepaidCode",
                    TargetId = code.Id,
                    HttpMethod = "POST",
                    RequestPath = "/api/PrepaidCodes",
                    Details = $"StaffId={requestingStaffId};PrepaidCodeId={code.Id};CourseId={code.CourseId};IsFree={dto.GiveFree};Discount={discount}"
                }, cancellationToken);

                return ServiceResult<PrepaidCodeDTO>.Success((await GetCodeSummaryAsync(code.Id, cancellationToken))!);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<PrepaidCodeDTO>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Lists all prepaid codes with redemption counts (staff only), ordered by name, one page at a time.
        /// </summary>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="page">1-based page number (must be at least 1).</param>
        /// <param name="pageSize">Page size (1–200; larger values are clamped to 200).</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>One page of codes; 400 invalid paging, 403 for a non-staff caller, 500 on failure.</returns>
        public async Task<ServiceResult<List<PrepaidCodeDTO>>> GetPrepaidCodesAsync(
            int? requestingStaffId, int page = 1, int pageSize = 50, CancellationToken cancellationToken = default)
        {
            const string operation = "GetPrepaidCodes";

            if (requestingStaffId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not staff");
                return ServiceResult<List<PrepaidCodeDTO>>.Failure(403, "Only staff members can list prepaid codes.");
            }
            if (page < 1 || pageSize < 1)
            {
                FailureLogger.ReportRejection(_logger, operation, "invalid paging");
                return ServiceResult<List<PrepaidCodeDTO>>.Failure(400, "Page and pageSize must be at least 1.");
            }
            pageSize = Math.Min(pageSize, MaxPageSize);

            try
            {
                var codes = await ProjectCodeSummaries()
                    .OrderBy(c => c.CodeName)
                    .ThenBy(c => c.PrepaidCodeId)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync(cancellationToken);

                return ServiceResult<List<PrepaidCodeDTO>>.Success(codes);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<List<PrepaidCodeDTO>>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Lists the students who redeemed a given code (staff only), newest redemption first.
        /// A redemption is an enrollment row carrying the code's id (there is no counter column).
        /// </summary>
        /// <param name="codeId"><c>PrepaidCodes.id</c> (must be positive).</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="page">1-based page number (must be at least 1).</param>
        /// <param name="pageSize">Page size (1–200; larger values are clamped to 200).</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The redemptions; 400 invalid paging, 403 non-staff, 404 unknown code, 500 on failure.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="codeId"/> is not positive.</exception>
        public async Task<ServiceResult<List<PrepaidCodeUsageDTO>>> GetPrepaidCodeStudentsAsync(
            int codeId, int? requestingStaffId, int page = 1, int pageSize = 50, CancellationToken cancellationToken = default)
        {
            if (codeId <= 0)
                throw new ArgumentOutOfRangeException(nameof(codeId), codeId, "Prepaid code id must be positive.");
            const string operation = "GetPrepaidCodeStudents";

            if (requestingStaffId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not staff");
                return ServiceResult<List<PrepaidCodeUsageDTO>>.Failure(403, "Only staff members can view prepaid code usages.");
            }
            if (page < 1 || pageSize < 1)
            {
                FailureLogger.ReportRejection(_logger, operation, "invalid paging");
                return ServiceResult<List<PrepaidCodeUsageDTO>>.Failure(400, "Page and pageSize must be at least 1.");
            }
            pageSize = Math.Min(pageSize, MaxPageSize);

            try
            {
                var codeExists = await _context.PrepaidCodes
                    .AsNoTracking()
                    .AnyAsync(c => c.Id == codeId, cancellationToken);
                if (!codeExists)
                {
                    FailureLogger.ReportRejection(_logger, operation, "prepaid code not found");
                    return ServiceResult<List<PrepaidCodeUsageDTO>>.Failure(404, "Prepaid code not found.");
                }

                var usages = await _context.Enrollments
                    .AsNoTracking()
                    .Where(e => e.CodeId == codeId)
                    .OrderByDescending(e => e.EnrolledAt)
                    .ThenByDescending(e => e.Id)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(e => new PrepaidCodeUsageDTO
                    {
                        EnrollmentId = e.Id,
                        StudentId = e.StudentId,
                        StudentCode = e.Student.StudentCode,
                        FullName = e.Student.Person.FirstName + " " + e.Student.Person.LastName,
                        Email = e.Student.Person.Email,
                        CourseId = e.CourseId,
                        CourseName = e.Course.Name,
                        EnrolledAt = e.EnrolledAt,
                        ExpiresAt = e.ExpiresAt,
                        PaidAmount = e.PaidAmount,
                        PaymentMethodName = e.PaymentMethodNavigation.MethodName
                    })
                    .ToListAsync(cancellationToken);

                return ServiceResult<List<PrepaidCodeUsageDTO>>.Success(usages);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<List<PrepaidCodeUsageDTO>>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Applies a partial update to a code (staff only). Omitted/blank fields keep their current
        /// values; <c>CourseId = 0</c> clears the course bound (any course) and <c>Type = 0</c> clears
        /// the type. Making a code free (<c>GiveFree = true</c>) normalizes its discount to 100.
        /// </summary>
        /// <param name="codeId"><c>PrepaidCodes.id</c> (must be positive).</param>
        /// <param name="dto">Fields to change, validated against the <c>PrepaidCodes</c> columns.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The updated code; 400 unknown course/type, 403 non-staff, 404 unknown code, 409 duplicate code number, 500 on failure.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="codeId"/> is not positive.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="dto"/> is <c>null</c>.</exception>
        public async Task<ServiceResult<PrepaidCodeDTO>> UpdatePrepaidCodeAsync(
            int codeId, UpdatePrepaidCodeRequestDTO dto, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            if (codeId <= 0)
                throw new ArgumentOutOfRangeException(nameof(codeId), codeId, "Prepaid code id must be positive.");
            ArgumentNullException.ThrowIfNull(dto);
            const string operation = "UpdatePrepaidCode";

            if (requestingStaffId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not staff");
                return ServiceResult<PrepaidCodeDTO>.Failure(403, "Only staff members can update prepaid codes.");
            }

            try
            {
                var code = await _context.PrepaidCodes.FirstOrDefaultAsync(c => c.Id == codeId, cancellationToken);
                if (code is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "prepaid code not found");
                    return ServiceResult<PrepaidCodeDTO>.Failure(404, "Prepaid code not found.");
                }

                if (dto.CourseId is > 0
                    && !await _context.Courses.AsNoTracking().AnyAsync(c => c.Id == dto.CourseId.Value, cancellationToken))
                {
                    FailureLogger.ReportRejection(_logger, operation, "course does not exist");
                    return ServiceResult<PrepaidCodeDTO>.Failure(400, "Course does not exist.");
                }
                if (dto.Type is > 0
                    && !await _context.PrepaidCodesTypes.AsNoTracking().AnyAsync(t => t.Id == dto.Type.Value, cancellationToken))
                {
                    FailureLogger.ReportRejection(_logger, operation, "prepaid code type does not exist");
                    return ServiceResult<PrepaidCodeDTO>.Failure(400, "Prepaid code type does not exist.");
                }

                var newCodeNumber = string.IsNullOrWhiteSpace(dto.CodeNumber) ? null : dto.CodeNumber.Trim();
                if (newCodeNumber is not null)
                {
                    var duplicate = await _context.PrepaidCodes
                        .AsNoTracking()
                        .AnyAsync(c => c.Id != codeId && c.CodeNumber == newCodeNumber, cancellationToken);
                    if (duplicate)
                    {
                        FailureLogger.ReportRejection(_logger, operation, "duplicate prepaid code number");
                        return ServiceResult<PrepaidCodeDTO>.Failure(409, "A prepaid code with this number already exists.");
                    }
                }

                // Snapshot for the audit trail (changed field names only — never the code number).
                var before = (code.CodeName, code.CodeNumber, code.CourseId, code.Type, code.PercentegeDiscount, code.GiveFree, code.IsActive);

                if (!string.IsNullOrWhiteSpace(dto.CodeName))
                    code.CodeName = dto.CodeName.Trim();
                if (newCodeNumber is not null)
                    code.CodeNumber = newCodeNumber;
                if (dto.CourseId.HasValue)
                    code.CourseId = dto.CourseId.Value == 0 ? null : dto.CourseId.Value;
                if (dto.Type.HasValue)
                    code.Type = dto.Type.Value == 0 ? null : dto.Type.Value;
                if (dto.PercentegeDiscount.HasValue)
                    code.PercentegeDiscount = dto.GiveFree == true ? 100 : Math.Clamp(dto.PercentegeDiscount.Value, 0, 100);
                if (dto.GiveFree.HasValue)
                {
                    code.GiveFree = dto.GiveFree.Value;
                    if (dto.GiveFree.Value)
                        code.PercentegeDiscount = 100;
                }
                if (dto.IsActive.HasValue)
                    code.IsActive = dto.IsActive.Value;

                try
                {
                    await _context.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException ex)
                {
                    return DbErrorHelper.Translate<PrepaidCodeDTO>(ex, _logger, operation);
                }

                var changedFields = new List<string>();
                if (code.CodeName != before.CodeName) changedFields.Add("CodeName");
                if (code.CodeNumber != before.CodeNumber) changedFields.Add("CodeNumber");
                if (code.CourseId != before.CourseId) changedFields.Add("CourseId");
                if (code.Type != before.Type) changedFields.Add("Type");
                if (code.PercentegeDiscount != before.PercentegeDiscount) changedFields.Add("PercentegeDiscount");
                if (code.GiveFree != before.GiveFree) changedFields.Add("GiveFree");
                if (code.IsActive != before.IsActive) changedFields.Add("IsActive");

                await _auditService.LogAsync(new AuditEventDTO
                {
                    EventType = AuditEventTypes.PrepaidCodeUpdated,
                    Outcome = AuditOutcomes.Success,
                    StatusCode = 200,
                    TargetType = "PrepaidCode",
                    TargetId = codeId,
                    HttpMethod = "PATCH",
                    RequestPath = $"/api/PrepaidCodes/{codeId}",
                    Details = $"StaffId={requestingStaffId};ChangedFields={string.Join(",", changedFields)}"
                }, cancellationToken);

                return ServiceResult<PrepaidCodeDTO>.Success((await GetCodeSummaryAsync(codeId, cancellationToken))!);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                FailureLogger.ReportFailure(_logger, operation, ex);
                return ServiceResult<PrepaidCodeDTO>.Failure(500, "Internal server error");
            }
        }

        /// <summary>
        /// Removes a prepaid code (staff only): a code that was never redeemed is deleted outright;
        /// a code with redemptions is deactivated instead so enrollment history stays intact.
        /// Idempotent for already-inactive codes.
        /// </summary>
        /// <param name="codeId"><c>PrepaidCodes.id</c> (must be positive).</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>Success; 403 non-staff, 404 unknown code, 500 on failure.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="codeId"/> is not positive.</exception>
        public async Task<ServiceResult> DeletePrepaidCodeAsync(
            int codeId, int? requestingStaffId, CancellationToken cancellationToken = default)
        {
            if (codeId <= 0)
                throw new ArgumentOutOfRangeException(nameof(codeId), codeId, "Prepaid code id must be positive.");
            const string operation = "DeletePrepaidCode";

            if (requestingStaffId is not > 0)
            {
                FailureLogger.ReportRejection(_logger, operation, "caller is not staff");
                return ServiceResult.Failure(403, "Only staff members can remove prepaid codes.");
            }

            try
            {
                var code = await _context.PrepaidCodes.FirstOrDefaultAsync(c => c.Id == codeId, cancellationToken);
                if (code is null)
                {
                    FailureLogger.ReportRejection(_logger, operation, "prepaid code not found");
                    return ServiceResult.Failure(404, "Prepaid code not found.");
                }

                var hasRedemptions = await _context.Enrollments
                    .AsNoTracking()
                    .AnyAsync(e => e.CodeId == codeId, cancellationToken);

                string eventType;
                if (!hasRedemptions)
                {
                    _context.PrepaidCodes.Remove(code);
                    eventType = AuditEventTypes.PrepaidCodeDeleted;
                }
                else if (code.IsActive)
                {
                    code.IsActive = false;
                    eventType = AuditEventTypes.PrepaidCodeDeactivated;
                }
                else
                {
                    // Already inactive with redemptions: idempotent no-op, nothing to audit.
                    return ServiceResult.Success();
                }

                try
                {
                    await _context.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException ex)
                {
                    return DbErrorHelper.Translate(ex, _logger, operation);
                }

                await _auditService.LogAsync(new AuditEventDTO
                {
                    EventType = eventType,
                    Outcome = AuditOutcomes.Success,
                    StatusCode = 200,
                    TargetType = "PrepaidCode",
                    TargetId = codeId,
                    HttpMethod = "DELETE",
                    RequestPath = $"/api/PrepaidCodes/{codeId}",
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

        // Audits an invalid prepaid-code check (possible code guessing). The code number itself is
        // never logged — only the outcome reason and the intended course.
        private async Task LogCheckFailedAsync(int studentId, string reason, int? courseId, CancellationToken cancellationToken)
        {
            await _auditService.LogAsync(new AuditEventDTO
            {
                EventType = AuditEventTypes.PrepaidCodeCheckFailed,
                Outcome = AuditOutcomes.Failure,
                StatusCode = 200,
                Reason = reason,
                TargetType = "PrepaidCode",
                HttpMethod = "POST",
                RequestPath = "/api/PrepaidCodes/check",
                Details = $"StudentId={studentId};CourseId={courseId}"
            }, cancellationToken);
        }

        // Staff summary projection: the code plus its redemption count (enrollment rows carrying its id).
        private IQueryable<PrepaidCodeDTO> ProjectCodeSummaries() =>
            _context.PrepaidCodes
                .AsNoTracking()
                .Select(c => new PrepaidCodeDTO
                {
                    PrepaidCodeId = c.Id,
                    CodeName = c.CodeName,
                    CodeNumber = c.CodeNumber,
                    CourseId = c.CourseId,
                    CourseName = c.Course != null ? c.Course.Name : null,
                    TypeId = c.Type,
                    TypeName = c.TypeNavigation != null ? c.TypeNavigation.TypeName : null,
                    PercentegeDiscount = c.PercentegeDiscount,
                    GiveFree = c.GiveFree,
                    IsFree = c.GiveFree || c.PercentegeDiscount >= 100,
                    IsActive = c.IsActive,
                    TimesUsed = c.Enrollments.Count
                });

        // One code summary by id, or null when the row no longer exists.
        private Task<PrepaidCodeDTO?> GetCodeSummaryAsync(int codeId, CancellationToken cancellationToken) =>
            ProjectCodeSummaries()
                .Where(c => c.PrepaidCodeId == codeId)
                .FirstOrDefaultAsync(cancellationToken);
    }
}
