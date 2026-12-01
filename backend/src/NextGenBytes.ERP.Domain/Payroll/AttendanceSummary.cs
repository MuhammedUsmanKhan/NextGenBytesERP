namespace NextGenBytes.ERP.Domain.Payroll;

public sealed class AttendanceSummary
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public string MonthYear { get; set; } = string.Empty; // "YYYY-MM"
    public decimal DaysPresent { get; set; }
    public decimal AbsentDays { get; set; }
    public int WeeklyOffDays { get; set; }
    public int HolidayDays { get; set; }
    public decimal TotalPayableDays { get; set; }
    public int TotalCalendarDays { get; set; }
    public int LateMinutes { get; set; }
    public int UnauthorizedAbsenceMinutes { get; set; }
    public int AuthorizedPaidAbsenceMinutes { get; set; }
    public int TotalPayableMinutes { get; set; }
    public decimal OvertimeHours { get; set; }
    public int OvertimeMinutes { get; set; }
    public int NightShiftsCount { get; set; }
    public int NightShiftMinutes { get; set; }
    public int PendingExceptionsCount { get; set; }
    public int PendingOvertimeMinutes { get; set; }
    public decimal PendingOvertimeHours => Math.Round((decimal)PendingOvertimeMinutes / 60m, 2);

    // Rate-Aware Categorization & Adjustments
    public string OvertimeRateBreakdownJson { get; set; } = "[]";
    public int ApprovedAdjustmentsOvertimeMinutes { get; set; }
    public decimal ApprovedAdjustmentsOvertimeAmount { get; set; }
    public decimal FinalPayableOvertimeAmount { get; set; }

    // Override & Concurrency Metadata
    public bool IsManualOverride { get; set; }
    public string OverriddenFields { get; set; } = "[]"; // JSON array of field names, e.g. ["DaysPresent"]
    public string? OverrideReason { get; set; }
    public string? OverriddenBy { get; set; }
    public DateTime? OverriddenAt { get; set; }
    public string? OriginalBiometricValues { get; set; } // JSON snapshot of totals when override was first placed
    public string? LatestBiometricValues { get; set; }   // JSON snapshot of current biometric calculation
    public DateTime? LastBiometricSyncAt { get; set; }
    public byte[] RowVersion { get; set; } = [];        // Concurrency token

    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public HashSet<string> GetOverriddenFieldsSet()
    {
        if (string.IsNullOrWhiteSpace(OverriddenFields) || OverriddenFields == "[]")
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var list = System.Text.Json.JsonSerializer.Deserialize<List<string>>(OverriddenFields);
            return new HashSet<string>(list ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public void SetOverriddenFieldsSet(IEnumerable<string> fields)
    {
        var list = fields.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        OverriddenFields = System.Text.Json.JsonSerializer.Serialize(list);
        IsManualOverride = list.Count > 0;
    }
}
