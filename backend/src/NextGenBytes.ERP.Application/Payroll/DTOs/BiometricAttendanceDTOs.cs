using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Application.Payroll.DTOs;

public sealed record ParsedPunchDto(
    string BiometricDeviceId,
    DateTime Timestamp,
    int TerminalId,
    int PunchState,
    int WorkCode
);

public sealed class BiometricUploadResponse
{
    public string BatchId { get; init; } = string.Empty;
    public int TotalLinesRead { get; init; }
    public int ValidPunchesImported { get; init; }
    public int DiscardedResetPunches { get; init; } // Date < 2020-01-01
    public int UnmappedPunches { get; init; } // Machine IDs not mapped to an Employee
    public int DailyRecordsCreated { get; init; }
    public int ExceptionsFlagged { get; init; } // Single punch missing, out of shift, etc.
    public List<string> UnmappedBiometricIds { get; init; } = [];
}

public sealed class DailyAttendanceResponse
{
    public Guid Id { get; init; }
    public Guid EmployeeId { get; init; }
    public string EmployeeCode { get; init; } = string.Empty;
    public string EmployeeName { get; init; } = string.Empty;
    public string? DepartmentName { get; init; }
    public string? ShiftName { get; init; }

    public DateOnly Date { get; init; }
    public TimeOnly? FirstPunchIn { get; init; }
    public TimeOnly? LastPunchOut { get; init; }
    public int TotalPunches { get; init; }

    public int LateMinutes { get; init; }
    public int EarlyLeaveMinutes { get; init; }
    public int WorkedMinutes { get; init; }
    public int OvertimeMinutes { get; init; }

    public bool IsNightShift { get; init; }
    public bool IsAbsent { get; init; }
    public bool IsWeekend { get; init; }
    public bool IsHoliday { get; init; }

    public bool HasException { get; init; }
    public bool IsSinglePunchMissing { get; init; }
    public string? ExceptionType { get; init; }
    public bool IsExcusedPostNightRest { get; init; }
    public decimal? ShiftPayMultiplier { get; init; }
    public bool IsBaseWageApproved { get; init; }
    public bool IsOvertimeApproved { get; init; }
    public int PendingOvertimeMinutes { get; init; }
    public decimal? PendingPayMultiplier { get; init; }
    public bool IsResolved { get; init; }
    public string? ResolvedBy { get; init; }
    public DateTime? ResolvedAt { get; init; }
    public string? ResolutionNotes { get; init; }

    public string Source { get; init; } = "DAT_IMPORT";
}

public sealed class BulkResolveExceptionsRequest
{
    public List<Guid> DailyAttendanceIds { get; init; } = [];
    public TimeOnly? DefaultSuggestedPunchOut { get; init; }
    public bool UseRosterShiftEndIfAvailable { get; init; } = true;
    public bool ApproveBaseWage { get; init; } = true;
    public bool ApproveOvertimePremium { get; init; } = false;
    public decimal ApprovedMultiplier { get; init; } = 1.5m;
    public string SupervisorNotes { get; init; } = string.Empty;
}

public sealed class BulkResolvePreviewItem
{
    public Guid DailyAttendanceId { get; init; }
    public Guid EmployeeId { get; init; }
    public string EmployeeCode { get; init; } = string.Empty;
    public string EmployeeName { get; init; } = string.Empty;
    public string? DepartmentName { get; init; }
    public DateOnly Date { get; init; }
    public TimeOnly? RecordedPunchIn { get; init; }
    public TimeOnly? SuggestedPunchOut { get; init; }
    public string SuggestedSource { get; init; } = string.Empty; // "ROSTER_SHIFT_END", "DEFAULT_SHIFT_END"
    public int ComputedWorkedMinutes { get; init; }
    public bool IsNightShift { get; init; }
    public decimal ProposedMultiplier { get; init; }
}

public sealed class AttendanceExceptionResponse
{
    public Guid DailyAttendanceId { get; init; }
    public Guid EmployeeId { get; init; }
    public string EmployeeCode { get; init; } = string.Empty;
    public string EmployeeName { get; init; } = string.Empty;
    public string? DepartmentName { get; init; }
    public string? BiometricDeviceId { get; init; }

    public DateOnly Date { get; init; }
    public TimeOnly? RecordedPunchIn { get; init; }
    public TimeOnly? RecordedPunchOut { get; init; }
    public TimeOnly? FirstPunchIn { get; init; }
    public TimeOnly? LastPunchOut { get; init; }
    public bool IsSinglePunchMissing { get; init; }
    public string ExceptionType { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;

    public bool IsResolved { get; init; }
    public string? ResolutionNotes { get; init; }
    public bool IsNightShift { get; init; }
    public int TotalPunches { get; init; }
}

public sealed class ResolveAttendanceExceptionRequest
{
    public TimeOnly? CorrectedPunchIn { get; init; }
    public TimeOnly? CorrectedPunchOut { get; init; }
    public bool? ApproveAsNightShift { get; init; }
    public bool? ApproveOvertime { get; init; }
    public decimal? ApprovedMultiplier { get; init; }
    public string ResolutionNotes { get; init; } = string.Empty;
}

public sealed class ShiftDefinitionDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public Guid? DepartmentId { get; init; }
    public string? DepartmentName { get; init; }

