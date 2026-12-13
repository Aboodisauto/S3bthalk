using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using S3bthalkServiceLayer.Services;

namespace S3bthalk.Policies
{
    /// <summary>
    /// Authorizes an authenticated user for student-owned resources: staff always pass,
    /// students pass only when the route <c>studentId</c> equals their own <c>StudentId</c> claim.
    /// Fails closed: anonymous users, missing/invalid claims and missing route values are denied.
    /// </summary>
    public sealed class OwnerShipHandler : AuthorizationHandler<OwnerShipRequirement>
    {
        /// <summary>
        /// Grants the requirement when the user is staff, or when the student's own id matches the route value.
        /// </summary>
        /// <param name="context">The authorization context carrying the user and the HTTP request.</param>
        /// <param name="requirement">The <see cref="OwnerShipRequirement"/> being evaluated.</param>
        /// <returns>A completed task; authorization state is recorded on <paramref name="context"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="context"/> or <paramref name="requirement"/> is <c>null</c>.</exception>
        protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, OwnerShipRequirement requirement)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(requirement);

            var user = context.User;
            if (user?.Identity?.IsAuthenticated != true)
                return Task.CompletedTask;

            // Staff may access any student's resources.
            if (HasPositiveClaim(user, TokenService.StaffIdClaim))
            {
                context.Succeed(requirement);
                return Task.CompletedTask;
            }

            if (context.Resource is HttpContext httpContext
                && httpContext.Request.RouteValues.TryGetValue("studentId", out var routeValue)
                && int.TryParse(routeValue?.ToString(), out var routeStudentId)
                && HasPositiveClaim(user, TokenService.StudentIdClaim, routeStudentId))
            {
                context.Succeed(requirement);
            }

            return Task.CompletedTask;
        }

        // True when the claim exists, parses to a positive id, and (when expectedId is given) equals it.
        private static bool HasPositiveClaim(ClaimsPrincipal user, string claimType, int? expectedId = null) =>
            int.TryParse(user.FindFirst(claimType)?.Value, out var id)
            && id > 0
            && (expectedId is null || id == expectedId.Value);
    }
}
