using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Domain.Payroll;

public sealed class ShiftRosterAssignment
{
    public Guid Id { get; set; }

    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public DateOnly Date { get; set; }
    public string ShiftName { get; set; } = "Temporary Night Duty";
    public TimeOnly ShiftStart { get; set; } = new(18, 0);
    public TimeOnly ShiftEnd { get; set; } = new(8, 0);
    public int ShiftDurationMinutes { get; set; } = 840; // 14 hours standard
    public bool IsOvernightShift { get; set; } = true;

    // Optional per-roster grace override (null = inherit from company setting)
    public int? GraceLateMinutes { get; set; }
    public GraceDeductionMode? GraceMode { get; set; }

    // Supervisor-configured multiplier (e.g. 1.5 standard or 1.0 flat)
    public decimal PayMultiplier { get; set; } = 1.5m;

    // Optional per-roster dynamic window overrides (null = inherit from shift / company rules)
    public int? EarlyArrivalMarginMinutes { get; set; }
    public int? LateArrivalMarginMinutes { get; set; }
    public int? EarlyDepartureMarginMinutes { get; set; }
    public int? MaxOvertimeMarginMinutes { get; set; }

    // Post-night rest protection: automatically excuse overlapping daytime shift
    public bool ExcuseOverlappingDayShift { get; set; } = true;

    // Optional per-roster fixed break override
    public TimeOnly? BreakStart { get; set; }
    public TimeOnly? BreakEnd { get; set; }
    public bool? IsBreakPaid { get; set; }

    public string? Reason { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
