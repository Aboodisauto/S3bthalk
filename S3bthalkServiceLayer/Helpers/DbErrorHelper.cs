using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using S3bthalkServiceLayer.Common;

namespace S3bthalkServiceLayer.Helpers
{
    // Turns database constraint errors into stable API results while logging the full exception
    // (with its SQL details) for monitoring; clients never see raw SQL text.
    public static class DbErrorHelper
    {
        private const int UniqueIndexViolation = 2601;
        private const int UniqueConstraintViolation = 2627;
        private const int CheckOrForeignKeyViolation = 547;

        // Translates a failed write for a generic ServiceResult<T>.
        public static ServiceResult<T> Translate<T>(DbUpdateException ex, ILogger logger, string operation)
        {
            FailureLogger.ReportFailure(logger, operation, ex);

            if (ex.InnerException is SqlException sql)
            {
                return sql.Number switch
                {
                    UniqueIndexViolation or UniqueConstraintViolation =>
                        ServiceResult<T>.Failure(409, "A record with the same unique value already exists"),
                    CheckOrForeignKeyViolation =>
                        ServiceResult<T>.Failure(400, "The operation violates a database rule (invalid reference or value)"),
                    _ => ServiceResult<T>.Failure(500, "Internal server error")
                };
            }

            return ServiceResult<T>.Failure(500, "Internal server error");
        }

        // Translates a failed write for a non-generic ServiceResult.
        public static ServiceResult Translate(DbUpdateException ex, ILogger logger, string operation)
        {
            FailureLogger.ReportFailure(logger, operation, ex);

            if (ex.InnerException is SqlException sql)
            {
                return sql.Number switch
                {
                    UniqueIndexViolation or UniqueConstraintViolation =>
                        ServiceResult.Failure(409, "A record with the same unique value already exists"),
                    CheckOrForeignKeyViolation =>
                        ServiceResult.Failure(400, "The operation violates a database rule (invalid reference or value)"),
                    _ => ServiceResult.Failure(500, "Internal server error")
                };
            }

            return ServiceResult.Failure(500, "Internal server error");
        }
    }
}
