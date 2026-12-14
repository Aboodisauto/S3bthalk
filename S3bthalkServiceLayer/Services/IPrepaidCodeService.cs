using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.PrepaidCodes;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Prepaid-code inspection. Checking is read-only — a code is redeemed (recorded on the enrollment)
    /// only when a purchase succeeds, and each student may redeem a given code at most once while
    /// different students may reuse the same active code.
    /// </summary>
    public interface IPrepaidCodeService
    {
        /// <summary>
        /// Checks whether a prepaid code exists and what it grants: completely free (100%) or a
        /// percentage discount, for which course, and whether the calling student can still redeem it.
        /// </summary>
        /// <param name="dto">Code number and optionally the course the caller intends to buy.</param>
        /// <param name="requestingStudentId">Student id from the caller's claims; required here (logged-in students only).</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>
        /// The check result (a missing code is a successful result with Exists=false), or 403 when the
        /// caller is not a logged-in student.
        /// </returns>
        Task<ServiceResult<PrepaidCodeCheckResultDTO>> CheckPrepaidCodeAsync(
            CheckPrepaidCodeRequestDTO dto, int? requestingStudentId, CancellationToken cancellationToken = default);
    }
}
