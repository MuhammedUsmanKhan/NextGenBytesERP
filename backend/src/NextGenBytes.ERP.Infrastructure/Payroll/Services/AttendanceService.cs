using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services;

public sealed class AttendanceService : IAttendanceService
{
    private readonly AppDbContext _context;
    private readonly IBiometricAttendanceService? _biometricAttendanceService;

    public AttendanceService(
        AppDbContext context,
        IBiometricAttendanceService? biometricAttendanceService = null)
    {
        _context = context;
        _biometricAttendanceService = biometricAttendanceService;
    }

    public async Task<ApiResponse<List<AttendanceSummaryResponse>>> GetMonthAttendanceAsync(
        string monthYear,
        string? category = null,
        Guid? departmentId = null,
        string? search = null)
    {
        if (string.IsNullOrWhiteSpace(monthYear))
            monthYear = DateTime.UtcNow.ToString("yyyy-MM");

        IQueryable<Employee> empQuery = _context.Employees
            .AsNoTracking()
            .Include(x => x.Department)
            .Include(x => x.Contracts.Where(c => c.IsActive))
            .Where(x => x.Status == "Active");

        if (!string.IsNullOrWhiteSpace(category))
            empQuery = empQuery.Where(x => x.Category == category);

        if (departmentId.HasValue)
            empQuery = empQuery.Where(x => x.DepartmentId == departmentId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            empQuery = empQuery.Where(x =>
                x.FullName.Contains(s) ||
                x.Code.Contains(s) ||
                (x.CNIC != null && x.CNIC.Contains(s)));
        }

        var employees = await empQuery
            .OrderBy(x => x.Code)
            .ToListAsync();

        if (!DateTime.TryParse($"{monthYear}-01", out var date))
        {
            date = DateTime.UtcNow;
            monthYear = date.ToString("yyyy-MM");
        }

        var start = DateOnly.FromDateTime(date);
        var end = start.AddMonths(1).AddDays(-1);
        var totalCalendarDays = (end.Day - start.Day + 1);

        // Fetch company holidays for target month
        var holidays = await _context.CompanyCalendarHolidays
            .AsNoTracking()
            .Where(h => (h.Date >= start && h.Date <= end) || h.IsRecurringYearly)
            .ToListAsync();

        var holidayDates = holidays
            .Where(h => (h.Date >= start && h.Date <= end) || (h.IsRecurringYearly && h.Date.Month == start.Month))
            .Select(h => new DateOnly(start.Year, h.Date.Month, h.Date.Day))
            .ToHashSet();

        int monthWeeklyOffs = 0;
        int monthHolidays = 0;
        for (var curr = start; curr <= end; curr = curr.AddDays(1))
        {
            var isHoliday = holidayDates.Contains(curr);
            var isSunday = curr.DayOfWeek == DayOfWeek.Sunday;
            if (isHoliday)
                monthHolidays++;
            else if (isSunday)
                monthWeeklyOffs++;
        }

        var summaries = await _context.AttendanceSummaries
            .AsNoTracking()
            .Where(x => x.MonthYear == monthYear)
            .ToDictionaryAsync(x => x.EmployeeId);

        var result = new List<AttendanceSummaryResponse>(employees.Count);

        foreach (var emp in employees)
        {
            var activeContract = emp.Contracts.FirstOrDefault(c => c.IsActive);

            if (summaries.TryGetValue(emp.Id, out var summary))
            {
                result.Add(summary.ToResponse(emp, activeContract, monthWeeklyOffs, monthHolidays, totalCalendarDays));
            }
            else
            {
                result.Add(emp.ToDefaultResponse(monthYear, activeContract, monthWeeklyOffs, monthHolidays, totalCalendarDays));
            }
        }

        return ApiResponse<List<AttendanceSummaryResponse>>.Ok(result);
    }

    public async Task<ApiResponse<AttendanceSummaryResponse>> UpsertAsync(
        UpsertAttendanceRequest request,
        string userId)
    {
        if (string.IsNullOrWhiteSpace(request.MonthYear))
            return ApiResponse<AttendanceSummaryResponse>.Fail("MonthYear is required (format: YYYY-MM).");

        var bulkRequest = new BulkUpsertAttendanceRequest
        {
            MonthYear = request.MonthYear,
            Items = [request.Item],
            OverrideReason = request.Item.OverrideReason
        };

        var bulkResult = await BulkUpsertAsync(bulkRequest, userId);
        if (!bulkResult.Success)
            return ApiResponse<AttendanceSummaryResponse>.Fail(bulkResult.Message ?? "Failed to save attendance.");

        var employee = await _context.Employees
            .Include(x => x.Department)
            .Include(x => x.Contracts.Where(c => c.IsActive))
            .FirstAsync(x => x.Id == request.Item.EmployeeId);

        var summary = await _context.AttendanceSummaries
            .FirstAsync(x => x.EmployeeId == request.Item.EmployeeId && x.MonthYear == request.MonthYear);

        return ApiResponse<AttendanceSummaryResponse>.Ok(
            summary.ToResponse(employee, employee.Contracts.FirstOrDefault(c => c.IsActive)),
            "Attendance record saved successfully.");
    }

