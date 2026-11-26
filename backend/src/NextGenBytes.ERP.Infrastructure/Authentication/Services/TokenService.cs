using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NextGenBytes.ERP.Application.Authentication.Interfaces;
using NextGenBytes.ERP.Domain.Authentication;
using NextGenBytes.ERP.Infrastructure.Common;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.Infrastructure.Authentication.Services;

public sealed class TokenService : ITokenService
{
    private readonly AppDbContext _context;
    private readonly JwtSettings _jwtSettings;

    public TokenService(AppDbContext context, IOptions<JwtSettings> jwtSettings)
    {
        _context = context;
        _jwtSettings = jwtSettings.Value;
    }

    public string GenerateAccessToken(Guid userId, string email, IList<string> roles, IList<string> permissions)
    {
        var secretBytes = Encoding.UTF8.GetBytes(_jwtSettings.Secret);
        if (secretBytes.Length < 32)
            throw new InvalidOperationException("JWT Secret must be at least 32 bytes for HS256.");

        var key = new SymmetricSecurityKey(secretBytes);
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(JwtRegisteredClaimNames.Email, email),
            new(ClaimTypes.Name, email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        foreach (var permission in permissions)
        {
            claims.Add(new Claim("permission", permission));
        }

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwtSettings.AccessTokenExpirationMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateRefreshToken()
    {
        var randomBytes = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomBytes);
        return Convert.ToBase64String(randomBytes);
    }

    public string HashRefreshToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }

    public async Task<RefreshToken?> ValidateRefreshTokenAsync(string tokenHash, Guid userId)
    {
        return await _context.RefreshTokens
            .Where(rt => rt.TokenHash == tokenHash && rt.UserId == userId)
            .FirstOrDefaultAsync();
    }

    public async Task RotateRefreshTokenAsync(RefreshToken oldToken, string newTokenHash, Guid newTokenId, string? ipAddress = null)
    {
        if (_context.Database.IsRelational())
        {
            var affected = await _context.RefreshTokens
                .Where(rt => rt.Id == oldToken.Id && !rt.IsUsed && rt.RevokedAtUtc == null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(rt => rt.IsUsed, true)
                    .SetProperty(rt => rt.ReplacedByTokenId, newTokenId));

            if (affected != 1)
            {
                await RevokeTokenFamilyAsync(oldToken.Id);
                await _context.SaveChangesAsync();
                throw new UnauthorizedAccessException("Refresh token reuse detected. All tokens revoked. Please log in again.");
            }
        }
        else
        {
            oldToken.MarkAsUsed(newTokenId);
        }

        var newToken = new RefreshToken(
            newTokenId,
            oldToken.UserId,
            newTokenHash,
            oldToken.DeviceInfo,
            DateTime.UtcNow,
            DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpirationDays),
            oldToken.TokenFamilyId);

        newToken.SetCreatedByIp(ipAddress);

        await _context.RefreshTokens.AddAsync(newToken);
    }

    public async Task RevokeTokenFamilyAsync(Guid tokenId)
    {
        var token = await _context.RefreshTokens.FindAsync(tokenId);
        if (token is null) return;

        const string reason = "Theft detected — token family revoked";
        var familyTokens = await _context.RefreshTokens
            .Where(rt => rt.TokenFamilyId == token.TokenFamilyId && rt.RevokedAtUtc == null)
            .ToListAsync();

        var seenIds = new HashSet<Guid>(familyTokens.Select(t => t.Id));
        var tokensToRevoke = new List<RefreshToken>(familyTokens);

        // Also walk ReplacedByTokenId forward/backward for any legacy chains without shared TokenFamilyId
        var current = token;
        while (current.ReplacedByTokenId.HasValue)
        {
            var next = await _context.RefreshTokens.FindAsync(current.ReplacedByTokenId.Value);
            if (next is null) break;
            if (seenIds.Add(next.Id))
                tokensToRevoke.Add(next);
            current = next;
        }

        var backCurrentId = token.Id;
        while (true)
        {
            var prev = await _context.RefreshTokens
                .FirstOrDefaultAsync(rt => rt.ReplacedByTokenId == backCurrentId);
            if (prev is null || !seenIds.Add(prev.Id))
                break;
            tokensToRevoke.Add(prev);
            backCurrentId = prev.Id;
        }

        foreach (var t in tokensToRevoke)
        {
            if (t.RevokedAtUtc is null)
                t.Revoke(reason: reason);
        }
    }
}
