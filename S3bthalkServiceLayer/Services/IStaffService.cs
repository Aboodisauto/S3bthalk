using S3bthalkServiceLayer.Common;
using S3bthalkServiceLayer.DTOs.Staff;

namespace S3bthalkServiceLayer.Services
{
    /// <summary>
    /// Staff-side system controls. Every operation requires a staff caller and is written to the
    /// audit log, because these actions move money or change accounts.
    /// </summary>
    public interface IStaffService
    {
        /// <summary>
        /// Adds money to a student's wallet balance (staff only) and audits the credit with the
        /// balances before and after.
        /// </summary>
        /// <param name="studentId"><c>Students.id</c> to credit (must be positive).</param>
        /// <param name="dto">Amount to add and an optional reason recorded in the audit log.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>
        /// The credit receipt; 400 for a non-positive amount, 403 for a non-staff caller,
        /// 404 for an unknown student, 409 when the credit would exceed the wallet column maximum.
        /// </returns>
        Task<ServiceResult<WalletCreditResultDTO>> AddWalletBalanceAsync(
            int studentId,
            AddWalletBalanceRequestDTO dto,
            int? requestingStaffId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Adds money to a student's wallet balance (staff only), locating the student by their
        /// unique student code instead of their id — same credit and audit behavior as
        /// <see cref="AddWalletBalanceAsync"/>.
        /// </summary>
        /// <param name="studentCode"><c>Students.StudentCode</c> (matched case-insensitively by the database collation).</param>
        /// <param name="dto">Amount to add and an optional reason recorded in the audit log.</param>
        /// <param name="requestingStaffId">Staff id from the caller's claims; required here.</param>
        /// <param name="cancellationToken">Token used to cancel the database round-trips.</param>
        /// <returns>
        /// The credit receipt; 400 for a non-positive amount, 403 for a non-staff caller,
        /// 404 for an unknown student code, 409 when the credit would exceed the wallet column maximum.
        /// </returns>
        /// <exception cref="ArgumentException"><paramref name="studentCode"/> is null or whitespace.</exception>
        Task<ServiceResult<WalletCreditResultDTO>> AddWalletBalanceByStudentCodeAsync(
            string studentCode,
            AddWalletBalanceRequestDTO dto,
            int? requestingStaffId,
            CancellationToken cancellationToken = default);
    }
}
