using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NextGenBytes.ERP.Application.Authentication.DTOs;
using NextGenBytes.ERP.Application.Authentication.Interfaces;
using NextGenBytes.ERP.Domain.Authentication;
using NextGenBytes.ERP.Infrastructure.Common;
using NextGenBytes.ERP.Infrastructure.Identity;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.Infrastructure.Authentication.Services;

public sealed class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _context;
    private readonly ITokenService _tokenService;
    private readonly IPermissionService _permissionService;
    private readonly JwtSettings _jwtSettings;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        AppDbContext context,
        ITokenService tokenService,
        IPermissionService permissionService,
        IOptions<JwtSettings> jwtSettings)
    {
        _userManager = userManager;
        _context = context;
        _tokenService = tokenService;
        _permissionService = permissionService;
        _jwtSettings = jwtSettings.Value;
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request, string? ipAddress, string? deviceInfo)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user is null)
        {
            throw new UnauthorizedAccessException("Invalid email or password.");
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            throw new UnauthorizedAccessException("Account is temporarily locked due to multiple failed login attempts. Please try again later.");
        }

        if (!await _userManager.CheckPasswordAsync(user, request.Password))
        {
            await _userManager.AccessFailedAsync(user);
            throw new UnauthorizedAccessException("Invalid email or password.");
        }

        await _userManager.ResetAccessFailedCountAsync(user);

        var roles = await _userManager.GetRolesAsync(user);
        var permissions = await _permissionService.GetUserPermissionsAsync(user.Id);

        var accessToken = _tokenService.GenerateAccessToken(
            user.Id, user.Email!, roles, permissions);

        var rawRefreshToken = _tokenService.GenerateRefreshToken();
        var tokenHash = _tokenService.HashRefreshToken(rawRefreshToken);

        var now = DateTime.UtcNow;
        var refreshToken = new RefreshToken(
            Guid.NewGuid(),
            user.Id,
            tokenHash,
            deviceInfo,
            now,
            now.AddDays(_jwtSettings.RefreshTokenExpirationDays));

        refreshToken.SetCreatedByIp(ipAddress);

        _context.RefreshTokens.Add(refreshToken);
        await _context.SaveChangesAsync();

        return new LoginResponse(
            accessToken,
            rawRefreshToken,
            now.AddMinutes(_jwtSettings.AccessTokenExpirationMinutes));
    }

    public async Task<LoginResponse> RefreshAsync(string refreshToken, string? ipAddress, string? deviceInfo)
    {
        var tokenHash = _tokenService.HashRefreshToken(refreshToken);

        var storedToken = await _context.RefreshTokens
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash);

        if (storedToken is null)
        {
            throw new UnauthorizedAccessException("Invalid refresh token.");
        }

        if (storedToken.IsUsed)
        {
            await _tokenService.RevokeTokenFamilyAsync(storedToken.Id);
            await _context.SaveChangesAsync();

            throw new UnauthorizedAccessException("Refresh token reuse detected. All tokens revoked. Please log in again.");
        }

        if (storedToken.RevokedAtUtc is not null || storedToken.IsExpired)
        {
            throw new UnauthorizedAccessException("Refresh token is expired or revoked.");
        }

        var user = await _userManager.FindByIdAsync(storedToken.UserId.ToString());
        if (user is null)
        {
            throw new UnauthorizedAccessException("User not found.");
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            throw new UnauthorizedAccessException("Account is locked.");
        }

        var roles = await _userManager.GetRolesAsync(user);
        var permissions = await _permissionService.GetUserPermissionsAsync(user.Id);

        var newAccessToken = _tokenService.GenerateAccessToken(
            user.Id, user.Email!, roles, permissions);

        var newRawRefreshToken = _tokenService.GenerateRefreshToken();
        var newTokenHash = _tokenService.HashRefreshToken(newRawRefreshToken);
        var newTokenId = Guid.NewGuid();

        await _tokenService.RotateRefreshTokenAsync(storedToken, newTokenHash, newTokenId, ipAddress);
        await _context.SaveChangesAsync();

        return new LoginResponse(
            newAccessToken,
            newRawRefreshToken,
            DateTime.UtcNow.AddMinutes(_jwtSettings.AccessTokenExpirationMinutes));
    }

    public async Task LogoutAsync(Guid userId, string refreshToken)
    {
        var tokenHash = _tokenService.HashRefreshToken(refreshToken);

        var storedToken = await _context.RefreshTokens
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash && rt.UserId == userId);

        if (storedToken is not null)
        {
            storedToken.Revoke();
            await _context.SaveChangesAsync();
        }
    }

    public async Task LogoutAllAsync(Guid userId)
    {
        if (_context.Database.IsRelational())
        {
            var now = DateTime.UtcNow;
            await _context.RefreshTokens
                .Where(rt => rt.UserId == userId && !rt.IsUsed && rt.RevokedAtUtc == null && rt.ExpiresAtUtc > now)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(rt => rt.RevokedAtUtc, now)
                    .SetProperty(rt => rt.ReasonRevoked, "User initiated logout-all"));
            return;
        }

        var activeTokens = await _context.RefreshTokens
            .Where(rt => rt.UserId == userId && !rt.IsUsed && rt.RevokedAtUtc == null)
            .ToListAsync();

        foreach (var token in activeTokens)
        {
            token.Revoke(reason: "User initiated logout-all");
        }

        await _context.SaveChangesAsync();
    }
}