    public async Task<ApiResponse<int>> BulkUpsertAsync(
        BulkUpsertAttendanceRequest request,
        string userId)
    {
        if (string.IsNullOrWhiteSpace(request.MonthYear))
            return ApiResponse<int>.Fail("MonthYear is required (format: YYYY-MM).");

        if (request.Items == null || request.Items.Count == 0)
            return ApiResponse<int>.Ok(0, "No attendance items provided.");

        if (!DateTime.TryParse($"{request.MonthYear}-01", out var monthDate))
            return ApiResponse<int>.Fail("Invalid MonthYear format. Expected YYYY-MM.");

        var daysInMonth = DateTime.DaysInMonth(monthDate.Year, monthDate.Month);
        var startDate = new DateOnly(monthDate.Year, monthDate.Month, 1);
        var endDate = new DateOnly(monthDate.Year, monthDate.Month, daysInMonth);

        var holidays = await _context.CompanyCalendarHolidays
            .AsNoTracking()
            .Where(h => (h.Date >= startDate && h.Date <= endDate) || h.IsRecurringYearly)
            .ToListAsync();
        var holidayDates = holidays
            .Where(h => (h.Date >= startDate && h.Date <= endDate) || (h.IsRecurringYearly && h.Date.Month == startDate.Month))
            .Select(h => new DateOnly(startDate.Year, h.Date.Month, h.Date.Day))
            .ToHashSet();

        int monthWeeklyOffs = 0;
        int monthHolidays = 0;
        for (var curr = startDate; curr <= endDate; curr = curr.AddDays(1))
        {
            var isHoliday = holidayDates.Contains(curr);
            var isSunday = curr.DayOfWeek == DayOfWeek.Sunday;
            if (isHoliday)
                monthHolidays++;
            else if (isSunday)
                monthWeeklyOffs++;
        }
        var scheduledWorkdays = daysInMonth - monthWeeklyOffs - monthHolidays;

        // Atomic transaction: one failing row rolls back the whole save
        using var tx = _context.Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory" ? null : await _context.Database.BeginTransactionAsync();

        // Check payroll lock inside the same transaction
        var isLocked = await _context.PayrollRuns
            .AnyAsync(r => r.MonthYear == request.MonthYear &&
                          (r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid));
        if (isLocked)
        {
            return ApiResponse<int>.Fail($"Attendance for month {request.MonthYear} is locked because payroll is approved or paid. Manual changes are not allowed.");
        }

        var empIds = request.Items.Select(x => x.EmployeeId).Distinct().ToList();

        var employees = await _context.Employees
            .Include(x => x.Contracts.Where(c => c.IsActive))
            .Where(x => empIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id);

        var existingSummaries = await _context.AttendanceSummaries
            .Where(x => x.MonthYear == request.MonthYear && empIds.Contains(x.EmployeeId))
            .ToDictionaryAsync(x => x.EmployeeId);

        // Phase 1: Upfront validation of all items (Fail-fast before any mutation)
        foreach (var item in request.Items)
        {
            if (!employees.TryGetValue(item.EmployeeId, out var emp))
            {
                if (tx != null) await tx.RollbackAsync();
                return ApiResponse<int>.Fail($"Employee with ID '{item.EmployeeId}' was not found.");
            }

            if (item.DaysPresent < 0 || item.AbsentDays < 0 || item.LateMinutes < 0 ||
                item.OvertimeMinutes < 0 || item.OvertimeHours < 0 || item.NightShiftsCount < 0)
            {
                if (tx != null) await tx.RollbackAsync();
                return ApiResponse<int>.Fail($"Validation failed for employee {emp.FullName} ({emp.Code}): Attendance values cannot be negative.");
            }

            if (item.DaysPresent + item.AbsentDays > daysInMonth)
            {
                if (tx != null) await tx.RollbackAsync();
                return ApiResponse<int>.Fail($"Validation failed for employee {emp.FullName} ({emp.Code}): Days Present ({item.DaysPresent}) + Absent Days ({item.AbsentDays}) exceeds total days in month ({daysInMonth}).");
            }

            if (existingSummaries.TryGetValue(item.EmployeeId, out var existing))
            {
                if (!string.IsNullOrEmpty(item.RowVersion) && existing.RowVersion != null)
                {
                    var existingBase64 = Convert.ToBase64String(existing.RowVersion);
                    if (existingBase64 != item.RowVersion)
                    {
                        if (tx != null) await tx.RollbackAsync();
                        return ApiResponse<int>.Fail("This row was changed by someone else. Please refresh and try again.");
                    }
                }
            }
        }

        // Phase 2: Mutation and audit logging
        var now = DateTime.UtcNow;
        var count = 0;

        foreach (var item in request.Items)
        {
            var emp = employees[item.EmployeeId];
            var reason = !string.IsNullOrWhiteSpace(item.OverrideReason) 
                ? item.OverrideReason 
                : (!string.IsNullOrWhiteSpace(request.OverrideReason) ? request.OverrideReason : "Manual monthly adjustment");

            var activeContract = emp.Contracts.FirstOrDefault(c => c.IsActive);
            var defaultNightMins = activeContract?.NightShiftMinutes ?? 840;
            var nightMins = item.NightShiftMinutes ?? (item.NightShiftsCount * defaultNightMins);

            var otMinutes = item.OvertimeMinutes;
            var otHours = item.OvertimeHours;

            if (otMinutes > 0 && otHours == 0m)
                otHours = Math.Round((decimal)otMinutes / 60m, 2);
            else if (otHours > 0m && otMinutes == 0)
                otMinutes = (int)Math.Round(otHours * 60m);

            if (existingSummaries.TryGetValue(item.EmployeeId, out var existing))
            {

                // If first manual override, snapshot original biometric values
                if (string.IsNullOrEmpty(existing.OriginalBiometricValues))
                {
                    var originalDict = new Dictionary<string, object>
                    {
                        ["DaysPresent"] = existing.DaysPresent,
                        ["AbsentDays"] = existing.AbsentDays,
                        ["LateMinutes"] = existing.LateMinutes,
                        ["UnauthorizedAbsenceMinutes"] = existing.UnauthorizedAbsenceMinutes,
                        ["OvertimeHours"] = existing.OvertimeHours,
                        ["OvertimeMinutes"] = existing.OvertimeMinutes,
                        ["NightShiftsCount"] = existing.NightShiftsCount,
                        ["NightShiftMinutes"] = existing.NightShiftMinutes,
                        ["PendingExceptionsCount"] = existing.PendingExceptionsCount,
                        ["PendingOvertimeMinutes"] = existing.PendingOvertimeMinutes
                    };
                    existing.OriginalBiometricValues = JsonSerializer.Serialize(originalDict);
                }

                var currentFields = existing.GetOverriddenFieldsSet();
                var newFields = item.OverriddenFields != null && item.OverriddenFields.Count > 0
                    ? new HashSet<string>(item.OverriddenFields)
                    : new HashSet<string>();

                // Detect modified fields
                if (existing.DaysPresent != item.DaysPresent)
                {
                    newFields.Add(nameof(existing.DaysPresent));
                    _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
                    {
                        Id = Guid.NewGuid(),
                        SummaryId = existing.Id,
                        Action = "OVERRIDE",
                        Field = nameof(existing.DaysPresent),
                        OldValue = existing.DaysPresent.ToString(),
                        NewValue = item.DaysPresent.ToString(),
                        UserId = userId,
                        Reason = reason,
                        Timestamp = now
                    });
                }

                if (existing.AbsentDays != item.AbsentDays)
                {
                    newFields.Add(nameof(existing.AbsentDays));
                    _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
                    {
                        Id = Guid.NewGuid(),
                        SummaryId = existing.Id,
                        Action = "OVERRIDE",
                        Field = nameof(existing.AbsentDays),
                        OldValue = existing.AbsentDays.ToString(),
                        NewValue = item.AbsentDays.ToString(),
                        UserId = userId,
                        Reason = reason,
                        Timestamp = now
                    });
                }

                if (existing.LateMinutes != item.LateMinutes)
                {
                    newFields.Add(nameof(existing.LateMinutes));
                    _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
                    {
                        Id = Guid.NewGuid(),
                        SummaryId = existing.Id,
                        Action = "OVERRIDE",
                        Field = nameof(existing.LateMinutes),
                        OldValue = existing.LateMinutes.ToString(),
                        NewValue = item.LateMinutes.ToString(),
                        UserId = userId,
                        Reason = reason,
                        Timestamp = now
                    });
                }

