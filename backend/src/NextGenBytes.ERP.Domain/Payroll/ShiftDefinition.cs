using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Domain.Payroll;

public sealed class ShiftDefinition
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    
    public Guid? DepartmentId { get; set; }
    public Department? Department { get; set; }

    public TimeOnly ShiftStart { get; set; } = new(8, 0);
    public TimeOnly ShiftEnd { get; set; } = new(17, 0);
    public int ShiftDurationMinutes { get; set; } = 540; // 9 hours default

    public int? GraceLateMinutes { get; set; }
    public GraceDeductionMode? GraceMode { get; set; }

    public bool IsOvernightShift { get; set; } = false;
    public TimeOnly NightShiftStart { get; set; } = new(18, 0);
    public TimeOnly NightShiftEnd { get; set; } = new(6, 0);

    // Shift-Centric Dynamic Punch Windows (Minutes relative to shift boundaries)
    public int EarlyArrivalMarginMinutes { get; set; } = 120; // Allow check-in up to 2 hours before ShiftStart
    public int LateArrivalMarginMinutes { get; set; } = 120;  // Allow check-in up to 2 hours after ShiftStart
    public int EarlyDepartureMarginMinutes { get; set; } = 120; // Allow check-out up to 2 hours before ShiftEnd
    public int MaxOvertimeMarginMinutes { get; set; } = 360;    // Allow check-out up to 6 hours after ShiftEnd

    // Optional per-shift fixed break override (null = inherit company attendance rules; night shifts ignore day breaks)
    public TimeOnly? BreakStart { get; set; }
    public TimeOnly? BreakEnd { get; set; }
    public bool? IsBreakPaid { get; set; }
    public string? BreakByDayJson { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public ICollection<Employee> Employees { get; set; } = [];
}

