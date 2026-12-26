namespace S3bthalkServiceLayer.DTOs.Staff
{
    /// <summary>
    /// Receipt for a wallet top-up performed by staff.
    /// </summary>
    public class WalletCreditResultDTO
    {
        /// <summary>Student whose wallet was credited (<c>Students.id</c>).</summary>
        public int StudentId { get; set; }

        /// <summary>Amount that was added to the wallet.</summary>
        public decimal AmountCredited { get; set; }

        /// <summary>Wallet balance before the credit.</summary>
        public decimal BalanceBefore { get; set; }

        /// <summary>Wallet balance after the credit.</summary>
        public decimal BalanceAfter { get; set; }

        /// <summary>Staff member who performed the credit (<c>Staff.id</c>).</summary>
        public int CreditedByStaffId { get; set; }
    }
}
