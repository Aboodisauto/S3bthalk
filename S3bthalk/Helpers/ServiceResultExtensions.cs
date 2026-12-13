using Microsoft.AspNetCore.Mvc;
using S3bthalkServiceLayer.Common;

namespace S3bthalk.Helpers
{
    // Converts ServiceResult codes into the matching HTTP responses for all controllers.
    public static class ServiceResultExtensions
    {
        // Maps a non-generic result to Ok, a problem response, or 500.
        public static IActionResult ToActionResult(this ServiceResult result) =>
            result.IsSuccess ? new OkResult() : Error(result.ErrorCode, result.ErrorMessage);

        // Maps a generic result to Ok(data) or the matching problem response.
        public static ActionResult<T> ToActionResult<T>(this ServiceResult<T> result) =>
            result.IsSuccess ? new OkObjectResult(result.Data!) : Error(result.ErrorCode, result.ErrorMessage);

        // Single source of truth for error status mapping across the API.
        private static ActionResult Error(int? code, string? message) => code switch
        {
            400 => new BadRequestObjectResult(message),
            401 => new UnauthorizedObjectResult(message),
            403 => new ObjectResult(message) { StatusCode = 403 },
            404 => new NotFoundObjectResult(message),
            409 => new ConflictObjectResult(message),
            _ => new ObjectResult(message ?? "Internal server error") { StatusCode = 500 }
        };
    }
}