                if (item.UnauthorizedAbsenceMinutes.HasValue && item.UnauthorizedAbsenceMinutes.Value >= 0 &&
                    existing.UnauthorizedAbsenceMinutes != item.UnauthorizedAbsenceMinutes.Value)
                {
                    newFields.Add(nameof(existing.UnauthorizedAbsenceMinutes));
                    _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
                    {
                        Id = Guid.NewGuid(),
                        SummaryId = existing.Id,
                        Action = "OVERRIDE",
                        Field = nameof(existing.UnauthorizedAbsenceMinutes),
                        OldValue = existing.UnauthorizedAbsenceMinutes.ToString(),
                        NewValue = item.UnauthorizedAbsenceMinutes.Value.ToString(),
                        UserId = userId,
                        Reason = reason,
                        Timestamp = now
                    });
                }

                if (existing.OvertimeHours != otHours || existing.OvertimeMinutes != otMinutes)
                {
                    newFields.Add(nameof(existing.OvertimeHours));
                    newFields.Add(nameof(existing.OvertimeMinutes));
                    _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
                    {
                        Id = Guid.NewGuid(),
                        SummaryId = existing.Id,
                        Action = "OVERRIDE",
                        Field = nameof(existing.OvertimeHours),
                        OldValue = $"{existing.OvertimeHours}h ({existing.OvertimeMinutes}m)",
                        NewValue = $"{otHours}h ({otMinutes}m)",
                        UserId = userId,
                        Reason = reason,
                        Timestamp = now
                    });
                }

                if (existing.NightShiftsCount != item.NightShiftsCount)
                {
                    newFields.Add(nameof(existing.NightShiftsCount));
                    _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
                    {
                        Id = Guid.NewGuid(),
                        SummaryId = existing.Id,
                        Action = "OVERRIDE",
                        Field = nameof(existing.NightShiftsCount),
                        OldValue = existing.NightShiftsCount.ToString(),
                        NewValue = item.NightShiftsCount.ToString(),
                        UserId = userId,
                        Reason = reason,
                        Timestamp = now
                    });
                }

                if (existing.NightShiftMinutes != nightMins)
                {
                    newFields.Add(nameof(existing.NightShiftMinutes));
                    _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
                    {
                        Id = Guid.NewGuid(),
                        SummaryId = existing.Id,
                        Action = "OVERRIDE",
                        Field = nameof(existing.NightShiftMinutes),
                        OldValue = existing.NightShiftMinutes.ToString(),
                        NewValue = nightMins.ToString(),
                        UserId = userId,
                        Reason = reason,
                        Timestamp = now
                    });
                }

                foreach (var f in newFields) currentFields.Add(f);

                if (currentFields.Count > 0)
                {
                    existing.IsManualOverride = true;
                    existing.SetOverriddenFieldsSet(currentFields);
                    existing.OverrideReason = reason;
                    existing.OverriddenBy = userId;
                    existing.OverriddenAt = now;
                }

                var effectiveDaysPresent = item.DaysPresent;
                if (activeContract?.PayType == PayType.Monthly && item.AbsentDays > 0)
                {
                    if (effectiveDaysPresent + item.AbsentDays > scheduledWorkdays)
                    {
                        effectiveDaysPresent = Math.Max(0m, scheduledWorkdays - item.AbsentDays);
                    }
                }

                existing.DaysPresent = effectiveDaysPresent;
                existing.AbsentDays = item.AbsentDays;
                existing.WeeklyOffDays = monthWeeklyOffs;
                existing.HolidayDays = monthHolidays;
                existing.TotalCalendarDays = daysInMonth;
                existing.TotalPayableDays = activeContract?.PayType == PayType.DailyWage
                    ? effectiveDaysPresent
                    : Math.Max(0m, (decimal)(daysInMonth - item.AbsentDays));
                existing.LateMinutes = item.LateMinutes;
                if (item.UnauthorizedAbsenceMinutes.HasValue && item.UnauthorizedAbsenceMinutes.Value >= 0)
                    existing.UnauthorizedAbsenceMinutes = item.UnauthorizedAbsenceMinutes.Value;
                if (item.AuthorizedPaidAbsenceMinutes.HasValue && item.AuthorizedPaidAbsenceMinutes.Value >= 0)
                    existing.AuthorizedPaidAbsenceMinutes = item.AuthorizedPaidAbsenceMinutes.Value;
                if (item.TotalPayableMinutes.HasValue && item.TotalPayableMinutes.Value >= 0)
                    existing.TotalPayableMinutes = item.TotalPayableMinutes.Value;
                existing.OvertimeHours = otHours;
                existing.OvertimeMinutes = otMinutes;
                existing.NightShiftsCount = item.NightShiftsCount;
                existing.NightShiftMinutes = nightMins;
                existing.UpdatedAt = now;
                existing.UpdatedBy = userId;
            }
            else
            {
                var effectiveDaysPresent = item.DaysPresent;
                if (activeContract?.PayType == PayType.Monthly && item.AbsentDays > 0)
                {
                    if (effectiveDaysPresent + item.AbsentDays > scheduledWorkdays)
                    {
                        effectiveDaysPresent = Math.Max(0m, scheduledWorkdays - item.AbsentDays);
                    }
                }

                var newSummary = new AttendanceSummary
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = item.EmployeeId,
                    MonthYear = request.MonthYear,
                    DaysPresent = effectiveDaysPresent,
                    AbsentDays = item.AbsentDays,
                    WeeklyOffDays = monthWeeklyOffs,
                    HolidayDays = monthHolidays,
                    TotalCalendarDays = daysInMonth,
                    TotalPayableDays = activeContract?.PayType == PayType.DailyWage
                        ? effectiveDaysPresent
                        : Math.Max(0m, (decimal)(daysInMonth - item.AbsentDays)),
                    LateMinutes = item.LateMinutes,
                    UnauthorizedAbsenceMinutes = Math.Max(0, item.UnauthorizedAbsenceMinutes ?? 0),
                    AuthorizedPaidAbsenceMinutes = Math.Max(0, item.AuthorizedPaidAbsenceMinutes ?? 0),
                    TotalPayableMinutes = Math.Max(0, item.TotalPayableMinutes ?? 0),
                    OvertimeHours = otHours,
                    OvertimeMinutes = otMinutes,
                    NightShiftsCount = item.NightShiftsCount,
                    NightShiftMinutes = nightMins,
                    IsManualOverride = true,
                    OverrideReason = reason,
                    OverriddenBy = userId,
                    OverriddenAt = now,
                    CreatedAt = now,
                    CreatedBy = userId
                };

                var fields = new HashSet<string>
                {
                    nameof(newSummary.DaysPresent),
                    nameof(newSummary.AbsentDays),
                    nameof(newSummary.LateMinutes),
                    nameof(newSummary.OvertimeHours),
                    nameof(newSummary.OvertimeMinutes),
                    nameof(newSummary.NightShiftsCount)
                };
                newSummary.SetOverriddenFieldsSet(fields);

                _context.AttendanceSummaries.Add(newSummary);

                _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
                {
                    Id = Guid.NewGuid(),
                    SummaryId = newSummary.Id,
                    Action = "OVERRIDE",
                    Field = "All",
                    OldValue = null,
                    NewValue = $"Present: {item.DaysPresent}, Absent: {item.AbsentDays}",
                    UserId = userId,
                    Reason = reason,
                    Timestamp = now
                });
            }
            count++;
        }

        try
        {
            await _context.SaveChangesAsync();
            if (tx != null) await tx.CommitAsync();
            return ApiResponse<int>.Ok(count, $"{count} attendance records saved successfully.");
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx != null) await tx.RollbackAsync();
            return ApiResponse<int>.Fail("This row was changed by someone else. Please refresh and try again.");
        }
    }

    public async Task<ApiResponse<AttendanceSummaryResponse>> RevertBiometricAsync(
        Guid summaryId,
        RevertBiometricRequest request,
        string userId,
        CancellationToken ct = default)
    {
        using var tx = _context.Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory" ? null : await _context.Database.BeginTransactionAsync(ct);

        var summary = await _context.AttendanceSummaries
            .FirstOrDefaultAsync(s => s.Id == summaryId, ct);

        if (summary == null)
            return ApiResponse<AttendanceSummaryResponse>.Fail("Attendance summary not found.");

        var isLocked = await _context.PayrollRuns
            .AnyAsync(r => r.MonthYear == summary.MonthYear &&
                          (r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid), ct);
        if (isLocked)
            return ApiResponse<AttendanceSummaryResponse>.Fail($"Attendance for month {summary.MonthYear} is locked because payroll is approved or paid. Reverting is not allowed.");

        if (!string.IsNullOrEmpty(request.RowVersion) && summary.RowVersion != null)
        {
            if (Convert.ToBase64String(summary.RowVersion) != request.RowVersion)
            {
                return ApiResponse<AttendanceSummaryResponse>.Fail("This row was changed by someone else. Please refresh and try again.");
            }
        }

        if (string.IsNullOrEmpty(summary.LatestBiometricValues))
        {
            return ApiResponse<AttendanceSummaryResponse>.Fail("No biometric snapshot available to revert to.");
        }

        using var doc = JsonDocument.Parse(summary.LatestBiometricValues);
        var root = doc.RootElement;

        var currentFields = summary.GetOverriddenFieldsSet();
        var fieldsToRevert = (request.Fields != null && request.Fields.Count > 0)
            ? request.Fields
            : currentFields.ToList();

        var now = DateTime.UtcNow;

        foreach (var f in fieldsToRevert)
        {
            var fieldName = f.Trim();
            if (string.Equals(fieldName, nameof(summary.DaysPresent), StringComparison.OrdinalIgnoreCase))
            {
                if (root.TryGetProperty("DaysPresent", out var prop))
                {
                    var oldVal = summary.DaysPresent.ToString();
                    summary.DaysPresent = prop.GetDecimal();
                    currentFields.Remove(nameof(summary.DaysPresent));
                    currentFields.Remove("DaysPresent");
                    _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
                    {
                        Id = Guid.NewGuid(),
                        SummaryId = summary.Id,
                        Action = "REVERT",
                        Field = nameof(summary.DaysPresent),
                        OldValue = oldVal,
                        NewValue = summary.DaysPresent.ToString(),
                        UserId = userId,
                        Reason = "Reverted to latest biometric calculation",
                        Timestamp = now
                    });
                }
            }
            else if (string.Equals(fieldName, nameof(summary.AbsentDays), StringComparison.OrdinalIgnoreCase))
            {
                if (root.TryGetProperty("AbsentDays", out var prop))
                {
                    var oldVal = summary.AbsentDays.ToString();
                    summary.AbsentDays = prop.GetDecimal();
                    currentFields.Remove(nameof(summary.AbsentDays));
                    currentFields.Remove("AbsentDays");
                    _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
                    {
                        Id = Guid.NewGuid(),
                        SummaryId = summary.Id,
                        Action = "REVERT",
                        Field = nameof(summary.AbsentDays),
                        OldValue = oldVal,
                        NewValue = summary.AbsentDays.ToString(),
                        UserId = userId,
                        Reason = "Reverted to latest biometric calculation",
                        Timestamp = now
                    });
                }
            }
            else if (string.Equals(fieldName, nameof(summary.LateMinutes), StringComparison.OrdinalIgnoreCase))
            {
                if (root.TryGetProperty("LateMinutes", out var prop))
                {
                    var oldVal = summary.LateMinutes.ToString();
                    summary.LateMinutes = prop.GetInt32();
                    currentFields.Remove(nameof(summary.LateMinutes));
                    currentFields.Remove("LateMinutes");
                    _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
                    {
                        Id = Guid.NewGuid(),
                        SummaryId = summary.Id,
                        Action = "REVERT",
                        Field = nameof(summary.LateMinutes),
                        OldValue = oldVal,
                        NewValue = summary.LateMinutes.ToString(),
                        UserId = userId,
                        Reason = "Reverted to latest biometric calculation",
                        Timestamp = now
                    });
                }
            }
            else if (string.Equals(fieldName, nameof(summary.UnauthorizedAbsenceMinutes), StringComparison.OrdinalIgnoreCase))
            {
                if (root.TryGetProperty("UnauthorizedAbsenceMinutes", out var prop))
                {
                    var oldVal = summary.UnauthorizedAbsenceMinutes.ToString();
                    summary.UnauthorizedAbsenceMinutes = prop.GetInt32();
                    currentFields.Remove(nameof(summary.UnauthorizedAbsenceMinutes));
                    currentFields.Remove("UnauthorizedAbsenceMinutes");
                    _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
                    {
                        Id = Guid.NewGuid(),
                        SummaryId = summary.Id,
                        Action = "REVERT",
                        Field = nameof(summary.UnauthorizedAbsenceMinutes),
                        OldValue = oldVal,
                        NewValue = summary.UnauthorizedAbsenceMinutes.ToString(),
                        UserId = userId,
                        Reason = "Reverted to latest biometric calculation",
                        Timestamp = now
                    });
                }
            }
            else if (string.Equals(fieldName, nameof(summary.OvertimeHours), StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(fieldName, nameof(summary.OvertimeMinutes), StringComparison.OrdinalIgnoreCase))
            {
                decimal otH = 0m;
                int otM = 0;
                if (root.TryGetProperty("OvertimeHours", out var propH)) otH = propH.GetDecimal();
                if (root.TryGetProperty("OvertimeMinutes", out var propM)) otM = propM.GetInt32();

                var oldVal = $"{summary.OvertimeHours}h ({summary.OvertimeMinutes}m)";
                summary.OvertimeHours = otH;
                summary.OvertimeMinutes = otM;
                currentFields.Remove(nameof(summary.OvertimeHours));
                currentFields.Remove("OvertimeHours");
                currentFields.Remove(nameof(summary.OvertimeMinutes));
                currentFields.Remove("OvertimeMinutes");

                _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
                {
                    Id = Guid.NewGuid(),
                    SummaryId = summary.Id,
                    Action = "REVERT",
                    Field = nameof(summary.OvertimeHours),
                    OldValue = oldVal,
                    NewValue = $"{summary.OvertimeHours}h ({summary.OvertimeMinutes}m)",
                    UserId = userId,
                    Reason = "Reverted to latest biometric calculation",
                    Timestamp = now
                });
            }
            else if (string.Equals(fieldName, nameof(summary.NightShiftsCount), StringComparison.OrdinalIgnoreCase))
            {
                if (root.TryGetProperty("NightShiftsCount", out var prop))
                {
                    var oldVal = summary.NightShiftsCount.ToString();
                    summary.NightShiftsCount = prop.GetInt32();
                    currentFields.Remove(nameof(summary.NightShiftsCount));
                    currentFields.Remove("NightShiftsCount");
                    _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
                    {
                        Id = Guid.NewGuid(),
                        SummaryId = summary.Id,
                        Action = "REVERT",
                        Field = nameof(summary.NightShiftsCount),
                        OldValue = oldVal,
                        NewValue = summary.NightShiftsCount.ToString(),
                        UserId = userId,
                        Reason = "Reverted to latest biometric calculation",
                        Timestamp = now
                    });
                }
            }
            else if (string.Equals(fieldName, nameof(summary.NightShiftMinutes), StringComparison.OrdinalIgnoreCase))
            {
                if (root.TryGetProperty("NightShiftMinutes", out var prop))
                {
                    var oldVal = summary.NightShiftMinutes.ToString();
                    summary.NightShiftMinutes = prop.GetInt32();
                    currentFields.Remove(nameof(summary.NightShiftMinutes));
                    currentFields.Remove("NightShiftMinutes");
                    _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
                    {
                        Id = Guid.NewGuid(),
                        SummaryId = summary.Id,
                        Action = "REVERT",
                        Field = nameof(summary.NightShiftMinutes),
                        OldValue = oldVal,
                        NewValue = summary.NightShiftMinutes.ToString(),
                        UserId = userId,
                        Reason = "Reverted to latest biometric calculation",
                        Timestamp = now
                    });
                }
            }
        }

        summary.SetOverriddenFieldsSet(currentFields);
        if (currentFields.Count == 0)
        {
            summary.IsManualOverride = false;
            summary.OverrideReason = null;
            summary.OverriddenBy = null;
            summary.OverriddenAt = null;
        }

        summary.UpdatedAt = now;
        summary.UpdatedBy = userId;

        try
        {
            await _context.SaveChangesAsync(ct);
            if (tx != null) await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx != null) await tx.RollbackAsync(ct);
            return ApiResponse<AttendanceSummaryResponse>.Fail("This row was changed by someone else. Please refresh and try again.");
        }

        var employee = await _context.Employees
            .Include(x => x.Department)
            .Include(x => x.Contracts.Where(c => c.IsActive))
            .FirstAsync(x => x.Id == summary.EmployeeId, ct);
        var activeContract = employee.Contracts.FirstOrDefault(c => c.IsActive);

        return ApiResponse<AttendanceSummaryResponse>.Ok(
            summary.ToResponse(employee, activeContract),
            "Attendance field(s) reverted to biometric values successfully.");
    }

    public async Task<ApiResponse<bool>> ForceRecalculateAsync(
        ForceRecalculateRequest request,
        string userId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.MonthYear))
            return ApiResponse<bool>.Fail("MonthYear is required (format: YYYY-MM).");

        if (request.ConfirmationText != "CONFIRM")
            return ApiResponse<bool>.Fail("Force recalculate requires typing 'CONFIRM'.");

        if (string.IsNullOrWhiteSpace(request.Reason))
            return ApiResponse<bool>.Fail("A reason is required to force recalculate and discard manual overrides.");

        using var tx = _context.Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory" ? null : await _context.Database.BeginTransactionAsync(ct);

        var isLocked = await _context.PayrollRuns
            .AnyAsync(r => r.MonthYear == request.MonthYear &&
                          (r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid), ct);
        if (isLocked)
            return ApiResponse<bool>.Fail($"Attendance for month {request.MonthYear} is locked because payroll is approved or paid. Force recalculation is not allowed.");

        var overriddenSummaries = await _context.AttendanceSummaries
            .Where(s => s.MonthYear == request.MonthYear && s.IsManualOverride)
            .ToListAsync(ct);

        var now = DateTime.UtcNow;

        foreach (var s in overriddenSummaries)
        {
            _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
            {
                Id = Guid.NewGuid(),
                SummaryId = s.Id,
                Action = "FORCE_RECALCULATE",
                Field = "All",
                OldValue = $"Overridden: {s.OverriddenFields}",
                NewValue = "Reverted to biometric calculation",
                UserId = userId,
                Reason = request.Reason,
                Timestamp = now
            });

            s.IsManualOverride = false;
            s.SetOverriddenFieldsSet(new HashSet<string>());
            s.OverrideReason = null;
            s.OverriddenBy = null;
            s.OverriddenAt = null;
            s.UpdatedAt = now;
            s.UpdatedBy = userId;
        }

        await _context.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        if (_biometricAttendanceService != null)
        {
            await _biometricAttendanceService.RecalculateAttendanceAsync(request.MonthYear, null, userId, ct);
        }

        return ApiResponse<bool>.Ok(true, $"Successfully discarded overrides for {overriddenSummaries.Count} employees and recalculated attendance.");
    }

    public async Task<ApiResponse<DailyAttendanceResponse>> CreateOrUpdateManualDailyAttendanceAsync(
        ManualDailyAttendanceRequest request,
        string userId,
        CancellationToken ct = default)
    {
        var monthYear = request.Date.ToString("yyyy-MM");

        using var tx = _context.Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory" ? null : await _context.Database.BeginTransactionAsync(ct);

        var isLocked = await _context.PayrollRuns
            .AnyAsync(r => r.MonthYear == monthYear &&
                          (r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid), ct);
        if (isLocked)
            return ApiResponse<DailyAttendanceResponse>.Fail($"Attendance for month {monthYear} is locked because payroll is approved or paid. Daily corrections are not allowed.");

        var employee = await _context.Employees
            .Include(e => e.Department)
            .Include(e => e.ShiftDefinition)
            .FirstOrDefaultAsync(e => e.Id == request.EmployeeId, ct);

        if (employee == null)
            return ApiResponse<DailyAttendanceResponse>.Fail($"Employee with ID '{request.EmployeeId}' was not found.");

        var daily = await _context.DailyAttendances
            .FirstOrDefaultAsync(d => d.EmployeeId == request.EmployeeId && d.Date == request.Date, ct);

        var now = DateTime.UtcNow;
        var punchIn = request.FirstPunchIn ?? new TimeOnly(8, 0);
        var punchOut = request.LastPunchOut ?? new TimeOnly(17, 0);

        var workedMins = (int)(punchOut - punchIn).TotalMinutes;
        if (workedMins < 0) workedMins += 1440;

        int lateMins = 0;
        if (employee.ShiftDefinition != null && punchIn > employee.ShiftDefinition.ShiftStart)
        {
            lateMins = (int)(punchIn - employee.ShiftDefinition.ShiftStart).TotalMinutes;
        }

        if (daily == null)
        {
            daily = new DailyAttendance
            {
                Id = Guid.NewGuid(),
                EmployeeId = request.EmployeeId,
                Date = request.Date,
                FirstPunchIn = punchIn,
                LastPunchOut = punchOut,
                TotalPunches = 2,
                LateMinutes = lateMins,
                EarlyLeaveMinutes = 0,
                WorkedMinutes = workedMins,
                PaidBreakMinutes = request.PaidBreakMinutes,
                UnauthorizedAbsenceMinutes = request.UnauthorizedAbsenceMinutes,
                AuthorizedPaidAbsenceMinutes = request.AuthorizedPaidAbsenceMinutes,
                PayableMinutes = request.PayableMinutes ?? Math.Max(0, workedMins + request.PaidBreakMinutes + request.AuthorizedPaidAbsenceMinutes),
                OvertimeMinutes = 0,
                HasManualTimelineOverride = true,
                IsNightShift = false,
                IsAbsent = false,
                IsWeekend = false,
                IsHoliday = false,
                HasException = false,
                IsSinglePunchMissing = false,
                ExceptionType = null,
                IsBaseWageApproved = true,
                IsOvertimeApproved = false,
                IsResolved = true,
                ResolvedBy = userId,
                ResolvedAt = now,
                ResolutionNotes = request.ResolutionNotes ?? "Manual daily attendance correction by HR",
                Source = "MANUAL",
                CreatedAt = now,
                CreatedBy = userId
            };
            _context.DailyAttendances.Add(daily);
        }
        else
        {
            daily.FirstPunchIn = punchIn;
            daily.LastPunchOut = punchOut;
            daily.TotalPunches = (daily.FirstPunchIn.HasValue ? 1 : 0) + (daily.LastPunchOut.HasValue ? 1 : 0);
            daily.WorkedMinutes = workedMins;
            daily.LateMinutes = lateMins;
            daily.PaidBreakMinutes = request.PaidBreakMinutes;
            daily.UnauthorizedAbsenceMinutes = request.UnauthorizedAbsenceMinutes;
            daily.AuthorizedPaidAbsenceMinutes = request.AuthorizedPaidAbsenceMinutes;
            daily.PayableMinutes = request.PayableMinutes ?? Math.Max(0, workedMins + request.PaidBreakMinutes + request.AuthorizedPaidAbsenceMinutes);
            daily.HasManualTimelineOverride = true;
            daily.IsAbsent = false;
            daily.HasException = false;
            daily.IsSinglePunchMissing = false;
            daily.ExceptionType = null;
            daily.IsBaseWageApproved = true;
            daily.IsResolved = true;
            daily.ResolvedBy = userId;
            daily.ResolvedAt = now;
            daily.ResolutionNotes = request.ResolutionNotes ?? "Manual daily attendance correction by HR";
            daily.Source = "MANUAL";
            daily.UpdatedAt = now;
            daily.UpdatedBy = userId;
        }

        await _context.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        // Every daily correction triggers monthly synchronization through the same single sync code path
        if (_biometricAttendanceService != null)
        {
            await _biometricAttendanceService.SyncToMonthlySummaryAsync(monthYear, userId);
        }

        var response = new DailyAttendanceResponse
        {
            Id = daily.Id,
            EmployeeId = daily.EmployeeId,
            EmployeeCode = employee.Code,
            EmployeeName = employee.FullName,
            DepartmentName = employee.Department?.Name,
            ShiftName = employee.ShiftDefinition?.Name,
            Date = daily.Date,
            FirstPunchIn = daily.FirstPunchIn,
            LastPunchOut = daily.LastPunchOut,
            TotalPunches = daily.TotalPunches,
            LateMinutes = daily.LateMinutes,
            EarlyLeaveMinutes = daily.EarlyLeaveMinutes,
            WorkedMinutes = daily.WorkedMinutes,
            PaidBreakMinutes = daily.PaidBreakMinutes,
            UnauthorizedAbsenceMinutes = daily.UnauthorizedAbsenceMinutes,
            AuthorizedPaidAbsenceMinutes = daily.AuthorizedPaidAbsenceMinutes,
            PayableMinutes = daily.PayableMinutes,
            OvertimeMinutes = daily.OvertimeMinutes,
            HasManualTimelineOverride = daily.HasManualTimelineOverride,
            TimelinePunches = AttendanceTimelineEvaluator.DeserializeTimeline(daily.PunchTimelineJson),
            MidShiftIntervals = AttendanceTimelineEvaluator.DeserializeIntervals(daily.MidShiftIntervalsJson),
            IsNightShift = daily.IsNightShift,
            IsAbsent = daily.IsAbsent,
            IsWeekend = daily.IsWeekend,
            IsHoliday = daily.IsHoliday,
            HasException = daily.HasException,
            IsSinglePunchMissing = daily.IsSinglePunchMissing,
            ExceptionType = daily.ExceptionType,
            IsExcusedPostNightRest = daily.IsExcusedPostNightRest,
            ShiftPayMultiplier = daily.ShiftPayMultiplier,
            IsBaseWageApproved = daily.IsBaseWageApproved,
            IsOvertimeApproved = daily.IsOvertimeApproved,
            PendingOvertimeMinutes = daily.PendingOvertimeMinutes,
            PendingPayMultiplier = daily.PendingPayMultiplier,
            IsResolved = daily.IsResolved,
            ResolvedBy = daily.ResolvedBy,
            ResolvedAt = daily.ResolvedAt,
            ResolutionNotes = daily.ResolutionNotes,
            Source = daily.Source
        };

        return ApiResponse<DailyAttendanceResponse>.Ok(response, "Daily attendance marked successfully.");
    }

    public async Task<ApiResponse<ReconcileCalendarResponse>> ReconcileCalendarAsync(
        ReconcileCalendarRequest request,
        string userId,
        CancellationToken ct = default)
    {
        if (request.EmployeeId == Guid.Empty)
            return ApiResponse<ReconcileCalendarResponse>.Fail("Valid employee ID is required.");

        if (string.IsNullOrWhiteSpace(request.MonthYear) || request.MonthYear.Length != 7 || !request.MonthYear.Contains('-'))
            return ApiResponse<ReconcileCalendarResponse>.Fail("Invalid MonthYear format. Expected YYYY-MM.");

        var parts = request.MonthYear.Split('-');
        if (!int.TryParse(parts[0], out var year) || !int.TryParse(parts[1], out var month) || month < 1 || month > 12)
            return ApiResponse<ReconcileCalendarResponse>.Fail("Invalid MonthYear numbers.");

        // Check payroll lock
        var isLocked = await _context.PayrollRuns
            .AnyAsync(r => r.MonthYear == request.MonthYear &&
                          (r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid), ct);
        if (isLocked)
        {
            return ApiResponse<ReconcileCalendarResponse>.Fail(
                $"Attendance for month {request.MonthYear} is locked because payroll is approved or paid. Manual changes are not allowed.");
        }

        var employee = await _context.Employees
            .Include(e => e.ShiftDefinition)
            .Include(e => e.Department)
            .Include(e => e.Contracts.Where(c => c.IsActive))
            .FirstOrDefaultAsync(e => e.Id == request.EmployeeId, ct);

        if (employee == null)
            return ApiResponse<ReconcileCalendarResponse>.Fail($"Employee with ID '{request.EmployeeId}' was not found.");

        var summary = await _context.AttendanceSummaries
            .FirstOrDefaultAsync(s => s.EmployeeId == request.EmployeeId && s.MonthYear == request.MonthYear, ct);

        if (summary == null)
            return ApiResponse<ReconcileCalendarResponse>.Fail($"Attendance summary for {request.MonthYear} was not found.");

        var activeContract = employee.Contracts.FirstOrDefault(c => c.IsActive);
        var daysInMonth = DateTime.DaysInMonth(year, month);
        var startDate = new DateOnly(year, month, 1);
        var endDate = new DateOnly(year, month, daysInMonth);

        // Fetch company holidays
        var holidays = await _context.CompanyCalendarHolidays
            .AsNoTracking()
            .Where(h => (h.Date >= startDate && h.Date <= endDate) || (h.IsRecurringYearly && h.Date.Month == month))
            .ToListAsync(ct);
        var holidayDates = holidays
            .Select(h => h.IsRecurringYearly ? new DateOnly(year, h.Date.Month, h.Date.Day) : h.Date)
            .ToHashSet();

        int scheduledWorkdays = 0;
        int weeklyOffDays = 0;
        int holidayDays = 0;
        for (var day = 1; day <= daysInMonth; day++)
        {
            var date = new DateOnly(year, month, day);
            var isSunday = date.DayOfWeek == DayOfWeek.Sunday;
            var isHoliday = holidayDates.Contains(date);
            if (isHoliday) holidayDays++;
            else if (isSunday) weeklyOffDays++;
            else scheduledWorkdays++;
        }

        var targetDaysPresent = (int)Math.Round(summary.DaysPresent);

        // Standard SAP HCM 4-Bucket Reconciliation:
        // If contract is Monthly salaried, and summary has AbsentDays > 0:
        // If DaysPresent + AbsentDays > scheduledWorkdays (e.g. 24 + 6 = 30 > 24), the admin entered "Payable Days" (24)
        // instead of physical attended workdays (18). The target physical workdays to mark is (scheduledWorkdays - AbsentDays).
        if (activeContract?.PayType == PayType.Monthly && summary.AbsentDays > 0)
        {
            if (targetDaysPresent + (int)Math.Round(summary.AbsentDays) > scheduledWorkdays)
            {
                targetDaysPresent = Math.Max(0, scheduledWorkdays - (int)Math.Round(summary.AbsentDays));
            }
        }

        if (targetDaysPresent <= 0 && summary.AbsentDays > 0 && scheduledWorkdays > (int)Math.Round(summary.AbsentDays))
        {
            targetDaysPresent = scheduledWorkdays - (int)Math.Round(summary.AbsentDays);
        }

        if (targetDaysPresent <= 0)
        {
            return ApiResponse<ReconcileCalendarResponse>.Fail("Target days present is 0; no working days to populate.");
        }

        // Fetch existing daily attendances
        var existingDailies = await _context.DailyAttendances
            .Where(d => d.EmployeeId == request.EmployeeId && d.Date >= startDate && d.Date <= endDate)
            .ToDictionaryAsync(d => d.Date, ct);

        // Fetch any specific shift roster assignments for this employee in this month
        var rosterAssignments = await _context.ShiftRosterAssignments
            .AsNoTracking()
            .Where(r => r.EmployeeId == request.EmployeeId && r.Date >= startDate && r.Date <= endDate)
            .ToDictionaryAsync(r => r.Date, ct);

        // Default shift timings from employee's assigned shift definition or standard 08:00 - 18:00
        var defaultStart = employee.ShiftDefinition?.ShiftStart ?? new TimeOnly(8, 0);
        var defaultEnd = employee.ShiftDefinition?.ShiftEnd ?? new TimeOnly(18, 0);
        var defaultDuration = employee.ShiftDefinition?.ShiftDurationMinutes ?? 600;

        using var tx = _context.Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory" 
            ? null 
            : await _context.Database.BeginTransactionAsync(ct);

        var now = DateTime.UtcNow;
        var populatedCount = 0;
        var currentPresentCount = 0;

        // Pass 1: Count already present days (genuine punches or previously approved days)
        for (var day = 1; day <= daysInMonth; day++)
        {
            var date = new DateOnly(year, month, day);
            if (existingDailies.TryGetValue(date, out var d))
            {
                bool isPresent = d.WorkedMinutes > 0 || (d.IsResolved && d.IsBaseWageApproved) || (d.TotalPunches > 0 && !d.IsAbsent);
                if (isPresent)
                {
                    currentPresentCount++;
                }
            }
        }

        // Pass 2: Reconcile daily calendar to match targetDaysPresent
        var reasonNote = request.Notes?.Trim();
        if (string.IsNullOrEmpty(reasonNote))
        {
            reasonNote = $"Reconciled from monthly administrative override ({targetDaysPresent} Present / {summary.AbsentDays} Absent)";
        }

        if (currentPresentCount > targetDaysPresent)
        {
            // Pass 2 (Downwards / Trimming): Excess present days exist.
            // Safely trim manually generated records back to absent (from latest to earliest in the month).
            // NEVER overwrite genuine device punches (Source != "MANUAL").
            for (var day = daysInMonth; day >= 1 && currentPresentCount > targetDaysPresent; day--)
            {
                var date = new DateOnly(year, month, day);
                if (existingDailies.TryGetValue(date, out var daily))
                {
                    // Only trim manual records that were previously marked present
                    if (daily.Source == "MANUAL" && (!daily.IsAbsent && (daily.WorkedMinutes > 0 || daily.IsBaseWageApproved)))
                    {
                        daily.FirstPunchIn = null;
                        daily.LastPunchOut = null;
                        daily.TotalPunches = 0;
                        daily.WorkedMinutes = 0;
                        daily.LateMinutes = 0;
                        daily.EarlyLeaveMinutes = 0;
                        daily.OvertimeMinutes = 0;
                        daily.IsAbsent = true;
                        daily.IsBaseWageApproved = false;
                        daily.IsResolved = true;
                        daily.ResolvedBy = userId;
                        daily.ResolvedAt = now;
                        daily.ResolutionNotes = $"Adjusted to Absent: reconciled to target {targetDaysPresent} physical workdays";
                        daily.UpdatedAt = now;
                        daily.UpdatedBy = userId;

                        currentPresentCount--;
                        populatedCount++;
                    }
                }
            }
        }
        else
        {
            for (var day = 1; day <= daysInMonth && currentPresentCount < targetDaysPresent; day++)
            {
                var date = new DateOnly(year, month, day);
                var isSunday = date.DayOfWeek == DayOfWeek.Sunday;
                var isHoliday = holidayDates.Contains(date);

                // Never populate Sundays or Public Holidays as regular working days
                if (isSunday || isHoliday)
                    continue;

                // Check if day had an existing record
                if (existingDailies.TryGetValue(date, out var daily))
                {
                    // If it already has genuine punches, do not overwrite
                    if (daily.TotalPunches > 0 && daily.Source != "MANUAL")
                        continue;

                    // If it's an excused post-night rest, do not overwrite
                    if (daily.IsExcusedPostNightRest)
                        continue;

                    // If already present, continue
                    if (!daily.IsAbsent && (daily.WorkedMinutes > 0 || daily.IsBaseWageApproved))
                        continue;

                    // Determine shift timing for this day (roster assignment overrides default shift)
                    var shiftStart = defaultStart;
                    var shiftEnd = defaultEnd;
                    var duration = defaultDuration;

                    if (rosterAssignments.TryGetValue(date, out var roster))
                    {
                        shiftStart = roster.ShiftStart;
                        shiftEnd = roster.ShiftEnd;
                        duration = roster.ShiftDurationMinutes;
                    }

                    // Update to Present
                    daily.FirstPunchIn = shiftStart;
                    daily.LastPunchOut = shiftEnd;
                    daily.TotalPunches = 2;
                    daily.WorkedMinutes = duration;
                    daily.LateMinutes = 0;
                    daily.EarlyLeaveMinutes = 0;
                    daily.OvertimeMinutes = 0;
                    daily.IsAbsent = false;
                    daily.IsWeekend = false;
                    daily.IsHoliday = false;
                    daily.HasException = false;
                    daily.IsSinglePunchMissing = false;
                    daily.ExceptionType = null;
                    daily.IsBaseWageApproved = true;
                    daily.IsResolved = true;
                    daily.ResolvedBy = userId;
                    daily.ResolvedAt = now;
                    daily.ResolutionNotes = reasonNote;
                    daily.Source = "MANUAL";
                    daily.UpdatedAt = now;
                    daily.UpdatedBy = userId;

                    currentPresentCount++;
                    populatedCount++;
                }
                else
                {
                    // Determine shift timing for this day
                    var shiftStart = defaultStart;
                    var shiftEnd = defaultEnd;
                    var duration = defaultDuration;

                    if (rosterAssignments.TryGetValue(date, out var roster))
                    {
                        shiftStart = roster.ShiftStart;
                        shiftEnd = roster.ShiftEnd;
                        duration = roster.ShiftDurationMinutes;
                    }

                    var newDaily = new DailyAttendance
                    {
                        Id = Guid.NewGuid(),
                        EmployeeId = request.EmployeeId,
                        Date = date,
                        FirstPunchIn = shiftStart,
                        LastPunchOut = shiftEnd,
                        TotalPunches = 2,
                        WorkedMinutes = duration,
                        LateMinutes = 0,
                        EarlyLeaveMinutes = 0,
                        OvertimeMinutes = 0,
                        IsNightShift = false,
                        IsAbsent = false,
                        IsWeekend = false,
                        IsHoliday = false,
                        HasException = false,
                        IsSinglePunchMissing = false,
                        ExceptionType = null,
                        IsBaseWageApproved = true,
                        IsOvertimeApproved = false,
                        IsResolved = true,
                        ResolvedBy = userId,
                        ResolvedAt = now,
                        ResolutionNotes = reasonNote,
                        Source = "MANUAL",
                        CreatedAt = now,
                        CreatedBy = userId
                    };

                    _context.DailyAttendances.Add(newDaily);
                    existingDailies[date] = newDaily;

                    currentPresentCount++;
                    populatedCount++;
                }
            }
        }

        // Add audit history
        _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
        {
            Id = Guid.NewGuid(),
            SummaryId = summary.Id,
            Action = "CALENDAR_RECONCILED",
            Field = "DaysPresent",
            OldValue = $"{summary.DaysPresent} (Unreconciled)",
            NewValue = $"{currentPresentCount} Days Reconciled ({populatedCount} populated)",
            UserId = userId,
            Reason = reasonNote,
            Timestamp = now
        });

        summary.DaysPresent = currentPresentCount;
        summary.WeeklyOffDays = weeklyOffDays;
        summary.HolidayDays = holidayDays;
        summary.TotalCalendarDays = daysInMonth;
        summary.TotalPayableDays = activeContract?.PayType == PayType.DailyWage
            ? currentPresentCount
            : Math.Max(0m, (decimal)(daysInMonth - summary.AbsentDays));
        summary.UpdatedAt = now;
        summary.UpdatedBy = userId;

        await _context.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        var result = new ReconcileCalendarResponse
        {
            EmployeeId = request.EmployeeId,
            MonthYear = request.MonthYear,
            PopulatedDaysCount = populatedCount,
            TargetDaysPresent = summary.DaysPresent,
            Message = $"Successfully reconciled {populatedCount} working days to match {summary.DaysPresent} present days ({summary.TotalPayableDays} total payable days)."
        };

        return ApiResponse<ReconcileCalendarResponse>.Ok(result);
    }

    public async Task<ApiResponse<List<AttendanceSummaryAuditDto>>> GetSummaryAuditHistoryAsync(
        Guid summaryId,
        CancellationToken ct = default)
    {
        var audits = await _context.AttendanceSummaryAudits
            .AsNoTracking()
            .Where(a => a.SummaryId == summaryId)
            .OrderByDescending(a => a.Timestamp)
            .Select(a => new AttendanceSummaryAuditDto
            {
                Id = a.Id,
                SummaryId = a.SummaryId,
                Action = a.Action,
                Field = a.Field,
                OldValue = a.OldValue,
                NewValue = a.NewValue,
                UserId = a.UserId,
                Reason = a.Reason,
                Timestamp = a.Timestamp
            })
            .ToListAsync(ct);

        return ApiResponse<List<AttendanceSummaryAuditDto>>.Ok(audits);
    }

    public async Task<ApiResponse<List<CompanyCalendarHolidayDto>>> GetHolidaysAsync(
        string? monthYear,
        CancellationToken ct = default)
    {
        IQueryable<CompanyCalendarHoliday> query = _context.CompanyCalendarHolidays.AsNoTracking();

        int? filterYear = null;
        if (!string.IsNullOrWhiteSpace(monthYear) && monthYear.Length == 7)
        {
            var parts = monthYear.Split('-');
            if (int.TryParse(parts[0], out var year) && int.TryParse(parts[1], out var month))
            {
                filterYear = year;
                var start = new DateOnly(year, month, 1);
                var end = start.AddMonths(1).AddDays(-1);

                query = query.Where(h => (h.Date >= start && h.Date <= end) || (h.IsRecurringYearly && h.Date.Month == month));
            }
        }

        var rawHolidays = await query
            .OrderBy(h => h.Date)
            .ToListAsync(ct);

        var holidays = rawHolidays
            .Select(h => new CompanyCalendarHolidayDto
            {
                Id = h.Id,
                Date = (h.IsRecurringYearly && filterYear.HasValue)
                    ? new DateOnly(filterYear.Value, h.Date.Month, h.Date.Day)
                    : h.Date,
                Title = h.Title,
                IsRecurringYearly = h.IsRecurringYearly,
                RestDayOfWeek = h.RestDayOfWeek,
                CreatedAt = h.CreatedAt
            })
            .OrderBy(h => h.Date)
            .ToList();

        return ApiResponse<List<CompanyCalendarHolidayDto>>.Ok(holidays);
    }

    public async Task<ApiResponse<CompanyCalendarHolidayDto>> CreateHolidayAsync(
        CreateCompanyCalendarHolidayRequest request,
        string userId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            return ApiResponse<CompanyCalendarHolidayDto>.Fail("Holiday title is required.");

        if (request.Date == default)
            return ApiResponse<CompanyCalendarHolidayDto>.Fail("A valid holiday date is required.");

        var exists = await _context.CompanyCalendarHolidays
            .AnyAsync(h => h.Date == request.Date, ct);

        if (exists)
            return ApiResponse<CompanyCalendarHolidayDto>.Fail($"A holiday already exists on {request.Date:yyyy-MM-dd}.");

        var holiday = new CompanyCalendarHoliday
        {
            Id = Guid.NewGuid(),
            Date = request.Date,
            Title = request.Title.Trim(),
            IsRecurringYearly = request.IsRecurringYearly,
            RestDayOfWeek = null,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = userId
        };

        _context.CompanyCalendarHolidays.Add(holiday);
        await _context.SaveChangesAsync(ct);

        var dto = new CompanyCalendarHolidayDto
        {
            Id = holiday.Id,
            Date = holiday.Date,
            Title = holiday.Title,
            IsRecurringYearly = holiday.IsRecurringYearly,
            RestDayOfWeek = holiday.RestDayOfWeek,
            CreatedAt = holiday.CreatedAt
        };

        return ApiResponse<CompanyCalendarHolidayDto>.Ok(dto, "Holiday created successfully.");
    }

    public async Task<ApiResponse<bool>> DeleteHolidayAsync(
        Guid id,
        string userId,
        CancellationToken ct = default)
    {
        var holiday = await _context.CompanyCalendarHolidays.FindAsync([id], ct);
        if (holiday == null)
            return ApiResponse<bool>.Fail("Holiday not found.");

        _context.CompanyCalendarHolidays.Remove(holiday);
        await _context.SaveChangesAsync(ct);

        return ApiResponse<bool>.Ok(true, "Holiday deleted successfully.");
    }
}
