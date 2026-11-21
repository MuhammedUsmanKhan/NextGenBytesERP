using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Domain.Payroll;

public sealed class OvertimePolicy
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    public bool IsOvertimeEligible { get; set; } = true;
    public OvertimeMode Mode { get; set; } = OvertimeMode.Auto;
    public OvertimeMode OvertimeMode { get => Mode; set => Mode = value; }

    // Thresholds & Blocks
    public int ThresholdMinutes { get; set; } = 15;
    public int DailyOvertimeThresholdMinutes { get => ThresholdMinutes; set => ThresholdMinutes = value; }
    public int MinOvertimeBlockMinutes { get; set; } = 30;
    public int MinimumOvertimeMinutes { get => MinOvertimeBlockMinutes; set => MinOvertimeBlockMinutes = value; }
    public OvertimeRoundingMethod RoundingMethod { get; set; } = OvertimeRoundingMethod.RoundDown;
    public int RoundingIntervalMinutes { get; set; } = 15;

    // Caps
    public int MaxDailyOvertimeMinutes { get; set; } = 240;    // 4 hours
    public int? DailyOvertimeCapMinutes { get => MaxDailyOvertimeMinutes; set => MaxDailyOvertimeMinutes = value ?? 0; }
    public int MaxMonthlyOvertimeMinutes { get; set; } = 3600; // 60 hours
    public int? MonthlyOvertimeCapMinutes { get => MaxMonthlyOvertimeMinutes; set => MaxMonthlyOvertimeMinutes = value ?? 0; }

    // Day-Type Rules JSON: e.g. {"Normal":1.5, "WeeklyOff":2.0, "PublicHoliday":2.0, "Special":1.5}
    public string DayTypeRulesJson { get; set; } = "{}";
    public decimal NormalMultiplier { get; set; } = 1.5m;
    public decimal WeekendMultiplier { get; set; } = 2.0m;
    public decimal HolidayMultiplier { get; set; } = 2.0m;
    public decimal SpecialMultiplier { get; set; } = 1.5m;

    public OvertimeCalculationBase CalculationBase { get; set; } = OvertimeCalculationBase.BasicSalary;
    public OvertimeCompensationType CompensationType { get; set; } = OvertimeCompensationType.Monetary;
    public OvertimeCompensationType DefaultCompensationType { get => CompensationType; set => CompensationType = value; }
    public bool RequireSupervisorApproval { get; set; } = true;
    public bool CountRosterShiftAsPreAuthorized { get; set; } = true;

    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsCompanyDefault { get; set; } = false;

    // Target Category for default policy inheritance (e.g. "Salaries Labor", "Office Staff", "Daily Wages")
    public string? TargetCategory { get; set; }

    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public ICollection<EmployeeOvertimePolicy> EmployeeAssignments { get; set; } = [];
    public ICollection<Department> Departments { get; set; } = [];
}
