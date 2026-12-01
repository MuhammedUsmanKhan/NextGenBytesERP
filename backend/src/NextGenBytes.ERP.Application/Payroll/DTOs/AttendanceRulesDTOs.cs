using System.ComponentModel.DataAnnotations;
using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Application.Payroll.DTOs;

public sealed class AttendanceRulesDto
{
    public Guid Id { get; init; }

    [Range(0, 120, ErrorMessage = "Grace late minutes must be between 0 and 120.")]
    public int GraceLateMinutes { get; init; } = 10;

    public GraceDeductionMode GraceMode { get; init; } = GraceDeductionMode.DeductAllFromStart;

    [Range(5, 300, ErrorMessage = "Duplicate scan window must be between 5 and 300 seconds.")]
    public int DuplicateScanWindowSeconds { get; init; } = 60;

    [Range(6, 24, ErrorMessage = "Max shift hours must be between 6 and 24 hours.")]
    public int MaxShiftHours { get; init; } = 14;

    [Range(0, 120, ErrorMessage = "Overtime threshold must be between 0 and 120 minutes.")]
    public int OvertimeThresholdMinutes { get; init; } = 15;

    public TimeOnly MorningCutoffTime { get; init; } = new(12, 0);
    public TimeOnly EveningCutoffTime { get; init; } = new(16, 0);

    // Shift-centric dynamic punch window defaults
    [Range(30, 360, ErrorMessage = "Default early arrival margin must be between 30 and 360 minutes.")]
    public int DefaultEarlyArrivalMarginMinutes { get; init; } = 120;

    [Range(30, 360, ErrorMessage = "Default late arrival margin must be between 30 and 360 minutes.")]
    public int DefaultLateArrivalMarginMinutes { get; init; } = 120;

    [Range(30, 360, ErrorMessage = "Default early departure margin must be between 30 and 360 minutes.")]
    public int DefaultEarlyDepartureMarginMinutes { get; init; } = 120;

    [Range(60, 720, ErrorMessage = "Default max overtime margin must be between 60 and 720 minutes.")]
    public int DefaultMaxOvertimeMarginMinutes { get; init; } = 360;

    [Range(10, 100, ErrorMessage = "Device gap threshold must be between 10% and 100%.")]
    public decimal DeviceGapThresholdPercentage { get; init; } = 50.0m;

    public TimeOnly? DefaultBreakStart { get; init; }
    public TimeOnly? DefaultBreakEnd { get; init; }
    public bool DefaultIsBreakPaid { get; init; } = true;
    public NextGenBytes.ERP.Domain.Payroll.Enums.AbsenceHandlingMode MidShiftAbsencePolicy { get; init; } =
        NextGenBytes.ERP.Domain.Payroll.Enums.AbsenceHandlingMode.RequireHrReview;
    public NextGenBytes.ERP.Domain.Payroll.Enums.AbsenceHandlingMode EarlyLeavePolicy { get; init; } =
        NextGenBytes.ERP.Domain.Payroll.Enums.AbsenceHandlingMode.RequireHrReview;

    [Range(1, 120, ErrorMessage = "Minimum work session minutes must be between 1 and 120.")]
    public int MinWorkSessionMinutes { get; init; } = 10;

    public bool LivePollCurrentMonthOnly { get; init; } = true;

    [Range(0, 31, ErrorMessage = "Live poll lookback days must be between 0 and 31.")]
    public int LivePollLookbackDays { get; init; } = 3;

    public DateTime? UpdatedAt { get; init; }
    public string? UpdatedBy { get; init; }
}

public sealed class UpdateAttendanceRulesRequest
{
    [Range(0, 120, ErrorMessage = "Grace late minutes must be between 0 and 120.")]
    public int GraceLateMinutes { get; init; } = 10;

    public GraceDeductionMode GraceMode { get; init; } = GraceDeductionMode.DeductAllFromStart;

    [Range(5, 300, ErrorMessage = "Duplicate scan window must be between 5 and 300 seconds.")]
    public int DuplicateScanWindowSeconds { get; init; } = 60;

    [Range(6, 24, ErrorMessage = "Max shift hours must be between 6 and 24 hours.")]
    public int MaxShiftHours { get; init; } = 14;

    [Range(0, 120, ErrorMessage = "Overtime threshold must be between 0 and 120 minutes.")]
    public int OvertimeThresholdMinutes { get; init; } = 15;

    public TimeOnly MorningCutoffTime { get; init; } = new(12, 0);
    public TimeOnly EveningCutoffTime { get; init; } = new(16, 0);

    // Shift-centric dynamic punch window defaults
    [Range(30, 360, ErrorMessage = "Default early arrival margin must be between 30 and 360 minutes.")]
    public int DefaultEarlyArrivalMarginMinutes { get; init; } = 120;

    [Range(30, 360, ErrorMessage = "Default late arrival margin must be between 30 and 360 minutes.")]
    public int DefaultLateArrivalMarginMinutes { get; init; } = 120;

    [Range(30, 360, ErrorMessage = "Default early departure margin must be between 30 and 360 minutes.")]
    public int DefaultEarlyDepartureMarginMinutes { get; init; } = 120;

    [Range(60, 720, ErrorMessage = "Default max overtime margin must be between 60 and 720 minutes.")]
    public int DefaultMaxOvertimeMarginMinutes { get; init; } = 360;

    [Range(10, 100, ErrorMessage = "Device gap threshold must be between 10% and 100%.")]
    public decimal DeviceGapThresholdPercentage { get; init; } = 50.0m;

    public TimeOnly? DefaultBreakStart { get; init; }
    public TimeOnly? DefaultBreakEnd { get; init; }
    public bool DefaultIsBreakPaid { get; init; } = true;
    public NextGenBytes.ERP.Domain.Payroll.Enums.AbsenceHandlingMode MidShiftAbsencePolicy { get; init; } =
        NextGenBytes.ERP.Domain.Payroll.Enums.AbsenceHandlingMode.RequireHrReview;
    public NextGenBytes.ERP.Domain.Payroll.Enums.AbsenceHandlingMode EarlyLeavePolicy { get; init; } =
        NextGenBytes.ERP.Domain.Payroll.Enums.AbsenceHandlingMode.RequireHrReview;

    [Range(1, 120, ErrorMessage = "Minimum work session minutes must be between 1 and 120.")]
    public int MinWorkSessionMinutes { get; init; } = 10;

    public bool LivePollCurrentMonthOnly { get; init; } = true;

    [Range(0, 31, ErrorMessage = "Live poll lookback days must be between 0 and 31.")]
    public int LivePollLookbackDays { get; init; } = 3;
}

