using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Domain.Payroll;

public sealed class OvertimeRequest
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public DateOnly WorkDate { get; set; }
    public Guid? DailyAttendanceId { get; set; }
    public DailyAttendance? DailyAttendance { get; set; }

    public TimeOnly? AuthorizedStartTime { get; set; }
    public TimeOnly? AuthorizedEndTime { get; set; }
    public int AuthorizedMinutes { get; set; }
    public int ActualWorkedMinutes { get; set; }
    public int ApprovedMinutes { get; set; }

    public string OvertimeRateType { get; set; } = "Normal"; // Normal, Special, WeeklyOff, PublicHoliday
    public decimal AppliedMultiplier { get; set; } = 1.5m;

    public string RequestReason { get; set; } = string.Empty;
    public string RequestedBy { get; set; } = string.Empty;
    public string? ApprovedBy { get; set; }
    public DateTime? ApprovalDate { get; set; }
    public string? RejectionReason { get; set; }

    public OvertimeRequestStatus Status { get; set; } = OvertimeRequestStatus.Pending;

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
