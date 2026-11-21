using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services;

public sealed class OvertimePolicyService : IOvertimePolicyService
{
    private readonly AppDbContext _context;

    public OvertimePolicyService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<List<OvertimePolicyResponse>>> GetAllPoliciesAsync(CancellationToken ct = default)
    {
        var policies = await _context.OvertimePolicies
            .AsNoTracking()
            .OrderByDescending(p => p.IsCompanyDefault)
            .ThenBy(p => p.Name)
            .Select(p => ToResponse(p))
            .ToListAsync(ct);

        return ApiResponse<List<OvertimePolicyResponse>>.Ok(policies);
    }

    public async Task<ApiResponse<OvertimePolicyResponse>> GetPolicyByIdAsync(Guid id, CancellationToken ct = default)
    {
        var policy = await _context.OvertimePolicies
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        if (policy is null)
            return ApiResponse<OvertimePolicyResponse>.Fail($"Overtime policy with ID '{id}' was not found.");

        return ApiResponse<OvertimePolicyResponse>.Ok(ToResponse(policy));
    }

    public async Task<ApiResponse<OvertimePolicyResponse>> CreatePolicyAsync(CreateOvertimePolicyRequest request, string userId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return ApiResponse<OvertimePolicyResponse>.Fail("Policy name is required.");

        var nameExists = await _context.OvertimePolicies.AnyAsync(p => p.Name.ToLower() == request.Name.Trim().ToLower(), ct);
        if (nameExists)
            return ApiResponse<OvertimePolicyResponse>.Fail($"An overtime policy named '{request.Name}' already exists.");

        if (!string.IsNullOrWhiteSpace(request.TargetCategory))
        {
            var categoryTrimmed = request.TargetCategory.Trim();
            var existingCategoryPolicy = await _context.OvertimePolicies
                .FirstOrDefaultAsync(p => p.IsActive && p.TargetCategory != null && p.TargetCategory.ToLower() == categoryTrimmed.ToLower(), ct);

            if (existingCategoryPolicy != null)
            {
                return ApiResponse<OvertimePolicyResponse>.Fail(
                    $"A policy named '{existingCategoryPolicy.Name}' is already the default for {categoryTrimmed}. To change the rules for {categoryTrimmed}, please edit that existing policy, or choose a different category.");
            }
        }

        if (request.IsCompanyDefault)
        {
            var otherDefaults = await _context.OvertimePolicies.Where(p => p.IsCompanyDefault).ToListAsync(ct);
            foreach (var d in otherDefaults)
            {
                d.IsCompanyDefault = false;
                d.UpdatedAt = DateTime.UtcNow;
                d.UpdatedBy = userId;
            }
        }

        var policy = new OvertimePolicy
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            IsOvertimeEligible = request.IsOvertimeEligible,
            OvertimeMode = request.OvertimeMode,
            NormalMultiplier = request.NormalMultiplier,
            WeekendMultiplier = request.WeekendMultiplier,
            HolidayMultiplier = request.HolidayMultiplier,
            SpecialMultiplier = request.SpecialMultiplier,
            DailyOvertimeThresholdMinutes = request.DailyOvertimeThresholdMinutes,
            MinimumOvertimeMinutes = request.MinimumOvertimeMinutes,
            DailyOvertimeCapMinutes = request.DailyOvertimeCapMinutes,
            MonthlyOvertimeCapMinutes = request.MonthlyOvertimeCapMinutes,
            RoundingMethod = request.RoundingMethod,
            RoundingIntervalMinutes = request.RoundingIntervalMinutes > 0 ? request.RoundingIntervalMinutes : 15,
            CalculationBase = request.CalculationBase,
            DefaultCompensationType = request.DefaultCompensationType,
            RequireSupervisorApproval = request.RequireSupervisorApproval,
            CountRosterShiftAsPreAuthorized = request.CountRosterShiftAsPreAuthorized,
            IsCompanyDefault = request.IsCompanyDefault,
            TargetCategory = request.TargetCategory?.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = userId
        };

