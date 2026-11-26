using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services;

public sealed class MonthlyOvertimeAdjustmentService : IMonthlyOvertimeAdjustmentService
{
    private readonly AppDbContext _context;

    public MonthlyOvertimeAdjustmentService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<List<MonthlyOvertimeAdjustmentResponse>>> GetAdjustmentsAsync(string monthYear, Guid? employeeId, CancellationToken ct = default)
    {
        var query = _context.MonthlyOvertimeAdjustments
            .Include(a => a.Employee)
            .AsNoTracking()
            .Where(a => a.MonthYear == monthYear);

        if (employeeId.HasValue)
            query = query.Where(a => a.EmployeeId == employeeId.Value);

        var list = await query
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync(ct);

        var response = list.Select(a => new MonthlyOvertimeAdjustmentResponse
        {
            Id = a.Id,
            EmployeeId = a.EmployeeId,
            EmployeeCode = a.Employee.Code,
            EmployeeName = a.Employee.FullName,
            MonthYear = a.MonthYear,
            WorkDate = a.WorkDate,
            Type = a.Type,
            AdjustmentMinutes = a.AdjustmentMinutes,
            OvertimeRateType = a.OvertimeRateType,
            MultiplierSnapshot = a.MultiplierSnapshot,
            HourlyRateSnapshot = a.HourlyRateSnapshot,
            CalculationBase = a.CalculationBase,
            AdjustmentAmount = a.AdjustmentAmount,
            Reason = a.Reason,
            Status = a.Status,
            CreatedBy = a.CreatedBy,
            CreatedAt = a.CreatedAt,
            ApprovedBy = a.ApprovedBy,
            ApprovedAt = a.ApprovedAt,
            RejectionReason = a.RejectionReason
        }).ToList();

        return ApiResponse<List<MonthlyOvertimeAdjustmentResponse>>.Ok(response);
    }

    public async Task<ApiResponse<MonthlyOvertimeAdjustmentResponse>> CreateAdjustmentAsync(CreateOvertimeAdjustmentRequest request, string userId, CancellationToken ct = default)
    {
        var employee = await _context.Employees
            .Include(e => e.Contracts.Where(c => c.IsActive))
            .FirstOrDefaultAsync(e => e.Id == request.EmployeeId, ct);

        if (employee is null)
            return ApiResponse<MonthlyOvertimeAdjustmentResponse>.Fail("Employee not found.");

        if (string.IsNullOrWhiteSpace(request.MonthYear))
            return ApiResponse<MonthlyOvertimeAdjustmentResponse>.Fail("MonthYear is required (YYYY-MM).");

        if (request.AdjustmentMinutes <= 0)
            return ApiResponse<MonthlyOvertimeAdjustmentResponse>.Fail("Adjustment minutes must be greater than 0.");

        if (string.IsNullOrWhiteSpace(request.Reason))
            return ApiResponse<MonthlyOvertimeAdjustmentResponse>.Fail("A justification reason is required for manual overtime adjustments.");

        var isPayrollLocked = await _context.PayrollRuns
            .AsNoTracking()
            .AnyAsync(r => r.MonthYear == request.MonthYear &&
                           (r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid) &&
                           (r.DepartmentCategory == null || r.DepartmentCategory == employee.Category), ct);
        if (isPayrollLocked)
            return ApiResponse<MonthlyOvertimeAdjustmentResponse>.Fail($"Payroll for {request.MonthYear} is already approved or paid and locked.");

        if (request.CustomHourlyRate.HasValue && (request.CustomHourlyRate.Value <= 0 || request.CustomHourlyRate.Value > 100000m))
            return ApiResponse<MonthlyOvertimeAdjustmentResponse>.Fail("CustomHourlyRate must be between 0 and 100,000.");

        if (request.Multiplier < 0 || request.Multiplier > 10m)
            return ApiResponse<MonthlyOvertimeAdjustmentResponse>.Fail("Multiplier must be between 0 and 10.");

        // Determine Hourly Rate Snapshot
        decimal hourlyRate = request.CustomHourlyRate ?? 0m;
        if (hourlyRate <= 0m)
        {
            if (request.WorkDate.HasValue)
            {
                var daily = await _context.DailyAttendances
                    .FirstOrDefaultAsync(d => d.EmployeeId == request.EmployeeId && d.Date == request.WorkDate.Value, ct);

                if (daily?.OvertimeHourlyRateSnapshot.HasValue == true && daily.OvertimeHourlyRateSnapshot.Value > 0)
                {
                    hourlyRate = daily.OvertimeHourlyRateSnapshot.Value;
                }
            }

            if (hourlyRate <= 0m)
            {
                var contract = employee.Contracts.FirstOrDefault(c => c.IsActive);
                if (contract != null)
                {
                    decimal baseAmount = request.CalculationBase == OvertimeCalculationBase.GrossSalary
                        ? (contract.BasicRate + contract.AttendanceAllowance + contract.OtherAllowances)
                        : contract.BasicRate;

                    decimal divisorDays = contract.MonthlyDivisorDays > 0 ? contract.MonthlyDivisorDays : 30m;
                    decimal shiftHours = contract.DailyShiftHours > 0 ? contract.DailyShiftHours : 10m;
                    decimal monthlyHours = contract.PayType == PayType.DailyWage ? shiftHours : divisorDays * shiftHours;
                    hourlyRate = monthlyHours > 0 ? baseAmount / monthlyHours : 0m;
                }
            }
        }

        decimal multiplier = request.Multiplier > 0 ? request.Multiplier : 1.5m;
        decimal adjustmentAmount = Math.Round((request.AdjustmentMinutes / 60m) * hourlyRate * multiplier, 2);

        var adjustment = new MonthlyOvertimeAdjustment
        {
            Id = Guid.NewGuid(),
            EmployeeId = request.EmployeeId,
            MonthYear = request.MonthYear,
            WorkDate = request.WorkDate,
            Type = request.Type,
            AdjustmentMinutes = request.AdjustmentMinutes,
            OvertimeRateType = request.OvertimeRateType,
            MultiplierSnapshot = multiplier,
            HourlyRateSnapshot = Math.Round(hourlyRate, 4),
            CalculationBase = request.CalculationBase.ToString(),
            AdjustmentAmount = adjustmentAmount,
            Reason = request.Reason.Trim(),
            Status = OvertimeAdjustmentStatus.Approved, // Direct HR entry is approved upon entry (audited)
            CreatedBy = userId,
            ApprovedBy = userId,
            ApprovedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };

        _context.MonthlyOvertimeAdjustments.Add(adjustment);
        await _context.SaveChangesAsync(ct);

        return ApiResponse<MonthlyOvertimeAdjustmentResponse>.Ok(new MonthlyOvertimeAdjustmentResponse
        {
            Id = adjustment.Id,
            EmployeeId = employee.Id,
            EmployeeCode = employee.Code,
            EmployeeName = employee.FullName,
            MonthYear = adjustment.MonthYear,
            WorkDate = adjustment.WorkDate,
            Type = adjustment.Type,
            AdjustmentMinutes = adjustment.AdjustmentMinutes,
            OvertimeRateType = adjustment.OvertimeRateType,
            MultiplierSnapshot = adjustment.MultiplierSnapshot,
            HourlyRateSnapshot = adjustment.HourlyRateSnapshot,
            CalculationBase = adjustment.CalculationBase,
            AdjustmentAmount = adjustment.AdjustmentAmount,
            Reason = adjustment.Reason,
            Status = adjustment.Status,
            CreatedBy = adjustment.CreatedBy,
            CreatedAt = adjustment.CreatedAt,
            ApprovedBy = adjustment.ApprovedBy,
            ApprovedAt = adjustment.ApprovedAt
        }, "Monthly overtime adjustment created and recorded successfully.");
    }

