using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Application.RoleManagement.DTOs;
using NextGenBytes.ERP.Application.RoleManagement.Interfaces;
using NextGenBytes.ERP.Domain.Authentication;
using NextGenBytes.ERP.Infrastructure.Identity;
using NextGenBytes.ERP.Infrastructure.Persistence;
using NextGenBytes.ERP.Infrastructure.Persistence.Seed;

namespace NextGenBytes.ERP.Infrastructure.RoleManagement.Services;

public sealed class RoleManagementService : IRoleManagementService
{
    private readonly AppDbContext _context;
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public RoleManagementService(
        AppDbContext context,
        RoleManager<ApplicationRole> roleManager,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _roleManager = roleManager;
        _userManager = userManager;
    }

    public async Task<List<PermissionDto>> GetAllPermissionsAsync()
    {
        return await _context.Permissions
            .AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => new PermissionDto(p.Id, p.Name, p.Description))
            .ToListAsync();
    }

    public async Task<List<RoleDto>> GetAllRolesAsync()
    {
        var roles = await _context.Roles
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new { r.Id, r.Name, r.Description })
            .ToListAsync();

        var permsByRole = await _context.RolePermissions
            .AsNoTracking()
            .Select(rp => new { rp.RoleId, PermissionName = rp.Permission.Name })
            .ToListAsync();

        var permLookup = permsByRole
            .GroupBy(x => x.RoleId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.PermissionName).ToList());

        return roles
            .Select(r => new RoleDto(
                r.Id,
                r.Name!,
                r.Description,
                permLookup.GetValueOrDefault(r.Id, [])))
            .ToList();
    }

    public async Task<RoleDto> CreateRoleAsync(CreateRoleRequest request)
    {
        var roleExists = await _roleManager.RoleExistsAsync(request.Name);
        if (roleExists)
        {
            throw new InvalidOperationException($"Role '{request.Name}' already exists.");
        }

        var role = new ApplicationRole
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            NormalizedName = request.Name.Trim().ToUpperInvariant(),
            Description = request.Description
        };

        var result = await _roleManager.CreateAsync(role);
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to create role: {errors}");
        }

        return new RoleDto(role.Id, role.Name!, role.Description, []);
    }

    public async Task AssignPermissionsToRoleAsync(Guid roleId, AssignPermissionsRequest request)
    {
        var role = await _roleManager.FindByIdAsync(roleId.ToString());
        if (role is null)
        {
            throw new KeyNotFoundException($"Role with ID '{roleId}' not found.");
        }

        if (IsProtectedAdminRole(role))
        {
            throw new InvalidOperationException("Built-in Admin role permissions cannot be modified.");
        }

        var distinctPermissionIds = request.PermissionIds.Distinct().ToList();
        if (distinctPermissionIds.Count == 0)
            return;

        var validPermissionIds = await _context.Permissions
            .AsNoTracking()
            .Where(p => distinctPermissionIds.Contains(p.Id))
            .Select(p => p.Id)
            .ToListAsync();

        var missing = distinctPermissionIds.Except(validPermissionIds).ToList();
        if (missing.Count > 0)
        {
            throw new KeyNotFoundException($"One or more permission IDs do not exist: {string.Join(", ", missing)}");
        }

        var existingPermissions = await _context.RolePermissions
            .Where(rp => rp.RoleId == roleId)
            .Select(rp => rp.PermissionId)
            .ToListAsync();

        var newPermissions = distinctPermissionIds
            .Where(pid => !existingPermissions.Contains(pid))
            .Select(pid => new RolePermission(roleId, pid))
            .ToList();

        if (newPermissions.Count != 0)
        {
            _context.RolePermissions.AddRange(newPermissions);
            await _context.SaveChangesAsync();
            await RevokeTokensForRoleAsync(roleId, "Role permissions updated");
        }
    }

    public async Task RemovePermissionFromRoleAsync(Guid roleId, Guid permissionId)
    {
        var role = await _roleManager.FindByIdAsync(roleId.ToString());
        if (role is null)
        {
            throw new KeyNotFoundException($"Role with ID '{roleId}' not found.");
        }

        if (IsProtectedAdminRole(role))
        {
            throw new InvalidOperationException("Built-in Admin role permissions cannot be removed.");
        }

        var rolePermission = await _context.RolePermissions
            .FirstOrDefaultAsync(rp => rp.RoleId == roleId && rp.PermissionId == permissionId);

        if (rolePermission is null)
        {
            throw new KeyNotFoundException("Permission assignment not found.");
        }

        _context.RolePermissions.Remove(rolePermission);
        await _context.SaveChangesAsync();
        await RevokeTokensForRoleAsync(roleId, "Role permission removed");
    }

    public async Task AssignRolesToUserAsync(Guid userId, AssignRolesRequest request, Guid? actorUserId = null)
    {
        if (actorUserId.HasValue && actorUserId.Value == userId)
        {
            throw new InvalidOperationException("Users cannot modify their own role assignments.");
        }

        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            throw new KeyNotFoundException($"User with ID '{userId}' not found.");
        }

        var distinctRoleIds = request.RoleIds.Distinct().ToList();
        var roles = await _context.Roles
            .AsNoTracking()
            .Where(r => distinctRoleIds.Contains(r.Id))
            .ToListAsync();

        var foundIds = roles.Select(r => r.Id).ToHashSet();
        var missingRoleId = distinctRoleIds.FirstOrDefault(id => !foundIds.Contains(id));
        if (missingRoleId != Guid.Empty)
        {
            throw new KeyNotFoundException($"Role with ID '{missingRoleId}' not found.");
        }

        var currentRoles = await _userManager.GetRolesAsync(user);
        var rolesToAdd = roles
            .Where(r => r.Name != null && !currentRoles.Contains(r.Name))
            .Select(r => r.Name!)
            .ToList();

        if (rolesToAdd.Count != 0)
        {
            var result = await _userManager.AddToRolesAsync(user, rolesToAdd);
            if (!result.Succeeded)
            {
                var errors = string.Join("; ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to assign roles: {errors}");
            }

            await _userManager.UpdateSecurityStampAsync(user);
            await RevokeUserRefreshTokensAsync(user.Id, "User roles updated");
        }
    }

    public async Task RemoveRoleFromUserAsync(Guid userId, Guid roleId, Guid? actorUserId = null)
    {
        if (actorUserId.HasValue && actorUserId.Value == userId)
        {
            throw new InvalidOperationException("Users cannot remove their own role assignments.");
        }

        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            throw new KeyNotFoundException($"User with ID '{userId}' not found.");
        }

        var role = await _roleManager.FindByIdAsync(roleId.ToString());
        if (role is null)
        {
            throw new KeyNotFoundException($"Role with ID '{roleId}' not found.");
        }

        if (IsProtectedAdminRole(role))
        {
            var adminCount = await _context.UserRoles.CountAsync(ur => ur.RoleId == role.Id);
            if (adminCount <= 1)
            {
                throw new InvalidOperationException("Cannot remove the last Admin user.");
            }
        }

        var result = await _userManager.RemoveFromRoleAsync(user, role.Name!);
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to remove role: {errors}");
        }

        await _userManager.UpdateSecurityStampAsync(user);
        await RevokeUserRefreshTokensAsync(user.Id, "User role removed");
    }

    public async Task<List<UserDto>> GetAllUsersAsync()
    {
        var users = await _userManager.Users
            .AsNoTracking()
            .OrderBy(u => u.Email)
            .Select(u => new { u.Id, u.Email })
            .ToListAsync();

        var userRoleRows = await _context.UserRoles
            .AsNoTracking()
            .Join(
                _context.Roles.AsNoTracking(),
                ur => ur.RoleId,
                r => r.Id,
                (ur, r) => new { ur.UserId, RoleName = r.Name! })
            .ToListAsync();

        var rolesByUser = userRoleRows
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.RoleName).ToList());

        return users
            .Select(u => new UserDto(u.Id, u.Email!, rolesByUser.GetValueOrDefault(u.Id, [])))
            .ToList();
    }

    public async Task<List<RoleDto>> GetUserRolesAsync(Guid userId)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            throw new KeyNotFoundException($"User with ID '{userId}' not found.");
        }

        var roles = await _context.UserRoles
            .AsNoTracking()
            .Where(ur => ur.UserId == userId)
            .Join(
                _context.Roles.AsNoTracking(),
                ur => ur.RoleId,
                r => r.Id,
                (ur, r) => new { r.Id, r.Name, r.Description })
            .ToListAsync();

        var roleIds = roles.Select(r => r.Id).ToList();
        var permsByRole = await _context.RolePermissions
            .AsNoTracking()
            .Where(rp => roleIds.Contains(rp.RoleId))
            .Select(rp => new { rp.RoleId, PermissionName = rp.Permission.Name })
            .ToListAsync();

        var permLookup = permsByRole
            .GroupBy(x => x.RoleId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.PermissionName).ToList());

        return roles
            .Select(r => new RoleDto(
                r.Id,
                r.Name!,
                r.Description,
                permLookup.GetValueOrDefault(r.Id, [])))
            .ToList();
    }

    private static bool IsProtectedAdminRole(ApplicationRole role)
        => role.Id == AuthSeedData.AdminRoleId ||
           string.Equals(role.NormalizedName, "ADMIN", StringComparison.OrdinalIgnoreCase);

    private async Task RevokeUserRefreshTokensAsync(Guid userId, string reason)
    {
        var now = DateTime.UtcNow;
        if (_context.Database.IsRelational())
        {
            await _context.RefreshTokens
                .Where(rt => rt.UserId == userId && !rt.IsUsed && rt.RevokedAtUtc == null && rt.ExpiresAtUtc > now)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(rt => rt.RevokedAtUtc, now)
                    .SetProperty(rt => rt.ReasonRevoked, reason));
            return;
        }

        var tokens = await _context.RefreshTokens
            .Where(rt => rt.UserId == userId && !rt.IsUsed && rt.RevokedAtUtc == null)
            .ToListAsync();

        foreach (var t in tokens)
            t.Revoke(reason: reason);

        if (tokens.Count > 0)
            await _context.SaveChangesAsync();
    }

    private async Task RevokeTokensForRoleAsync(Guid roleId, string reason)
    {
        var userIds = await _context.UserRoles
            .AsNoTracking()
            .Where(ur => ur.RoleId == roleId)
            .Select(ur => ur.UserId)
            .Distinct()
            .ToListAsync();

        if (userIds.Count == 0)
            return;

        var now = DateTime.UtcNow;
        if (_context.Database.IsRelational())
        {
            await _context.RefreshTokens
                .Where(rt => userIds.Contains(rt.UserId) && !rt.IsUsed && rt.RevokedAtUtc == null && rt.ExpiresAtUtc > now)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(rt => rt.RevokedAtUtc, now)
                    .SetProperty(rt => rt.ReasonRevoked, reason));
            return;
        }

        var tokens = await _context.RefreshTokens
            .Where(rt => userIds.Contains(rt.UserId) && !rt.IsUsed && rt.RevokedAtUtc == null)
            .ToListAsync();

        foreach (var t in tokens)
            t.Revoke(reason: reason);

        if (tokens.Count > 0)
            await _context.SaveChangesAsync();
    }
}
