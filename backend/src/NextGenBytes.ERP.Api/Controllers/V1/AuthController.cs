using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using NextGenBytes.ERP.Application.Authentication.DTOs;
using NextGenBytes.ERP.Application.Authentication.Interfaces;
using NextGenBytes.ERP.Infrastructure.Common;

namespace NextGenBytes.ERP.Api.Controllers.V1;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IWebHostEnvironment _env;
    private readonly JwtSettings _jwtSettings;

    public AuthController(
        IAuthService authService,
        IWebHostEnvironment env,
        IOptions<JwtSettings> jwtOptions)
    {
        _authService = authService;
        _env = env;
        _jwtSettings = jwtOptions.Value;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [EndpointSummary("Authenticate user and return JWT access token + refresh token cookie")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var userAgent = Request.Headers.UserAgent.ToString();
        var result = await _authService.LoginAsync(request, ipAddress, userAgent);

        SetRefreshTokenCookie(result.RefreshToken);

        return Ok(new
        {
            success = true,
            data = new
            {
                accessToken = result.AccessToken,
                expiresAt = result.ExpiresAt
            },
            message = (string?)null,
            traceId = HttpContext.TraceIdentifier
        });
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [EndpointSummary("Refresh JWT access token using httpOnly refresh token cookie")]
    [ProducesResponseType(typeof(RefreshResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Refresh()
    {
        var refreshToken = Request.Cookies["refreshToken"];
        if (string.IsNullOrEmpty(refreshToken))
        {
            return Unauthorized(new
            {
                success = false,
                errors = new[] { new { field = "refreshToken", message = "Refresh token cookie is missing." } },
                message = "Authentication required.",
                traceId = HttpContext.TraceIdentifier
            });
        }

        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var userAgent = Request.Headers.UserAgent.ToString();
        var result = await _authService.RefreshAsync(refreshToken, ipAddress, userAgent);

        SetRefreshTokenCookie(result.RefreshToken);

        return Ok(new
        {
            success = true,
            data = new
            {
                accessToken = result.AccessToken,
                expiresAt = result.ExpiresAt
            },
            message = (string?)null,
            traceId = HttpContext.TraceIdentifier
        });
    }

    [HttpPost("logout")]
    [Authorize]
    [EndpointSummary("Revoke current refresh token")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout()
    {
        var userId = GetUserId();
        var refreshToken = Request.Cookies["refreshToken"];

        if (!string.IsNullOrEmpty(refreshToken))
        {
            await _authService.LogoutAsync(userId, refreshToken);
        }

        Response.Cookies.Delete("refreshToken", BuildRefreshCookieOptions(expires: null));

        return NoContent();
    }

    [HttpPost("logout-all")]
    [Authorize]
    [EndpointSummary("Revoke all refresh tokens for the current user")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> LogoutAll()
    {
        var userId = GetUserId();

        await _authService.LogoutAllAsync(userId);

        Response.Cookies.Delete("refreshToken", BuildRefreshCookieOptions(expires: null));

        return NoContent();
    }

    private Guid GetUserId()
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? User.FindFirstValue("sub");
        return Guid.Parse(sub!);
    }

    private void SetRefreshTokenCookie(string refreshToken)
    {
        var days = _jwtSettings.RefreshTokenExpirationDays > 0 ? _jwtSettings.RefreshTokenExpirationDays : 7;
        Response.Cookies.Append("refreshToken", refreshToken, BuildRefreshCookieOptions(DateTime.UtcNow.AddDays(days)));
    }

    private CookieOptions BuildRefreshCookieOptions(DateTime? expires)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = !_env.IsDevelopment() && !_env.IsEnvironment("Testing") || Request.IsHttps,
            SameSite = _env.IsProduction() ? SameSiteMode.Strict : SameSiteMode.Lax,
            Path = "/api/v1/auth",
            Expires = expires
        };
    }
}
