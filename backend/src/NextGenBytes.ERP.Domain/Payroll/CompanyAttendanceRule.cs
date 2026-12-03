using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Domain.Payroll;

public sealed class CompanyAttendanceRule
{
    public Guid Id { get; set; }

    // Grace & deduction policy
    public int GraceLateMinutes { get; set; } = 10;
    public GraceDeductionMode GraceMode { get; set; } = GraceDeductionMode.DeductAllFromStart;

    // Shift pairing & threshold rules
    public int DuplicateScanWindowSeconds { get; set; } = 60;
    public int MaxShiftHours { get; set; } = 14;
    public int OvertimeThresholdMinutes { get; set; } = 15;

    // Cutoff windows for arrival/departure binding
    public TimeOnly MorningCutoffTime { get; set; } = new(12, 0);
    public TimeOnly EveningCutoffTime { get; set; } = new(16, 0);

    // Default dynamic punch window margins (Shift-Centric Model)
    public int DefaultEarlyArrivalMarginMinutes { get; set; } = 120;
    public int DefaultLateArrivalMarginMinutes { get; set; } = 120;
    public int DefaultEarlyDepartureMarginMinutes { get; set; } = 120;
    public int DefaultMaxOvertimeMarginMinutes { get; set; } = 360;

    // Device blackout / gap detection
    public decimal DeviceGapThresholdPercentage { get; set; } = 50.0m;

    // Company-wide default fixed break & unauthorized absence policies
    public TimeOnly? DefaultBreakStart { get; set; }
    public TimeOnly? DefaultBreakEnd { get; set; }
    public bool DefaultIsBreakPaid { get; set; } = true;
    public string? DefaultBreakByDayJson { get; set; }
    public AbsenceHandlingMode MidShiftAbsencePolicy { get; set; } = AbsenceHandlingMode.RequireHrReview;
    public AbsenceHandlingMode EarlyLeavePolicy { get; set; } = AbsenceHandlingMode.RequireHrReview;
    public int MinWorkSessionMinutes { get; set; } = 10;

    // Live polling month boundary safety filter (manual .dat upload remains unrestricted)
    public bool LivePollCurrentMonthOnly { get; set; } = true;
    public int LivePollLookbackDays { get; set; } = 3;

    // Audit tracking
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}