        _context.OvertimePolicies.Add(policy);
        await _context.SaveChangesAsync(ct);

        return ApiResponse<OvertimePolicyResponse>.Ok(ToResponse(policy), "Overtime policy created successfully.");
    }

    public async Task<ApiResponse<OvertimePolicyResponse>> UpdatePolicyAsync(Guid id, UpdateOvertimePolicyRequest request, string userId, CancellationToken ct = default)
    {
        var policy = await _context.OvertimePolicies.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (policy is null)
            return ApiResponse<OvertimePolicyResponse>.Fail($"Overtime policy with ID '{id}' was not found.");

        if (string.IsNullOrWhiteSpace(request.Name))
            return ApiResponse<OvertimePolicyResponse>.Fail("Policy name is required.");

        var nameExists = await _context.OvertimePolicies.AnyAsync(p => p.Id != id && p.Name.ToLower() == request.Name.Trim().ToLower(), ct);
        if (nameExists)
            return ApiResponse<OvertimePolicyResponse>.Fail($"Another overtime policy named '{request.Name}' already exists.");

        if (!string.IsNullOrWhiteSpace(request.TargetCategory))
        {
            var categoryTrimmed = request.TargetCategory.Trim();
            var existingCategoryPolicy = await _context.OvertimePolicies
                .FirstOrDefaultAsync(p => p.Id != id && p.IsActive && p.TargetCategory != null && p.TargetCategory.ToLower() == categoryTrimmed.ToLower(), ct);

            if (existingCategoryPolicy != null)
            {
                return ApiResponse<OvertimePolicyResponse>.Fail(
                    $"A policy named '{existingCategoryPolicy.Name}' is already the default for {categoryTrimmed}. To change the rules for {categoryTrimmed}, please edit that existing policy, or choose a different category.");
            }
        }

        if (request.IsCompanyDefault && !policy.IsCompanyDefault)
        {
            var otherDefaults = await _context.OvertimePolicies.Where(p => p.Id != id && p.IsCompanyDefault).ToListAsync(ct);
            foreach (var d in otherDefaults)
            {
                d.IsCompanyDefault = false;
                d.UpdatedAt = DateTime.UtcNow;
                d.UpdatedBy = userId;
            }
        }

        policy.Name = request.Name.Trim();
        policy.Description = request.Description?.Trim();
        policy.IsOvertimeEligible = request.IsOvertimeEligible;
        policy.OvertimeMode = request.OvertimeMode;
        policy.NormalMultiplier = request.NormalMultiplier;
        policy.WeekendMultiplier = request.WeekendMultiplier;
        policy.HolidayMultiplier = request.HolidayMultiplier;
        policy.SpecialMultiplier = request.SpecialMultiplier;
        policy.DailyOvertimeThresholdMinutes = request.DailyOvertimeThresholdMinutes;
        policy.MinimumOvertimeMinutes = request.MinimumOvertimeMinutes;
        policy.DailyOvertimeCapMinutes = request.DailyOvertimeCapMinutes;
        policy.MonthlyOvertimeCapMinutes = request.MonthlyOvertimeCapMinutes;
        policy.RoundingMethod = request.RoundingMethod;
        policy.RoundingIntervalMinutes = request.RoundingIntervalMinutes > 0 ? request.RoundingIntervalMinutes : 15;
        policy.CalculationBase = request.CalculationBase;
        policy.DefaultCompensationType = request.DefaultCompensationType;
        policy.RequireSupervisorApproval = request.RequireSupervisorApproval;
        policy.CountRosterShiftAsPreAuthorized = request.CountRosterShiftAsPreAuthorized;
        policy.IsActive = request.IsActive;
        policy.IsCompanyDefault = request.IsCompanyDefault;
        policy.TargetCategory = request.TargetCategory?.Trim();
        policy.UpdatedAt = DateTime.UtcNow;
        policy.UpdatedBy = userId;

        await _context.SaveChangesAsync(ct);
        return ApiResponse<OvertimePolicyResponse>.Ok(ToResponse(policy), "Overtime policy updated successfully.");
    }

    public async Task<ApiResponse<bool>> DeletePolicyAsync(Guid id, string userId, CancellationToken ct = default)
    {
        var policy = await _context.OvertimePolicies
            .Include(p => p.EmployeeAssignments)
            .Include(p => p.Departments)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        if (policy is null)
            return ApiResponse<bool>.Fail($"Overtime policy with ID '{id}' was not found.");

        if (policy.EmployeeAssignments.Any() || policy.Departments.Any())
            return ApiResponse<bool>.Fail("Cannot delete policy because it is currently assigned to one or more employees or departments. Deactivate it instead.");

        if (policy.IsCompanyDefault)
            return ApiResponse<bool>.Fail("Cannot delete the company default policy. Assign another policy as company default first.");

        _context.OvertimePolicies.Remove(policy);
        await _context.SaveChangesAsync(ct);
        return ApiResponse<bool>.Ok(true, "Overtime policy deleted successfully.");
    }

    public async Task<OvertimePolicyResolutionResult> ResolvePolicyAsync(Guid employeeId, DateOnly workDate, CancellationToken ct = default)
    {
        // 1. Employee-specific effective assignment
        var empAssignment = await _context.EmployeeOvertimePolicies
            .Include(a => a.OvertimePolicy)
            .Where(a => a.EmployeeId == employeeId &&
                        a.EffectiveFrom <= workDate &&
                        (!a.EffectiveTo.HasValue || a.EffectiveTo.Value >= workDate))
            .OrderByDescending(a => a.EffectiveFrom)
            .FirstOrDefaultAsync(ct);

        if (empAssignment?.OvertimePolicy != null && empAssignment.OvertimePolicy.IsActive)
        {
            return MapResolution(empAssignment.OvertimePolicy, "Employee");
        }

        // 2. Department-level policy
        var employee = await _context.Employees
            .Include(e => e.Department)
                .ThenInclude(d => d!.OvertimePolicy)
            .FirstOrDefaultAsync(e => e.Id == employeeId, ct);

        if (employee?.Department?.OvertimePolicy != null && employee.Department.OvertimePolicy.IsActive)
        {
            return MapResolution(employee.Department.OvertimePolicy, "Department");
        }

        // 3. Category default policy
        if (employee != null && !string.IsNullOrWhiteSpace(employee.Category))
        {
            var categoryPolicy = await _context.OvertimePolicies
                .FirstOrDefaultAsync(p => p.TargetCategory == employee.Category && p.IsActive, ct);

            if (categoryPolicy != null)
            {
                return MapResolution(categoryPolicy, "Category");
            }
        }

        // 4. Company default policy
        var companyDefault = await _context.OvertimePolicies
            .FirstOrDefaultAsync(p => p.IsCompanyDefault && p.IsActive, ct);

        if (companyDefault != null)
        {
            return MapResolution(companyDefault, "CompanyDefault");
        }

        // 5. Fail safe: Not eligible
        return new OvertimePolicyResolutionResult
        {
            IsResolved = false,
            ResolvedFromLevel = "None",
            PolicyName = "None (Fail-Safe)",
            IsOvertimeEligible = false,
            OvertimeMode = OvertimeMode.None
        };
    }

    public async Task<ApiResponse<bool>> AssignPolicyToEmployeeAsync(AssignEmployeeOvertimePolicyRequest request, string userId, CancellationToken ct = default)
    {
        var employee = await _context.Employees.FindAsync([request.EmployeeId], ct);
        if (employee is null)
            return ApiResponse<bool>.Fail("Employee not found.");

        var policy = await _context.OvertimePolicies.FindAsync([request.OvertimePolicyId], ct);
        if (policy is null)
            return ApiResponse<bool>.Fail("Overtime policy not found.");

        var assignment = new EmployeeOvertimePolicy
        {
            Id = Guid.NewGuid(),
            EmployeeId = request.EmployeeId,
            OvertimePolicyId = request.OvertimePolicyId,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            Notes = request.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow,
            CreatedBy = userId
        };

        _context.EmployeeOvertimePolicies.Add(assignment);
        await _context.SaveChangesAsync(ct);
        return ApiResponse<bool>.Ok(true, "Overtime policy assigned to employee successfully.");
    }

    public async Task<ApiResponse<bool>> AssignPolicyToDepartmentAsync(Guid departmentId, Guid? policyId, string userId, CancellationToken ct = default)
    {
        var department = await _context.Departments.FindAsync([departmentId], ct);
        if (department is null)
            return ApiResponse<bool>.Fail("Department not found.");

        if (policyId.HasValue)
        {
            var policy = await _context.OvertimePolicies.FindAsync([policyId.Value], ct);
            if (policy is null)
                return ApiResponse<bool>.Fail("Overtime policy not found.");
        }

        department.OvertimePolicyId = policyId;
        department.UpdatedAt = DateTime.UtcNow;
        department.UpdatedBy = userId;

        await _context.SaveChangesAsync(ct);
        return ApiResponse<bool>.Ok(true, "Department overtime policy updated successfully.");
    }

    private static OvertimePolicyResponse ToResponse(OvertimePolicy p) => new()
    {
        Id = p.Id,
        Name = p.Name,
        Description = p.Description,
        IsOvertimeEligible = p.IsOvertimeEligible,
        OvertimeMode = p.OvertimeMode,
        NormalMultiplier = p.NormalMultiplier,
        WeekendMultiplier = p.WeekendMultiplier,
        HolidayMultiplier = p.HolidayMultiplier,
        SpecialMultiplier = p.SpecialMultiplier,
        DailyOvertimeThresholdMinutes = p.DailyOvertimeThresholdMinutes,
        MinimumOvertimeMinutes = p.MinimumOvertimeMinutes,
        DailyOvertimeCapMinutes = p.DailyOvertimeCapMinutes,
        MonthlyOvertimeCapMinutes = p.MonthlyOvertimeCapMinutes,
        RoundingMethod = p.RoundingMethod,
        RoundingIntervalMinutes = p.RoundingIntervalMinutes,
        CalculationBase = p.CalculationBase,
        DefaultCompensationType = p.DefaultCompensationType,
        RequireSupervisorApproval = p.RequireSupervisorApproval,
        CountRosterShiftAsPreAuthorized = p.CountRosterShiftAsPreAuthorized,
        IsActive = p.IsActive,
        IsCompanyDefault = p.IsCompanyDefault,
        TargetCategory = p.TargetCategory,
        CreatedAt = p.CreatedAt
    };

    private static OvertimePolicyResolutionResult MapResolution(OvertimePolicy p, string level) => new()
    {
        IsResolved = true,
        ResolvedFromLevel = level,
        PolicyId = p.Id,
        PolicyName = p.Name,
        IsOvertimeEligible = p.IsOvertimeEligible,
        OvertimeMode = p.OvertimeMode,
        NormalMultiplier = p.NormalMultiplier,
        WeekendMultiplier = p.WeekendMultiplier,
        HolidayMultiplier = p.HolidayMultiplier,
        SpecialMultiplier = p.SpecialMultiplier,
        DailyOvertimeThresholdMinutes = p.DailyOvertimeThresholdMinutes,
        MinimumOvertimeMinutes = p.MinimumOvertimeMinutes,
        DailyOvertimeCapMinutes = p.DailyOvertimeCapMinutes,
        MonthlyOvertimeCapMinutes = p.MonthlyOvertimeCapMinutes,
        RoundingMethod = p.RoundingMethod,
        RoundingIntervalMinutes = p.RoundingIntervalMinutes,
        CalculationBase = p.CalculationBase,
        CompensationType = p.DefaultCompensationType,
        RequireSupervisorApproval = p.RequireSupervisorApproval,
        CountRosterShiftAsPreAuthorized = p.CountRosterShiftAsPreAuthorized
    };
}