    public TimeOnly ShiftStart { get; init; }
    public TimeOnly ShiftEnd { get; init; }
    public int ShiftDurationMinutes { get; init; }

    public int? GraceLateMinutes { get; init; }
    public GraceDeductionMode? GraceMode { get; init; }

    public bool IsOvernightShift { get; init; }
    public TimeOnly NightShiftStart { get; init; }
    public TimeOnly NightShiftEnd { get; init; }

    public int EarlyArrivalMarginMinutes { get; init; } = 120;
    public int LateArrivalMarginMinutes { get; init; } = 120;
    public int EarlyDepartureMarginMinutes { get; init; } = 120;
    public int MaxOvertimeMarginMinutes { get; init; } = 360;

    public bool IsActive { get; init; }
    public int AssignedEmployeeCount { get; init; }
}

public sealed class CreateShiftDefinitionRequest
{
    public string Name { get; init; } = string.Empty;
    public Guid? DepartmentId { get; init; }

    public TimeOnly ShiftStart { get; init; }
    public TimeOnly ShiftEnd { get; init; }
    public int ShiftDurationMinutes { get; init; }

    public int? GraceLateMinutes { get; init; } = 10;
    public GraceDeductionMode? GraceMode { get; init; } = GraceDeductionMode.DeductAllFromStart;

    public bool IsOvernightShift { get; init; } = false;
    public TimeOnly NightShiftStart { get; init; } = new(18, 0);
    public TimeOnly NightShiftEnd { get; init; } = new(6, 0);

    public int EarlyArrivalMarginMinutes { get; init; } = 120;
    public int LateArrivalMarginMinutes { get; init; } = 120;
    public int EarlyDepartureMarginMinutes { get; init; } = 120;
    public int MaxOvertimeMarginMinutes { get; init; } = 360;
}

public sealed class UpdateShiftDefinitionRequest
{
    public string Name { get; init; } = string.Empty;
    public Guid? DepartmentId { get; init; }

    public TimeOnly ShiftStart { get; init; }
    public TimeOnly ShiftEnd { get; init; }
    public int ShiftDurationMinutes { get; init; }

    public int? GraceLateMinutes { get; init; }
    public GraceDeductionMode? GraceMode { get; init; }

    public bool IsOvernightShift { get; init; }
    public TimeOnly NightShiftStart { get; init; }
    public TimeOnly NightShiftEnd { get; init; }

    public int EarlyArrivalMarginMinutes { get; init; } = 120;
    public int LateArrivalMarginMinutes { get; init; } = 120;
    public int EarlyDepartureMarginMinutes { get; init; } = 120;
    public int MaxOvertimeMarginMinutes { get; init; } = 360;

    public bool IsActive { get; init; }
}

public sealed class BiometricDeviceDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string IpAddress { get; init; } = string.Empty;
    public int Port { get; init; } = 4370;
    public bool HasCommKey { get; init; }
    public string? SerialNumber { get; init; }
    public string DeviceModel { get; init; } = "ZKTeco K40";
    public string? FirmwareVersion { get; init; }
    public bool IsActive { get; init; } = true;
    public BiometricDeviceStatus Status { get; init; } = BiometricDeviceStatus.Offline;
    public DateTime? LastPingAt { get; init; }
    public DateTime? LastSyncAt { get; init; }
    public int SyncIntervalSeconds { get; init; } = 30;
    public string? LastError { get; init; }
}

public sealed class CreateBiometricDeviceRequest
{
    public string Name { get; init; } = "Main Gate K40";
    public string IpAddress { get; init; } = "192.168.1.201";
    public int Port { get; init; } = 4370;
    public int CommKey { get; init; } = 0;
    public string DeviceModel { get; init; } = "ZKTeco K40";
    public int SyncIntervalSeconds { get; init; } = 30;
}

public sealed class UpdateBiometricDeviceRequest
{
    public string Name { get; init; } = string.Empty;
    public string IpAddress { get; init; } = string.Empty;
    public int Port { get; init; } = 4370;
    public int? CommKey { get; init; }
    public bool IsActive { get; init; } = true;
    public int SyncIntervalSeconds { get; init; } = 30;
}

public sealed class LivePunchNotificationDto
{
    public Guid? EmployeeId { get; init; }
    public string EmployeeCode { get; init; } = string.Empty;
    public string EmployeeName { get; init; } = string.Empty;
    public string? DepartmentName { get; init; }
    public DateTime PunchTime { get; init; }
    public string Action { get; init; } = "CheckIn"; // "CheckIn" or "CheckOut"
    public string ShiftName { get; init; } = "Standard Shift";
    public bool IsDutyRoster { get; init; }
    public string StatusText { get; init; } = string.Empty;
    public string BadgeVariant { get; init; } = "checkin"; // "checkin", "checkout", "night"
    public bool IsLate { get; init; }
    public int LateMinutes { get; init; }
    public string DeviceName { get; init; } = string.Empty;
}

