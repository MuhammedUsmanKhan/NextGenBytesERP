using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Domain.Payroll;

public sealed class MonthlyOvertimeAdjustment
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public string MonthYear { get; set; } = string.Empty; // "YYYY-MM"
    public DateOnly? SpecificWorkDate { get; set; }
    public DateOnly? WorkDate { get => SpecificWorkDate; set => SpecificWorkDate = value; }
    public Guid? DailyAttendanceId { get; set; }

    public AdjustmentType Type { get; set; } = AdjustmentType.Addition;
    public string OvertimeRateType { get; set; } = "Normal"; // Normal, Special, SundayHoliday
    public int AdjustmentMinutes { get; set; }

    // Rate Snapshots
    public decimal MultiplierSnapshot { get; set; }
    public decimal HourlyRateSnapshot { get; set; }
    public string CalculationBase { get; set; } = "BasicSalary";
    public decimal AdjustmentAmount { get; set; }

    public string Reason { get; set; } = string.Empty;
    public OvertimeAdjustmentStatus Status { get; set; } = OvertimeAdjustmentStatus.Approved;
    public string? RejectionReason { get; set; }

    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
}
