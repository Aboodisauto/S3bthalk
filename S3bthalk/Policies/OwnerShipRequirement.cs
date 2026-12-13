using Microsoft.AspNetCore.Authorization;

namespace S3bthalk.Policies
{
    /// <summary>
    /// Marker requirement for the <c>StudentOwnership</c> policy: the caller may only
    /// act on their own student profile (route value <c>studentId</c> must match the
    /// <c>StudentId</c> claim issued by <c>TokenService</c>), unless they are staff.
    /// Endpoints using this policy must name the route parameter exactly <c>studentId</c>.
    /// </summary>
    public sealed class OwnerShipRequirement : IAuthorizationRequirement
    {
    }
}
