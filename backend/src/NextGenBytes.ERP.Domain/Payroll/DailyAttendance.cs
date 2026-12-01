namespace NextGenBytes.ERP.Domain.Payroll;

public sealed class DailyAttendance
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public DateOnly Date { get; set; }
    public TimeOnly? FirstPunchIn { get; set; }
    public TimeOnly? LastPunchOut { get; set; }
    public int TotalPunches { get; set; }

    public int LateMinutes { get; set; }
    public int EarlyLeaveMinutes { get; set; }
    public int WorkedMinutes { get; set; }
    public int PaidBreakMinutes { get; set; } // Paid break credited during break-window punch gaps
    public int UnauthorizedAbsenceMinutes { get; set; }
    public int AuthorizedPaidAbsenceMinutes { get; set; }
    public int PayableMinutes { get; set; }
    public int OvertimeMinutes { get; set; } // Backward-compatible summary minutes

    // Rate-Aware Overtime Tracking
    public int OvertimeWorkedMinutes { get; set; }
    public int OvertimeApprovedMinutes { get; set; }
    public int PendingOvertimeMinutes { get; set; } = 0;
    public int OvertimePendingMinutes
    {
        get => PendingOvertimeMinutes;
        set => PendingOvertimeMinutes = value;
    }
    public int OvertimeRejectedMinutes { get; set; }
    public int OvertimeExcludedMinutes { get; set; }

    public string? OvertimeRateType { get; set; } // "Normal", "Special", "WeeklyOff", "PublicHoliday"
    public decimal? OvertimeMultiplierSnapshot { get; set; }
    public decimal? OvertimeHourlyRateSnapshot { get; set; }
    public decimal? OvertimeCalculatedAmount { get; set; }
    public Guid? AppliedOvertimePolicyId { get; set; }
    public OvertimePolicy? AppliedOvertimePolicy { get; set; }

    public bool IsNightShift { get; set; }
    public bool IsAbsent { get; set; }
    public bool IsWeekend { get; set; }
    public bool IsHoliday { get; set; }
    public bool IsExcusedPostNightRest { get; set; }
    public decimal? ShiftPayMultiplier { get; set; }

    // Tier 2 & Tier 3 Separation Flags
    public bool IsBaseWageApproved { get; set; } = true;
    public bool IsOvertimeApproved { get; set; } = false;
    public decimal? PendingPayMultiplier { get; set; }

    // Exception tracking & HR resolution
    public bool HasException { get; set; }
    public bool IsSinglePunchMissing { get; set; }
    public bool IsIncompleteShift => IsSinglePunchMissing && !IsResolved;
    public string? ExceptionType { get; set; } // "MISSING_CHECKIN", "MISSING_CHECKOUT", "ODD_PUNCH_SEQUENCE", "AMBIGUOUS_PUNCH_SEQUENCE", "MID_SHIFT_EXIT_REVIEW", "EARLY_LEAVE_REVIEW", "UNSCHEDULED_NIGHT_SHIFT", "SHIFT_MISMATCH"
    public bool IsResolved { get; set; }
    public string? ResolvedBy { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string? ResolutionNotes { get; set; }
    public string PunchTimelineJson { get; set; } = "[]";
    public string MidShiftIntervalsJson { get; set; } = "[]";
    public bool HasManualTimelineOverride { get; set; }

    public string Source { get; set; } = "DAT_IMPORT"; // "DAT_IMPORT", "MANUAL", "API_PUSH"
    public string? ImportBatchId { get; set; }

    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public ICollection<OvertimeRequest> OvertimeRequests { get; set; } = [];
}
