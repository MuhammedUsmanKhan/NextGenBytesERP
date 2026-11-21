using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Application.Payroll.DTOs;

public sealed class OvertimePolicyResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsOvertimeEligible { get; set; }
    public OvertimeMode OvertimeMode { get; set; }
    public decimal NormalMultiplier { get; set; }
    public decimal WeekendMultiplier { get; set; }
    public decimal HolidayMultiplier { get; set; }
    public decimal SpecialMultiplier { get; set; }
    public int DailyOvertimeThresholdMinutes { get; set; }
    public int MinimumOvertimeMinutes { get; set; }
    public int? DailyOvertimeCapMinutes { get; set; }
    public int? MonthlyOvertimeCapMinutes { get; set; }
    public OvertimeRoundingMethod RoundingMethod { get; set; }
    public int RoundingIntervalMinutes { get; set; }
    public OvertimeCalculationBase CalculationBase { get; set; }
    public OvertimeCompensationType DefaultCompensationType { get; set; }
    public bool RequireSupervisorApproval { get; set; }
    public bool CountRosterShiftAsPreAuthorized { get; set; }
    public bool IsActive { get; set; }
    public bool IsCompanyDefault { get; set; }
    public string? TargetCategory { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class CreateOvertimePolicyRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsOvertimeEligible { get; set; } = true;
    public OvertimeMode OvertimeMode { get; set; } = OvertimeMode.PostApproval;
    public decimal NormalMultiplier { get; set; } = 1.5m;
    public decimal WeekendMultiplier { get; set; } = 2.0m;
    public decimal HolidayMultiplier { get; set; } = 2.0m;
    public decimal SpecialMultiplier { get; set; } = 1.5m;
    public int DailyOvertimeThresholdMinutes { get; set; } = 30;
    public int MinimumOvertimeMinutes { get; set; } = 15;
    public int? DailyOvertimeCapMinutes { get; set; } = 240;
    public int? MonthlyOvertimeCapMinutes { get; set; } = 3600;
    public OvertimeRoundingMethod RoundingMethod { get; set; } = OvertimeRoundingMethod.Nearest;
    public int RoundingIntervalMinutes { get; set; } = 15;
    public OvertimeCalculationBase CalculationBase { get; set; } = OvertimeCalculationBase.BasicSalary;
    public OvertimeCompensationType DefaultCompensationType { get; set; } = OvertimeCompensationType.Monetary;
    public bool RequireSupervisorApproval { get; set; } = true;
    public bool CountRosterShiftAsPreAuthorized { get; set; } = true;
    public bool IsCompanyDefault { get; set; } = false;
    public string? TargetCategory { get; set; }
}

public sealed class UpdateOvertimePolicyRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsOvertimeEligible { get; set; }
    public OvertimeMode OvertimeMode { get; set; }
    public decimal NormalMultiplier { get; set; }
    public decimal WeekendMultiplier { get; set; }
    public decimal HolidayMultiplier { get; set; }
    public decimal SpecialMultiplier { get; set; }
    public int DailyOvertimeThresholdMinutes { get; set; }
    public int MinimumOvertimeMinutes { get; set; }
    public int? DailyOvertimeCapMinutes { get; set; }
    public int? MonthlyOvertimeCapMinutes { get; set; }
    public OvertimeRoundingMethod RoundingMethod { get; set; }
    public int RoundingIntervalMinutes { get; set; }
    public OvertimeCalculationBase CalculationBase { get; set; }
    public OvertimeCompensationType DefaultCompensationType { get; set; }
    public bool RequireSupervisorApproval { get; set; }
    public bool CountRosterShiftAsPreAuthorized { get; set; }
    public bool IsActive { get; set; }
    public bool IsCompanyDefault { get; set; }
    public string? TargetCategory { get; set; }
}

public sealed class AssignEmployeeOvertimePolicyRequest
{
    public Guid EmployeeId { get; set; }
    public Guid OvertimePolicyId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Notes { get; set; }
}

public sealed class OvertimePolicyResolutionResult
{
    public bool IsResolved { get; set; }
    public string ResolvedFromLevel { get; set; } = "None"; // "Employee", "Department", "Category", "CompanyDefault", "None"
    public Guid? PolicyId { get; set; }
    public string PolicyName { get; set; } = "None";
    public bool IsOvertimeEligible { get; set; }
    public OvertimeMode OvertimeMode { get; set; } = OvertimeMode.None;
    public decimal NormalMultiplier { get; set; } = 1.5m;
    public decimal WeekendMultiplier { get; set; } = 2.0m;
    public decimal HolidayMultiplier { get; set; } = 2.0m;
    public decimal SpecialMultiplier { get; set; } = 1.5m;
    public int DailyOvertimeThresholdMinutes { get; set; } = 30;
    public int MinimumOvertimeMinutes { get; set; } = 15;
    public int? DailyOvertimeCapMinutes { get; set; }
    public int? MonthlyOvertimeCapMinutes { get; set; }
    public OvertimeRoundingMethod RoundingMethod { get; set; } = OvertimeRoundingMethod.Nearest;
    public int RoundingIntervalMinutes { get; set; } = 15;
    public OvertimeCalculationBase CalculationBase { get; set; } = OvertimeCalculationBase.BasicSalary;
    public OvertimeCompensationType CompensationType { get; set; } = OvertimeCompensationType.Monetary;
    public bool RequireSupervisorApproval { get; set; } = true;
    public bool CountRosterShiftAsPreAuthorized { get; set; } = true;
}