    public async Task<ApiResponse<bool>> ApproveAdjustmentAsync(Guid adjustmentId, string userId, CancellationToken ct = default)
    {
        var adjustment = await _context.MonthlyOvertimeAdjustments
            .Include(a => a.Employee)
            .FirstOrDefaultAsync(a => a.Id == adjustmentId, ct);
        if (adjustment is null)
            return ApiResponse<bool>.Fail($"Adjustment with ID '{adjustmentId}' was not found.");

        var isPayrollLocked = await _context.PayrollRuns
            .AsNoTracking()
            .AnyAsync(r => r.MonthYear == adjustment.MonthYear &&
                           (r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid) &&
                           (r.DepartmentCategory == null || r.DepartmentCategory == adjustment.Employee.Category), ct);
        if (isPayrollLocked)
            return ApiResponse<bool>.Fail($"Payroll for {adjustment.MonthYear} is already approved or paid and locked.");

        if (!string.IsNullOrWhiteSpace(adjustment.CreatedBy) &&
            string.Equals(adjustment.CreatedBy, userId, StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<bool>.Fail("Cannot self-approve an adjustment you created.");
        }

        adjustment.Status = OvertimeAdjustmentStatus.Approved;
        adjustment.ApprovedBy = userId;
        adjustment.ApprovedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(ct);
        return ApiResponse<bool>.Ok(true, "Adjustment approved.");
    }

    public async Task<ApiResponse<bool>> RejectAdjustmentAsync(Guid adjustmentId, string rejectionReason, string userId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rejectionReason))
            return ApiResponse<bool>.Fail("Rejection reason is required.");

        var adjustment = await _context.MonthlyOvertimeAdjustments
            .Include(a => a.Employee)
            .FirstOrDefaultAsync(a => a.Id == adjustmentId, ct);
        if (adjustment is null)
            return ApiResponse<bool>.Fail($"Adjustment with ID '{adjustmentId}' was not found.");

        var isPayrollLocked = await _context.PayrollRuns
            .AsNoTracking()
            .AnyAsync(r => r.MonthYear == adjustment.MonthYear &&
                           (r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid) &&
                           (r.DepartmentCategory == null || r.DepartmentCategory == adjustment.Employee.Category), ct);
        if (isPayrollLocked)
            return ApiResponse<bool>.Fail($"Payroll for {adjustment.MonthYear} is already approved or paid and locked.");

        adjustment.Status = OvertimeAdjustmentStatus.Rejected;
        adjustment.RejectionReason = rejectionReason.Trim();
        adjustment.ApprovedBy = userId;
        adjustment.ApprovedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(ct);
        return ApiResponse<bool>.Ok(true, "Adjustment rejected.");
    }
}
