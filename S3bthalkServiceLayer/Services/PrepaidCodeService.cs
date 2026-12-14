using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using S3bthalkDataAccess.Models;
using S3bthalkServiceLayer.Common;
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
    public class PrepaidCodeService(S3bthalkDbContext context, ILogger<PrepaidCodeService> logger) : IPrepaidCodeService
    {
        private readonly S3bthalkDbContext _context = context ?? throw new ArgumentNullException(nameof(context));
        private readonly ILogger<PrepaidCodeService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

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
                    result.Reason = "Inactive";
                    result.Message = "This prepaid code is not active.";
                    return ServiceResult<PrepaidCodeCheckResultDTO>.Success(result);
                }

                if (dto.CourseId.HasValue && code.CourseId.HasValue && code.CourseId.Value != dto.CourseId.Value)
                {
                    result.Reason = "WrongCourse";
                    result.Message = "This prepaid code is not valid for this course.";
                    return ServiceResult<PrepaidCodeCheckResultDTO>.Success(result);
                }

                var alreadyRedeemed = await _context.Enrollments
                    .AsNoTracking()
                    .AnyAsync(e => e.StudentId == requestingStudentId.Value && e.CodeId == code.Id, cancellationToken);
                if (alreadyRedeemed)
                {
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
    }
}
