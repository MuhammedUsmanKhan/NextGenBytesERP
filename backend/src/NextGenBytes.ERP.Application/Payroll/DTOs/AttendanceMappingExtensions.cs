using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Application.Payroll.DTOs;

public static class AttendanceMappingExtensions
{
    public static AttendanceSummaryResponse ToResponse(
        this AttendanceSummary summary,
        Employee employee,
        EmployeeContract? activeContract,
        int defaultWeeklyOffs = 0,
        int defaultHolidays = 0,
        int defaultTotalCalendarDays = 30)
    {
        var weeklyOffs = summary.WeeklyOffDays > 0 ? summary.WeeklyOffDays : defaultWeeklyOffs;
        var holidays = summary.HolidayDays > 0 ? summary.HolidayDays : defaultHolidays;
        var cd = summary.TotalCalendarDays > 0
            ? summary.TotalCalendarDays
            : (defaultTotalCalendarDays > 0 ? defaultTotalCalendarDays : (DateTime.TryParse($"{summary.MonthYear}-01", out var cdDate) ? DateTime.DaysInMonth(cdDate.Year, cdDate.Month) : 30));
        var payableDays = summary.TotalPayableDays > 0
            ? summary.TotalPayableDays
            : (activeContract?.PayType == PayType.DailyWage
                ? summary.DaysPresent
                : Math.Max(0m, (decimal)(cd - summary.AbsentDays)));

        return new AttendanceSummaryResponse
        {
            Id = summary.Id,
            EmployeeId = employee.Id,
            EmployeeCode = employee.Code,
            EmployeeName = employee.FullName,
            Category = employee.Category,
            DepartmentName = employee.Department?.Name,
            PayType = activeContract?.PayType ?? PayType.Monthly,
            BasicRate = activeContract?.BasicRate ?? 0m,
            DailyShiftHours = activeContract?.DailyShiftHours ?? (employee.Category == "Office Staff" ? 9m : 10m),
            DefaultNightShiftMinutes = activeContract?.NightShiftMinutes ?? 840,
            MonthYear = summary.MonthYear,
            DaysPresent = summary.DaysPresent,
            AbsentDays = summary.AbsentDays,
            WeeklyOffDays = weeklyOffs,
            HolidayDays = holidays,
            TotalPayableDays = payableDays,
            TotalCalendarDays = cd,
            LateMinutes = summary.LateMinutes,
            UnauthorizedAbsenceMinutes = summary.UnauthorizedAbsenceMinutes,
            AuthorizedPaidAbsenceMinutes = summary.AuthorizedPaidAbsenceMinutes,
            TotalPayableMinutes = summary.TotalPayableMinutes,
            OvertimeHours = summary.OvertimeHours,
            OvertimeMinutes = summary.OvertimeMinutes,
            NightShiftsCount = summary.NightShiftsCount,
            NightShiftMinutes = summary.NightShiftMinutes,
            PendingExceptionsCount = summary.PendingExceptionsCount,
            PendingOvertimeMinutes = summary.PendingOvertimeMinutes,
            OvertimeRateBreakdownJson = summary.OvertimeRateBreakdownJson,
            ApprovedAdjustmentsOvertimeMinutes = summary.ApprovedAdjustmentsOvertimeMinutes,
            ApprovedAdjustmentsOvertimeAmount = summary.ApprovedAdjustmentsOvertimeAmount,
            FinalPayableOvertimeAmount = summary.FinalPayableOvertimeAmount,
            IsManualOverride = summary.IsManualOverride,
            OverriddenFields = summary.GetOverriddenFieldsSet().ToList(),
            OverrideReason = summary.OverrideReason,
            OverriddenBy = summary.OverriddenBy,
            OverriddenAt = summary.OverriddenAt,
            OriginalBiometricValues = summary.OriginalBiometricValues,
            LatestBiometricValues = summary.LatestBiometricValues,
            LastBiometricSyncAt = summary.LastBiometricSyncAt,
            RowVersion = summary.RowVersion != null ? Convert.ToBase64String(summary.RowVersion) : null,
            UpdatedAt = summary.UpdatedAt ?? summary.CreatedAt
        };
    }

    public static AttendanceSummaryResponse ToDefaultResponse(
        this Employee employee,
        string monthYear,
        EmployeeContract? activeContract,
        int defaultWeeklyOffs = 0,
        int defaultHolidays = 0,
        int defaultTotalCalendarDays = 30)
    {
        var cd = defaultTotalCalendarDays > 0
            ? defaultTotalCalendarDays
            : (DateTime.TryParse($"{monthYear}-01", out var defDate) ? DateTime.DaysInMonth(defDate.Year, defDate.Month) : 30);

        return new AttendanceSummaryResponse
        {
            Id = Guid.Empty,
            EmployeeId = employee.Id,
            EmployeeCode = employee.Code,
            EmployeeName = employee.FullName,
            Category = employee.Category,
            DepartmentName = employee.Department?.Name,
            PayType = activeContract?.PayType ?? PayType.Monthly,
            BasicRate = activeContract?.BasicRate ?? 0m,
            DailyShiftHours = activeContract?.DailyShiftHours ?? (employee.Category == "Office Staff" ? 9m : 10m),
            DefaultNightShiftMinutes = activeContract?.NightShiftMinutes ?? 840,
            MonthYear = monthYear,
            DaysPresent = 0m,
            AbsentDays = 0m,
            WeeklyOffDays = defaultWeeklyOffs,
            HolidayDays = defaultHolidays,
            TotalPayableDays = activeContract?.PayType == PayType.DailyWage ? 0m : cd,
            TotalCalendarDays = cd,
            LateMinutes = 0,
            UnauthorizedAbsenceMinutes = 0,
            AuthorizedPaidAbsenceMinutes = 0,
            TotalPayableMinutes = 0,
            OvertimeHours = 0m,
            OvertimeMinutes = 0,
            NightShiftsCount = 0,
            NightShiftMinutes = 0,
            PendingExceptionsCount = 0,
            PendingOvertimeMinutes = 0,
            IsManualOverride = false,
            OverriddenFields = [],
            OverrideReason = null,
            OverriddenBy = null,
            OverriddenAt = null,
            OriginalBiometricValues = null,
            LatestBiometricValues = null,
            LastBiometricSyncAt = null,
            RowVersion = null,
            UpdatedAt = null
        };
    }
}
