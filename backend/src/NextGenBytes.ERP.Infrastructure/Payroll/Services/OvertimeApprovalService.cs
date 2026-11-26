using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services;

public sealed class OvertimeApprovalService : IOvertimeApprovalService
{
    private readonly AppDbContext _context;

    public OvertimeApprovalService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<List<OvertimeRequestResponse>>> GetRequestsAsync(OvertimeRequestFilter filter, CancellationToken ct = default)
    {
        var query = _context.OvertimeRequests
            .Include(r => r.Employee)
                .ThenInclude(e => e.Department)
            .Include(r => r.Employee)
                .ThenInclude(e => e.Contracts.Where(c => c.IsActive))
            .Include(r => r.DailyAttendance)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.MonthYear) && filter.MonthYear.Length == 7 && filter.MonthYear.Contains('-'))
        {
            var parts = filter.MonthYear.Split('-');
            if (int.TryParse(parts[0], out var y) && int.TryParse(parts[1], out var m))
            {
                query = query.Where(r => r.WorkDate.Year == y && r.WorkDate.Month == m);
            }
        }

        if (filter.StartDate.HasValue)
            query = query.Where(r => r.WorkDate >= filter.StartDate.Value);

        if (filter.EndDate.HasValue)
            query = query.Where(r => r.WorkDate <= filter.EndDate.Value);

        if (filter.EmployeeId.HasValue)
            query = query.Where(r => r.EmployeeId == filter.EmployeeId.Value);

        if (filter.DepartmentId.HasValue)
            query = query.Where(r => r.Employee.DepartmentId == filter.DepartmentId.Value);

        if (filter.Status.HasValue)
            query = query.Where(r => r.Status == filter.Status.Value);

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim().ToLower();
            query = query.Where(r => r.Employee.FullName.ToLower().Contains(search) ||
                                     r.Employee.Code.ToLower().Contains(search));
        }

        var list = await query
            .OrderByDescending(r => r.WorkDate)
            .ThenBy(r => r.Employee.FullName)
            .ToListAsync(ct);

        var response = list.Select(r =>
        {
            decimal hourlyRate = r.DailyAttendance?.OvertimeHourlyRateSnapshot ?? 0m;
            if (hourlyRate == 0m)
            {
                var contract = r.Employee.Contracts.FirstOrDefault(c => c.IsActive);
                if (contract != null)
                {
                    decimal divisorDays = contract.MonthlyDivisorDays > 0 ? contract.MonthlyDivisorDays : 30m;
                    decimal shiftHours = contract.DailyShiftHours > 0 ? contract.DailyShiftHours : 10m;
                    decimal monthlyHours = contract.PayType == PayType.DailyWage ? shiftHours : divisorDays * shiftHours;
                    hourlyRate = monthlyHours > 0 ? contract.BasicRate / monthlyHours : 0m;
                }
            }

            int payableMinutes = r.Status == OvertimeRequestStatus.Approved ? r.ApprovedMinutes : r.AuthorizedMinutes;
            decimal estimatedAmount = Math.Round((payableMinutes / 60m) * hourlyRate * r.AppliedMultiplier, 2);

            return new OvertimeRequestResponse
            {
                Id = r.Id,
                EmployeeId = r.EmployeeId,
                EmployeeCode = r.Employee.Code,
                EmployeeName = r.Employee.FullName,
                DepartmentName = r.Employee.Department?.Name ?? r.Employee.Category,
                DailyAttendanceId = r.DailyAttendanceId,
                WorkDate = r.WorkDate,
                AuthorizedStartTime = r.AuthorizedStartTime,
                AuthorizedEndTime = r.AuthorizedEndTime,
                AuthorizedMinutes = r.AuthorizedMinutes,
                ActualWorkedMinutes = r.ActualWorkedMinutes,
                ApprovedMinutes = r.ApprovedMinutes,
                OvertimeRateType = r.OvertimeRateType,
                AppliedMultiplier = r.AppliedMultiplier,
                HourlyRateSnapshot = hourlyRate,
                EstimatedPayableAmount = estimatedAmount,
                RequestReason = r.RequestReason,
                RequestedBy = r.RequestedBy,
                ApprovedBy = r.ApprovedBy,
                ApprovalDate = r.ApprovalDate,
                RejectionReason = r.RejectionReason,
                Status = r.Status,
                CreatedAt = r.CreatedAt
            };
        }).ToList();

        return ApiResponse<List<OvertimeRequestResponse>>.Ok(response);
    }

    public async Task<ApiResponse<OvertimeRequestResponse>> CreatePreApprovalRequestAsync(CreatePreApprovalRequest request, string userId, CancellationToken ct = default)
    {
        var employee = await _context.Employees
            .Include(e => e.Department)
            .FirstOrDefaultAsync(e => e.Id == request.EmployeeId, ct);

        if (employee is null)
            return ApiResponse<OvertimeRequestResponse>.Fail("Employee not found.");

        if (request.AuthorizedMinutes <= 0)
            return ApiResponse<OvertimeRequestResponse>.Fail("Authorized minutes must be greater than 0.");

        var existing = await _context.OvertimeRequests
            .FirstOrDefaultAsync(r => r.EmployeeId == request.EmployeeId && r.WorkDate == request.WorkDate, ct);

        if (existing != null)
            return ApiResponse<OvertimeRequestResponse>.Fail($"An overtime request already exists for this employee on {request.WorkDate:yyyy-MM-dd}.");

        var preApproval = new OvertimeRequest
        {
            Id = Guid.NewGuid(),
            EmployeeId = request.EmployeeId,
            WorkDate = request.WorkDate,
            AuthorizedStartTime = request.AuthorizedStartTime,
            AuthorizedEndTime = request.AuthorizedEndTime,
            AuthorizedMinutes = request.AuthorizedMinutes,
            ActualWorkedMinutes = 0,
            ApprovedMinutes = request.AuthorizedMinutes,
            OvertimeRateType = "Normal",
            AppliedMultiplier = 1.5m,
            RequestReason = request.Reason.Trim(),
            RequestedBy = userId,
            ApprovedBy = userId,
            ApprovalDate = DateTime.UtcNow,
            Status = OvertimeRequestStatus.Approved,
            CreatedAt = DateTime.UtcNow
        };

        _context.OvertimeRequests.Add(preApproval);
        await _context.SaveChangesAsync(ct);

        return ApiResponse<OvertimeRequestResponse>.Ok(new OvertimeRequestResponse
        {
            Id = preApproval.Id,
            EmployeeId = employee.Id,
            EmployeeCode = employee.Code,
            EmployeeName = employee.FullName,
            DepartmentName = employee.Department?.Name ?? employee.Category,
            WorkDate = preApproval.WorkDate,
            AuthorizedStartTime = preApproval.AuthorizedStartTime,
            AuthorizedEndTime = preApproval.AuthorizedEndTime,
            AuthorizedMinutes = preApproval.AuthorizedMinutes,
            ActualWorkedMinutes = 0,
            ApprovedMinutes = preApproval.ApprovedMinutes,
            OvertimeRateType = preApproval.OvertimeRateType,
            AppliedMultiplier = preApproval.AppliedMultiplier,
            RequestReason = preApproval.RequestReason,
            RequestedBy = preApproval.RequestedBy,
            ApprovedBy = preApproval.ApprovedBy,
            ApprovalDate = preApproval.ApprovalDate,
            Status = preApproval.Status,
            CreatedAt = preApproval.CreatedAt
        }, "Pre-approved overtime authorization registered successfully.");
    }

    public async Task<ApiResponse<bool>> ApproveRequestAsync(Guid requestId, int? approvedMinutes, string userId, string? notes, CancellationToken ct = default)
    {
        var request = await _context.OvertimeRequests
            .Include(r => r.DailyAttendance)
            .Include(r => r.Employee)
                .ThenInclude(e => e.Contracts.Where(c => c.IsActive))
            .FirstOrDefaultAsync(r => r.Id == requestId, ct);

        if (request is null)
            return ApiResponse<bool>.Fail($"Overtime request with ID '{requestId}' was not found.");

        var workMonth = $"{request.WorkDate.Year:D4}-{request.WorkDate.Month:D2}";
        var isPayrollLocked = await _context.PayrollRuns
            .AsNoTracking()
            .AnyAsync(r => r.MonthYear == workMonth &&
                           (r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid) &&
                           (r.DepartmentCategory == null || r.DepartmentCategory == request.Employee.Category), ct);
        if (isPayrollLocked)
            return ApiResponse<bool>.Fail($"Payroll for {workMonth} is already approved or paid and locked.");

        if (request.Status != OvertimeRequestStatus.Pending)
            return ApiResponse<bool>.Fail($"Overtime request is already {request.Status}.");

        if (!string.IsNullOrWhiteSpace(request.RequestedBy) &&
            !string.Equals(request.RequestedBy, "System", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(request.RequestedBy, "System (Biometric)", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(request.RequestedBy, userId, StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<bool>.Fail("Cannot self-approve an overtime request you submitted.");
        }

        int minutesToApprove = approvedMinutes ?? (request.ActualWorkedMinutes > 0 ? request.ActualWorkedMinutes : request.AuthorizedMinutes);
        if (minutesToApprove < 0)
            return ApiResponse<bool>.Fail("Approved minutes cannot be negative.");

        request.ApprovedMinutes = minutesToApprove;
        request.Status = OvertimeRequestStatus.Approved;
        request.ApprovedBy = userId;
        request.ApprovalDate = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(notes))
            request.RequestReason = $"{request.RequestReason} | Note: {notes}".Trim();

        // Update linked DailyAttendance
        if (request.DailyAttendance != null)
        {
            var daily = request.DailyAttendance;
            daily.OvertimeApprovedMinutes = minutesToApprove;
            daily.PendingOvertimeMinutes = 0;
            daily.OvertimeMinutes = minutesToApprove;
            daily.IsOvertimeApproved = true;

            decimal hourlyRate = daily.OvertimeHourlyRateSnapshot ?? 0m;
            if (hourlyRate == 0m)
            {
                var contract = request.Employee.Contracts.FirstOrDefault(c => c.IsActive);
                if (contract != null)
                {
                    decimal divisorDays = contract.MonthlyDivisorDays > 0 ? contract.MonthlyDivisorDays : 30m;
                    decimal shiftHours = contract.DailyShiftHours > 0 ? contract.DailyShiftHours : 10m;
                    decimal monthlyHours = contract.PayType == PayType.DailyWage ? shiftHours : divisorDays * shiftHours;
                    hourlyRate = monthlyHours > 0 ? contract.BasicRate / monthlyHours : 0m;
                    daily.OvertimeHourlyRateSnapshot = Math.Round(hourlyRate, 4);
                }
            }

            daily.OvertimeCalculatedAmount = Math.Round((minutesToApprove / 60m) * hourlyRate * request.AppliedMultiplier, 2);
            daily.UpdatedAt = DateTime.UtcNow;
            daily.UpdatedBy = userId;
        }

        await _context.SaveChangesAsync(ct);
        return ApiResponse<bool>.Ok(true, "Overtime request approved successfully.");
    }

    public async Task<ApiResponse<bool>> RejectRequestAsync(Guid requestId, string rejectionReason, string userId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rejectionReason))
            return ApiResponse<bool>.Fail("Rejection reason is mandatory.");

        var request = await _context.OvertimeRequests
            .Include(r => r.DailyAttendance)
            .Include(r => r.Employee)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct);

        if (request is null)
            return ApiResponse<bool>.Fail($"Overtime request with ID '{requestId}' was not found.");

        var workMonth = $"{request.WorkDate.Year:D4}-{request.WorkDate.Month:D2}";
        var isPayrollLocked = await _context.PayrollRuns
            .AsNoTracking()
            .AnyAsync(r => r.MonthYear == workMonth &&
                           (r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid) &&
                           (r.DepartmentCategory == null || r.DepartmentCategory == request.Employee.Category), ct);
        if (isPayrollLocked)
            return ApiResponse<bool>.Fail($"Payroll for {workMonth} is already approved or paid and locked.");

        request.Status = OvertimeRequestStatus.Rejected;
        request.RejectionReason = rejectionReason.Trim();
        request.ApprovedBy = userId;
        request.ApprovalDate = DateTime.UtcNow;

        if (request.DailyAttendance != null)
        {
            var daily = request.DailyAttendance;
            daily.OvertimeApprovedMinutes = 0;
            daily.PendingOvertimeMinutes = 0;
            daily.OvertimeRejectedMinutes = request.AuthorizedMinutes;
            daily.OvertimeMinutes = 0;
            daily.IsOvertimeApproved = false;
            daily.OvertimeCalculatedAmount = 0m;
            daily.UpdatedAt = DateTime.UtcNow;
            daily.UpdatedBy = userId;
        }

        await _context.SaveChangesAsync(ct);
        return ApiResponse<bool>.Ok(true, "Overtime request rejected.");
    }

    public async Task<ApiResponse<int>> BulkApproveRequestsAsync(BulkApproveOvertimeRequest request, string userId, CancellationToken ct = default)
    {
        if (request.RequestIds.Count == 0)
            return ApiResponse<int>.Fail("No request IDs provided.");

        var distinctIds = request.RequestIds.Distinct().ToList();
        var items = await _context.OvertimeRequests
            .Include(r => r.DailyAttendance)
            .Include(r => r.Employee)
                .ThenInclude(e => e.Contracts.Where(c => c.IsActive))
            .Where(r => distinctIds.Contains(r.Id))
            .ToListAsync(ct);

        if (items.Count == 0)
            return ApiResponse<int>.Ok(0, "Successfully approved 0 overtime request(s).");

        var months = items.Select(r => $"{r.WorkDate.Year:D4}-{r.WorkDate.Month:D2}").Distinct().ToList();
        var lockedRuns = await _context.PayrollRuns
            .AsNoTracking()
            .Where(r => months.Contains(r.MonthYear) &&
                        (r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid))
            .Select(r => new { r.MonthYear, r.DepartmentCategory })
            .ToListAsync(ct);

        int count = 0;
        var utcNow = DateTime.UtcNow;

        foreach (var item in items)
        {
            if (item.Status != OvertimeRequestStatus.Pending)
                continue;

            var workMonth = $"{item.WorkDate.Year:D4}-{item.WorkDate.Month:D2}";
            if (lockedRuns.Any(lr => lr.MonthYear == workMonth && (lr.DepartmentCategory == null || lr.DepartmentCategory == item.Employee.Category)))
                continue;

            if (!string.IsNullOrWhiteSpace(item.RequestedBy) &&
                !string.Equals(item.RequestedBy, "System", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(item.RequestedBy, "System (Biometric)", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(item.RequestedBy, userId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            int minutesToApprove = item.ActualWorkedMinutes > 0 ? item.ActualWorkedMinutes : item.AuthorizedMinutes;
            if (minutesToApprove < 0)
                continue;

            item.ApprovedMinutes = minutesToApprove;
            item.Status = OvertimeRequestStatus.Approved;
            item.ApprovedBy = userId;
            item.ApprovalDate = utcNow;
            if (!string.IsNullOrWhiteSpace(request.Notes))
                item.RequestReason = $"{item.RequestReason} | Note: {request.Notes}".Trim();

            if (item.DailyAttendance != null)
            {
                var daily = item.DailyAttendance;
                daily.OvertimeApprovedMinutes = minutesToApprove;
                daily.PendingOvertimeMinutes = 0;
                daily.OvertimeMinutes = minutesToApprove;
                daily.IsOvertimeApproved = true;

                decimal hourlyRate = daily.OvertimeHourlyRateSnapshot ?? 0m;
                if (hourlyRate == 0m)
                {
                    var contract = item.Employee.Contracts.FirstOrDefault(c => c.IsActive);
                    if (contract != null)
                    {
                        decimal divisorDays = contract.MonthlyDivisorDays > 0 ? contract.MonthlyDivisorDays : 30m;
                        decimal shiftHours = contract.DailyShiftHours > 0 ? contract.DailyShiftHours : 10m;
                        decimal monthlyHours = contract.PayType == PayType.DailyWage ? shiftHours : divisorDays * shiftHours;
                        hourlyRate = monthlyHours > 0 ? contract.BasicRate / monthlyHours : 0m;
                        daily.OvertimeHourlyRateSnapshot = Math.Round(hourlyRate, 4);
                    }
                }

                daily.OvertimeCalculatedAmount = Math.Round((minutesToApprove / 60m) * hourlyRate * item.AppliedMultiplier, 2);
                daily.UpdatedAt = utcNow;
                daily.UpdatedBy = userId;
            }

            count++;
        }

        if (count > 0)
            await _context.SaveChangesAsync(ct);

        return ApiResponse<int>.Ok(count, $"Successfully approved {count} overtime request(s).");
    }

    public async Task<ApiResponse<int>> BulkRejectRequestsAsync(BulkRejectOvertimeRequest request, string userId, CancellationToken ct = default)
    {
        if (request.RequestIds.Count == 0)
            return ApiResponse<int>.Fail("No request IDs provided.");

        if (string.IsNullOrWhiteSpace(request.RejectionReason))
            return ApiResponse<int>.Fail("Rejection reason is required for bulk rejection.");

        var distinctIds = request.RequestIds.Distinct().ToList();
        var items = await _context.OvertimeRequests
            .Include(r => r.DailyAttendance)
            .Include(r => r.Employee)
            .Where(r => distinctIds.Contains(r.Id))
            .ToListAsync(ct);

        if (items.Count == 0)
            return ApiResponse<int>.Ok(0, "Successfully rejected 0 overtime request(s).");

        var months = items.Select(r => $"{r.WorkDate.Year:D4}-{r.WorkDate.Month:D2}").Distinct().ToList();
        var lockedRuns = await _context.PayrollRuns
            .AsNoTracking()
            .Where(r => months.Contains(r.MonthYear) &&
                        (r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid))
            .Select(r => new { r.MonthYear, r.DepartmentCategory })
            .ToListAsync(ct);

        int count = 0;
        var utcNow = DateTime.UtcNow;
        var trimmedReason = request.RejectionReason.Trim();

        foreach (var item in items)
        {
            var workMonth = $"{item.WorkDate.Year:D4}-{item.WorkDate.Month:D2}";
            if (lockedRuns.Any(lr => lr.MonthYear == workMonth && (lr.DepartmentCategory == null || lr.DepartmentCategory == item.Employee.Category)))
                continue;

            item.Status = OvertimeRequestStatus.Rejected;
            item.RejectionReason = trimmedReason;
            item.ApprovedBy = userId;
            item.ApprovalDate = utcNow;

            if (item.DailyAttendance != null)
            {
                var daily = item.DailyAttendance;
                daily.OvertimeApprovedMinutes = 0;
                daily.PendingOvertimeMinutes = 0;
                daily.OvertimeRejectedMinutes = item.AuthorizedMinutes;
                daily.OvertimeMinutes = 0;
                daily.IsOvertimeApproved = false;
                daily.OvertimeCalculatedAmount = 0m;
                daily.UpdatedAt = utcNow;
                daily.UpdatedBy = userId;
            }

            count++;
        }

        if (count > 0)
            await _context.SaveChangesAsync(ct);

        return ApiResponse<int>.Ok(count, $"Successfully rejected {count} overtime request(s).");
    }
}
