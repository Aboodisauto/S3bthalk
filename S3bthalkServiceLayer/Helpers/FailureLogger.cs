using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace S3bthalkServiceLayer.Helpers
{
    // Central logging for failed operations. Infrastructure-level failures (database server down,
    // connection lost, timeout, deadlock, full log, severe SQL class) are escalated to LogCritical;
    // ordinary write failures stay at Error and rejected requests are recorded at Information.
    public static class FailureLogger
    {
        // SQL Server numbers that indicate an outage or a server-wide problem rather than bad input.
        private static readonly HashSet<int> CriticalSqlNumbers = new()
        {
            -2,   // timeout
            -1,   // connection / network failure
            53,   // server not found or not accessible
            1205, // deadlock victim
            4060, // cannot open the requested database
            9002  // transaction log full
        };

        // Records a business-rule rejection (validation, duplicate value, missing reference).
        public static void ReportRejection(ILogger logger, string operation, string reason) =>
            logger.LogInformation("Operation {Operation} rejected: {Reason}", operation, reason);

        // Records an exception at the right severity so critical database failures stand out.
        public static void ReportFailure(ILogger logger, string operation, Exception ex)
        {
            if (ex is OutOfMemoryException || IsCriticalDatabaseFailure(ex))
            {
                logger.LogCritical(ex, "Critical failure during {Operation}: the database server or infrastructure is unavailable or unstable", operation);
            }
            else
            {
                logger.LogError(ex, "Operation {Operation} failed", operation);
            }
        }

        // Recognizes a SQL exception wrapped by EF Core or thrown directly.
        private static bool IsCriticalDatabaseFailure(Exception ex)
        {
            SqlException? sql = ex switch
            {
                SqlException direct => direct,
                DbUpdateException update => update.InnerException as SqlException,
                _ => null
            };

            return sql is not null && (sql.Class >= 20 || CriticalSqlNumbers.Contains(sql.Number));
        }
    }
}