public sealed class OvertimeRequestFilter
{
    public string? MonthYear { get; set; } // YYYY-MM
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public Guid? EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public OvertimeRequestStatus? Status { get; set; }
    public string? Search { get; set; }
}

public sealed class OvertimeRequestResponse
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public Guid? DailyAttendanceId { get; set; }
    public DateOnly WorkDate { get; set; }
    public TimeOnly? AuthorizedStartTime { get; set; }
    public TimeOnly? AuthorizedEndTime { get; set; }
    public int AuthorizedMinutes { get; set; }
    public int ActualWorkedMinutes { get; set; }
    public int ApprovedMinutes { get; set; }
    public string OvertimeRateType { get; set; } = string.Empty;
    public decimal AppliedMultiplier { get; set; }
    public decimal HourlyRateSnapshot { get; set; }
    public decimal EstimatedPayableAmount { get; set; }
    public string RequestReason { get; set; } = string.Empty;
    public string RequestedBy { get; set; } = string.Empty;
    public string? ApprovedBy { get; set; }
    public DateTime? ApprovalDate { get; set; }
    public string? RejectionReason { get; set; }
    public OvertimeRequestStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class ApproveOvertimeRequest
{
    public int? ApprovedMinutes { get; set; } // If null, approve full requested/actual minutes
    public string? Notes { get; set; }
}

public sealed class RejectOvertimeRequest
{
    public string RejectionReason { get; set; } = string.Empty;
}

public sealed class BulkApproveOvertimeRequest
{
    public List<Guid> RequestIds { get; set; } = [];
    public string? Notes { get; set; }
}

public sealed class BulkRejectOvertimeRequest
{
    public List<Guid> RequestIds { get; set; } = [];
    public string RejectionReason { get; set; } = string.Empty;
}

public sealed class CreatePreApprovalRequest
{
    public Guid EmployeeId { get; set; }
    public DateOnly WorkDate { get; set; }
    public TimeOnly? AuthorizedStartTime { get; set; }
    public TimeOnly? AuthorizedEndTime { get; set; }
    public int AuthorizedMinutes { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public sealed class CreateOvertimeAdjustmentRequest
{
    public Guid EmployeeId { get; set; }
    public string MonthYear { get; set; } = string.Empty; // YYYY-MM
    public DateOnly? WorkDate { get; set; }
    public AdjustmentType Type { get; set; } = AdjustmentType.Addition;
    public int AdjustmentMinutes { get; set; }
    public string OvertimeRateType { get; set; } = "Normal";
    public decimal Multiplier { get; set; } = 1.5m;
    public decimal? CustomHourlyRate { get; set; }
    public OvertimeCalculationBase CalculationBase { get; set; } = OvertimeCalculationBase.BasicSalary;
    public string Reason { get; set; } = string.Empty;
}

public sealed class MonthlyOvertimeAdjustmentResponse
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string MonthYear { get; set; } = string.Empty;
    public DateOnly? WorkDate { get; set; }
    public AdjustmentType Type { get; set; }
    public int AdjustmentMinutes { get; set; }
    public decimal AdjustmentHours => Math.Round((decimal)AdjustmentMinutes / 60m, 2);
    public string OvertimeRateType { get; set; } = string.Empty;
    public decimal MultiplierSnapshot { get; set; }
    public decimal HourlyRateSnapshot { get; set; }
    public string CalculationBase { get; set; } = string.Empty;
    public decimal AdjustmentAmount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public OvertimeAdjustmentStatus Status { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? RejectionReason { get; set; }
}

public sealed class OvertimeRateBreakdownCategory
{
    public string CategoryKey { get; set; } = string.Empty; // e.g. "Normal_1.5x", "Holiday_2.0x"
    public string Label { get; set; } = string.Empty; // "Normal Overtime (1.5x)", "Holiday Overtime (2.0x)"
    public string RateType { get; set; } = string.Empty; // "Normal", "WeeklyOff", "PublicHoliday", "Adjustment"
    public decimal Multiplier { get; set; }
    public int TotalMinutes { get; set; }
    public decimal TotalHours => Math.Round((decimal)TotalMinutes / 60m, 2);
    public decimal EffectiveHourlyRate { get; set; }
    public decimal TotalAmount { get; set; }
}

public sealed class OvertimeMonthlySummaryBreakdown
{
    public List<OvertimeRateBreakdownCategory> Categories { get; set; } = [];
    public int TotalApprovedMinutes { get; set; }
    public decimal TotalApprovedHours => Math.Round((decimal)TotalApprovedMinutes / 60m, 2);
    public decimal TotalDailyOvertimeAmount { get; set; }
    public int NetAdjustmentMinutes { get; set; }
    public decimal NetAdjustmentHours => Math.Round((decimal)NetAdjustmentMinutes / 60m, 2);
    public decimal NetAdjustmentAmount { get; set; }
    public decimal GrandTotalOvertimeAmount => TotalDailyOvertimeAmount + NetAdjustmentAmount;
}
