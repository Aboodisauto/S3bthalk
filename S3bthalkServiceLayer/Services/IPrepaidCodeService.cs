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

        /// <summary>
        /// Creates a prepaid code (staff only). The id is assigned server-side as max(id)+1 because
        /// the column has no identity; the code number must be unique (enforced here — the database
        /// has no unique constraint on it, and lookups redeem by number).
        /// </summary>
        /// <param name="dto">Code fields; a free code's discount is normalized to 100.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The created code; 400 unknown course/type, 403 non-staff, 409 duplicate code number.</returns>
        Task<ServiceResult<PrepaidCodeDTO>> CreatePrepaidCodeAsync(
            CreatePrepaidCodeRequestDTO dto, int? requestingStaffId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Lists all prepaid codes with redemption counts (staff only), ordered by name.
        /// </summary>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="page">1-based page number (must be at least 1).</param>
        /// <param name="pageSize">Page size (1–200; larger values are clamped to 200).</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trip.</param>
        /// <returns>One page of codes; 400 invalid paging, 403 for a non-staff caller.</returns>
        Task<ServiceResult<List<PrepaidCodeDTO>>> GetPrepaidCodesAsync(
            int? requestingStaffId, int page = 1, int pageSize = 50, CancellationToken cancellationToken = default);

        /// <summary>
        /// Lists the students who redeemed a given code (staff only), newest redemption first.
        /// </summary>
        /// <param name="codeId"><c>PrepaidCodes.id</c> (must be positive).</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="page">1-based page number (must be at least 1).</param>
        /// <param name="pageSize">Page size (1–200; larger values are clamped to 200).</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The redemptions; 400 invalid paging, 403 non-staff, 404 unknown code.</returns>
        Task<ServiceResult<List<PrepaidCodeUsageDTO>>> GetPrepaidCodeStudentsAsync(
            int codeId, int? requestingStaffId, int page = 1, int pageSize = 50, CancellationToken cancellationToken = default);

        /// <summary>
        /// Applies a partial update to a code (staff only). Omitted/blank fields keep their current
        /// values; <c>CourseId = 0</c> clears the course bound (any course) and <c>Type = 0</c> clears
        /// the type. Making a code free (<c>GiveFree = true</c>) normalizes its discount to 100.
        /// </summary>
        /// <param name="codeId"><c>PrepaidCodes.id</c> (must be positive).</param>
        /// <param name="dto">Fields to change, validated against the <c>PrepaidCodes</c> columns.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>The updated code; 400 unknown course/type, 403 non-staff, 404 unknown code, 409 duplicate code number.</returns>
        Task<ServiceResult<PrepaidCodeDTO>> UpdatePrepaidCodeAsync(
            int codeId, UpdatePrepaidCodeRequestDTO dto, int? requestingStaffId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Removes a prepaid code (staff only): a code that was never redeemed is deleted outright;
        /// a code with redemptions is deactivated instead so enrollment history stays intact.
        /// Idempotent for already-inactive codes.
        /// </summary>
        /// <param name="codeId"><c>PrepaidCodes.id</c> (must be positive).</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>Success; 403 non-staff, 404 unknown code.</returns>
        Task<ServiceResult> DeletePrepaidCodeAsync(
            int codeId, int? requestingStaffId, CancellationToken cancellationToken = default);
    }
}
