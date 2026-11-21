namespace NextGenBytes.ERP.Domain.Payroll.Enums;

public enum OvertimeMode
{
    None = 0,
    Auto = 1,
    PostApproval = 2,
    PreApprovalOnly = 3
}

public enum OvertimeRoundingMethod
{
    None = 0,
    RoundDown = 1,
    RoundUp = 2,
    Nearest = 3
}

public enum OvertimeCalculationBase
{
    BasicSalary = 0,
    GrossSalary = 1
}

public enum OvertimeCompensationType
{
    Monetary = 0,
    CompensatoryTimeOff = 1
}

public enum OvertimeRequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    Cancelled = 3
}

public enum AdjustmentType
{
    Addition = 0,
    Deduction = 1
}

public enum OvertimeAdjustmentStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Rejected = 3
}
