using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Application.Payroll.DTOs;

public sealed record DayBreakScheduleItemDto
{
    public DayOfWeek DayOfWeek { get; init; }
    public TimeOnly? BreakStart { get; init; }
    public TimeOnly? BreakEnd { get; init; }
    public bool? IsBreakPaid { get; init; }
    public bool NoBreak { get; init; }
}

public static class DayBreakScheduleHelper
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static bool ValidateAndSerialize(
        IReadOnlyList<DayBreakScheduleItemDto>? items,
        out string? json,
        out string? error)
    {
        json = null;
        error = null;

        if (items is null || items.Count == 0)
            return true;

        var seenDays = new HashSet<DayOfWeek>();
        var normalized = new List<DayBreakScheduleItemDto>();

        foreach (var item in items)
        {
            if (!Enum.IsDefined(item.DayOfWeek))
            {
                error = $"Invalid day of week: {item.DayOfWeek}.";
                return false;
            }

            if (!seenDays.Add(item.DayOfWeek))
            {
                error = $"Duplicate break schedule entry for {item.DayOfWeek}.";
                return false;
            }

            if (item.NoBreak)
            {
                normalized.Add(new DayBreakScheduleItemDto
                {
                    DayOfWeek = item.DayOfWeek,
                    BreakStart = null,
                    BreakEnd = null,
                    IsBreakPaid = null,
                    NoBreak = true
                });
                continue;
            }

            if (!item.BreakStart.HasValue || !item.BreakEnd.HasValue)
            {
                error = $"Both break start and break end times are required for {item.DayOfWeek} (or mark it as No Break).";
                return false;
            }

            if (item.BreakStart == item.BreakEnd)
            {
                error = $"Break start and break end times cannot be identical for {item.DayOfWeek}.";
                return false;
            }

            normalized.Add(new DayBreakScheduleItemDto
            {
                DayOfWeek = item.DayOfWeek,
                BreakStart = item.BreakStart,
                BreakEnd = item.BreakEnd,
                IsBreakPaid = item.IsBreakPaid,
                NoBreak = false
            });
        }

        var ordered = normalized
            .OrderBy(i => i.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)i.DayOfWeek)
            .ToList();

        json = JsonSerializer.Serialize(ordered, JsonOptions);
        return true;
    }

    public static List<DayBreakScheduleItemDto> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<List<DayBreakScheduleItemDto>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }
}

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
    public List<DayBreakScheduleItemDto> DefaultBreakByDay { get; init; } = [];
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
    public List<DayBreakScheduleItemDto> DefaultBreakByDay { get; init; } = [];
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

