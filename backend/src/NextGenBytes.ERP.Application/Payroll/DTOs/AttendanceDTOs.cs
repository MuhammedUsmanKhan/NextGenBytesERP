using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Application.Payroll.DTOs;

public sealed class AttendanceSummaryResponse
{
    public Guid Id { get; init; }
    public Guid EmployeeId { get; init; }
    public string EmployeeCode { get; init; } = string.Empty;
    public string EmployeeName { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string? DepartmentName { get; init; }
    public PayType PayType { get; init; }
    public decimal BasicRate { get; init; }
    public decimal DailyShiftHours { get; init; }
    public int DefaultNightShiftMinutes { get; init; }

    public string MonthYear { get; init; } = string.Empty; // "YYYY-MM"
    public decimal DaysPresent { get; init; }
    public decimal AbsentDays { get; init; }
    public int WeeklyOffDays { get; init; }
    public int HolidayDays { get; init; }
    public decimal TotalPayableDays { get; init; }
    public int TotalCalendarDays { get; init; }
    public int ScheduledWorkingDays => TotalCalendarDays > 0 ? Math.Max(0, TotalCalendarDays - WeeklyOffDays - HolidayDays) : 0;
    public int LateMinutes { get; init; }
    public int UnauthorizedAbsenceMinutes { get; init; }
    public int AuthorizedPaidAbsenceMinutes { get; init; }
    public int TotalPayableMinutes { get; init; }
    public decimal OvertimeHours { get; init; }
    public int OvertimeMinutes { get; init; }
    public int NightShiftsCount { get; init; }
    public int NightShiftMinutes { get; init; }
    public int PendingExceptionsCount { get; init; }
    public int PendingOvertimeMinutes { get; init; }

    // Rate-aware breakdown & adjustments
    public string? OvertimeRateBreakdownJson { get; init; }
    public int ApprovedAdjustmentsOvertimeMinutes { get; init; }
    public decimal ApprovedAdjustmentsOvertimeAmount { get; init; }
    public decimal? FinalPayableOvertimeAmount { get; init; }

    // Manual Overrides & Biometric Tracking
    public bool IsManualOverride { get; init; }
    public List<string> OverriddenFields { get; init; } = [];
    public string? OverrideReason { get; init; }
    public string? OverriddenBy { get; init; }
    public DateTime? OverriddenAt { get; init; }
    public string? OriginalBiometricValues { get; init; }
    public string? LatestBiometricValues { get; init; }
    public DateTime? LastBiometricSyncAt { get; init; }
    public string? RowVersion { get; init; }

    public DateTime? UpdatedAt { get; init; }
}

public sealed class UpsertAttendanceItem
{
    public Guid EmployeeId { get; init; }
    public decimal DaysPresent { get; init; }
    public decimal AbsentDays { get; init; }
    public int LateMinutes { get; init; }
    public int OvertimeMinutes { get; init; }
    public int? UnauthorizedAbsenceMinutes { get; init; }
    public int? AuthorizedPaidAbsenceMinutes { get; init; }
    public int? TotalPayableMinutes { get; init; }
    public decimal OvertimeHours { get; init; }
    public int NightShiftsCount { get; init; }
    public int? NightShiftMinutes { get; init; } // Optional override, defaults to (NightShiftsCount * contract's NightShiftMinutes)
    public string? RowVersion { get; init; }
    public string? OverrideReason { get; init; }
    public List<string>? OverriddenFields { get; init; }
}

public sealed class UpsertAttendanceRequest
{
    public string MonthYear { get; init; } = string.Empty; // "YYYY-MM"
    public UpsertAttendanceItem Item { get; init; } = null!;
}

public sealed class BulkUpsertAttendanceRequest
{
    public string MonthYear { get; init; } = string.Empty; // "YYYY-MM"
    public List<UpsertAttendanceItem> Items { get; init; } = [];
    public string? OverrideReason { get; init; }
}

public sealed class RevertBiometricRequest
{
    public List<string> Fields { get; init; } = [];
    public string? RowVersion { get; init; }
}

public sealed class ForceRecalculateRequest
{
    public string MonthYear { get; init; } = string.Empty;
    public string ConfirmationText { get; init; } = string.Empty;
    public string Reason { get; init; } = string.Empty;
}

public sealed class ManualDailyAttendanceRequest
{
    public Guid EmployeeId { get; init; }
    public DateOnly Date { get; init; }
    public TimeOnly? FirstPunchIn { get; init; }
    public TimeOnly? LastPunchOut { get; init; }
    public int PaidBreakMinutes { get; init; }
    public int UnauthorizedAbsenceMinutes { get; init; }
    public int AuthorizedPaidAbsenceMinutes { get; init; }
    public int? PayableMinutes { get; init; }
    public string? ResolutionNotes { get; init; }
}

public sealed class ReconcileCalendarRequest
{
    public Guid EmployeeId { get; init; }
    public string MonthYear { get; init; } = string.Empty; // "YYYY-MM"
    public string? Notes { get; init; }
}

public sealed class ReconcileCalendarResponse
{
    public Guid EmployeeId { get; init; }
    public string MonthYear { get; init; } = string.Empty;
    public int PopulatedDaysCount { get; init; }
    public decimal TargetDaysPresent { get; init; }
    public string Message { get; init; } = string.Empty;
}

public sealed class AttendanceSummaryAuditDto
{
    public Guid Id { get; init; }
    public Guid SummaryId { get; init; }
    public string Action { get; init; } = string.Empty;
    public string Field { get; init; } = string.Empty;
    public string? OldValue { get; init; }
    public string? NewValue { get; init; }
    public string UserId { get; init; } = string.Empty;
    public string? Reason { get; init; }
    public DateTime Timestamp { get; init; }
}

public sealed class CompanyCalendarHolidayDto
{
    public Guid Id { get; init; }
    public DateOnly Date { get; init; }
    public string Title { get; init; } = string.Empty;
    public bool IsRecurringYearly { get; init; }
    public DayOfWeek? RestDayOfWeek { get; init; }
    public DateTime CreatedAt { get; init; }
}

public sealed class CreateCompanyCalendarHolidayRequest
{
    public DateOnly Date { get; init; }
    public string Title { get; init; } = string.Empty;
    public bool IsRecurringYearly { get; init; }
}
