using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using S3bthalk.Helpers;
using S3bthalkServiceLayer.DTOs.Auth;
using S3bthalkServiceLayer.DTOs.Students;
using S3bthalkServiceLayer.Services;

namespace S3bthalkDataAccess.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController(IAuthService authService) : ControllerBase
    {
        // Authenticates a person with email/password and returns a signed JWT with role claims.
        // Rate-limited per source IP (the "login" policy) and every attempt is audit-logged.
        [HttpPost("login")]
        [AllowAnonymous]
        [EnableRateLimiting("login")]
        [ProducesResponseType(200), ProducesResponseType(401), ProducesResponseType(429), ProducesResponseType(500)]
        public async Task<ActionResult<AuthResponseDTO>> Login([FromBody] LoginRequestDTO dto, CancellationToken cancellationToken = default) =>
            (await authService.LoginAsync(
                dto,
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                HttpContext.Request.Headers.UserAgent.ToString(),
                cancellationToken)).ToActionResult();

        // Registers a new student account (person + student profile) and returns the student's information.
        // Rate-limited per source IP; the new student starts as pending_otp and then logs in normally.
        [HttpPost("register")]
        [AllowAnonymous]
        [EnableRateLimiting("register")]
        [ProducesResponseType(200), ProducesResponseType(400), ProducesResponseType(409), ProducesResponseType(429), ProducesResponseType(500)]
        public async Task<ActionResult<StudentDataDTO>> RegisterStudent(
            [FromBody] RegisterStudentRequestDTO dto, CancellationToken cancellationToken = default) =>
            (await authService.RegisterStudentAsync(
                dto,
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                HttpContext.Request.Headers.UserAgent.ToString(),
                cancellationToken)).ToActionResult();

        
    }
}
