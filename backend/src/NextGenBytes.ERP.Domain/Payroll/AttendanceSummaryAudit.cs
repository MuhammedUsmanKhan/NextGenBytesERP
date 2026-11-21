namespace NextGenBytes.ERP.Domain.Payroll;

public sealed class AttendanceSummaryAudit
{
    public Guid Id { get; set; }
    public Guid SummaryId { get; set; }
    public AttendanceSummary Summary { get; set; } = null!;

    public string Action { get; set; } = string.Empty; // "Override", "Edit", "Revert", "ForceRecalculate", "Unlock"
    public string Field { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public string? Reason { get; set; }
}

