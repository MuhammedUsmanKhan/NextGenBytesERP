using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services;

public sealed class ZkRealtimeIngestionService : IZkRealtimeIngestionService
{
    private readonly AppDbContext _context;
    private readonly IShiftPairingEngine _pairingEngine;
    private readonly IAttendanceRulesProvider _rulesProvider;
    private readonly ILiveAttendanceNotifier _notifier;
    private readonly ILogger<ZkRealtimeIngestionService> _logger;

    public ZkRealtimeIngestionService(
        AppDbContext context,
        IShiftPairingEngine pairingEngine,
        IAttendanceRulesProvider rulesProvider,
        ILiveAttendanceNotifier notifier,
        ILogger<ZkRealtimeIngestionService> logger)
    {
        _context = context;
        _pairingEngine = pairingEngine;
        _rulesProvider = rulesProvider;
        _notifier = notifier;
        _logger = logger;
    }

    public async Task<int> IngestPunchesAsync(List<ParsedPunchDto> punches, string deviceName, CancellationToken ct = default)
    {
        if (punches.Count == 0)
            return 0;

        var rules = await _rulesProvider.GetRulesAsync(ct);
        if (rules.LivePollCurrentMonthOnly)
        {
            var now = DateTime.Now;
            var lookbackCutoff = new DateTime(now.Year, now.Month, 1).AddDays(-Math.Max(0, rules.LivePollLookbackDays));
            var workingList = punches.Where(p => p.Timestamp >= lookbackCutoff).ToList();
            int droppedOld = punches.Count - workingList.Count;
            if (droppedOld > 0)
            {
                _logger.LogInformation(
                    "Live poll month filter ({Device}): skipped {Dropped} historical punch(es) older than {Cutoff:yyyy-MM-dd HH:mm}.",
                    deviceName, droppedOld, lookbackCutoff);
            }
            punches = workingList;
            if (punches.Count == 0)
                return 0;
        }

        // 1. Deduplication check against existing RawPunchLogs
        var minTs = punches.Min(p => p.Timestamp);
        var maxTs = punches.Max(p => p.Timestamp);
        var deviceIds = punches.Select(p => p.BiometricDeviceId).Distinct().ToList();

        var existingKeys = await _context.RawPunchLogs
            .Where(r => deviceIds.Contains(r.BiometricDeviceId) && r.PunchTimestamp >= minTs && r.PunchTimestamp <= maxTs)
            .Select(r => new { r.BiometricDeviceId, r.PunchTimestamp })
            .ToListAsync(ct);

        var existingSet = existingKeys.Select(k => (k.BiometricDeviceId, k.PunchTimestamp)).ToHashSet();

        // Intra-batch and cross-source deduplication
        var seenInBatch = new HashSet<(string, DateTime)>();
        var newPunches = new List<ParsedPunchDto>();
        foreach (var p in punches.OrderBy(p => p.Timestamp))
        {
            var key = (p.BiometricDeviceId, p.Timestamp);
            if (!existingSet.Contains(key) && seenInBatch.Add(key))
            {
                newPunches.Add(p);
            }
        }

        if (newPunches.Count == 0)
            return 0;

        // 2. Load only relevant active employees matching incoming biometric IDs or employee codes
        var batchDeviceIds = newPunches.Select(p => p.BiometricDeviceId.Trim()).Distinct().ToList();
        var activeEmployees = await _context.Employees
            .Include(e => e.ShiftDefinition)
            .Include(e => e.Department)
            .Where(e => e.Status == "Active" && (
                (e.BiometricDeviceId != null && batchDeviceIds.Contains(e.BiometricDeviceId.Trim())) ||
                batchDeviceIds.Contains(e.Code.Trim())
            ))
            .ToListAsync(ct);

        var deviceMap = activeEmployees
            .Where(e => !string.IsNullOrWhiteSpace(e.BiometricDeviceId))
            .GroupBy(e => e.BiometricDeviceId!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var codeMap = activeEmployees
            .GroupBy(e => e.Code.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var shifts = await _context.ShiftDefinitions.ToListAsync(ct);
        var holidays = await _context.CompanyCalendarHolidays.ToListAsync(ct);
        // Rules already fetched at start of IngestPunchesAsync

        var batchId = $"REALTIME_{DateTime.UtcNow:yyyyMMddHHmmss}";
        var newRawLogs = new List<RawPunchLog>();
        var affectedDates = new HashSet<DateOnly>();
        var affectedEmployeeIds = new HashSet<Guid>();

        foreach (var p in newPunches)
        {
            Employee? matchedEmp = null;
            if (!deviceMap.TryGetValue(p.BiometricDeviceId.Trim(), out matchedEmp))
            {
                codeMap.TryGetValue(p.BiometricDeviceId.Trim(), out matchedEmp);
            }

            bool isRecentMatch = Math.Abs((DateTime.UtcNow - p.Timestamp).TotalHours) <= 48;
            if (isRecentMatch)
            {
                if (matchedEmp != null)
                {
                    _logger.LogInformation("[STAGE 3: MATCH SUCCESS] Biometric ID '{BioId}' (Punch: {Time:yyyy-MM-dd HH:mm:ss}) MATCHED Employee: '{Name}' (Code: {Code}, ID: {EmpId})",
                        p.BiometricDeviceId, p.Timestamp, matchedEmp.FullName, matchedEmp.Code, matchedEmp.Id);
                }
                else
                {
                    _logger.LogWarning("[STAGE 3: MATCH FAILED] Biometric ID '{BioId}' (Punch: {Time:yyyy-MM-dd HH:mm:ss}) NOT FOUND in Employees table (BiometricDeviceId or Code)",
                        p.BiometricDeviceId, p.Timestamp);
                }
            }

            var rawLog = new RawPunchLog
            {
                Id = Guid.NewGuid(),
                BiometricDeviceId = p.BiometricDeviceId,
                EmployeeId = matchedEmp?.Id,
                PunchTimestamp = p.Timestamp,
                TerminalId = p.TerminalId,
                PunchState = p.PunchState,
                WorkCode = p.WorkCode,
                ImportBatchId = batchId,
                CreatedAt = DateTime.UtcNow
            };

            newRawLogs.Add(rawLog);

            if (matchedEmp != null)
            {
                affectedEmployeeIds.Add(matchedEmp.Id);
                var punchDate = DateOnly.FromDateTime(p.Timestamp);
                affectedDates.Add(punchDate);
                affectedDates.Add(punchDate.AddDays(-1)); // Include previous date for overnight shifts
            }
        }

        await _context.RawPunchLogs.AddRangeAsync(newRawLogs, ct);
        await _context.SaveChangesAsync(ct);

        // 3. Process Live Notifications for each matched punch
        var minDate = affectedDates.Count > 0 ? affectedDates.Min() : DateOnly.FromDateTime(DateTime.UtcNow);
        var maxDate = affectedDates.Count > 0 ? affectedDates.Max() : minDate;

        var rosterAssignments = await _context.ShiftRosterAssignments
            .Where(r => affectedEmployeeIds.Contains(r.EmployeeId) && r.Date >= minDate && r.Date <= maxDate)
            .ToListAsync(ct);

        var rosterLookup = rosterAssignments
            .GroupBy(r => (r.EmployeeId, r.Date))
            .ToDictionary(g => g.Key, g => g.First());

        var existingDailies = (await _context.DailyAttendances
            .Where(d => affectedEmployeeIds.Contains(d.EmployeeId) && d.Date >= minDate && d.Date <= maxDate)
            .ToListAsync(ct))
            .GroupBy(d => (d.EmployeeId, d.Date))
            .ToDictionary(g => g.Key, g => g.First());

        foreach (var p in newPunches)
        {
            // Only fire live UI notifications for recent punches (within last 24 hours)
            bool isRecent = Math.Abs((DateTime.UtcNow - p.Timestamp).TotalHours) <= 24;
            if (!isRecent)
                continue;

            Employee? emp = null;
            if (!deviceMap.TryGetValue(p.BiometricDeviceId.Trim(), out emp))
            {
                codeMap.TryGetValue(p.BiometricDeviceId.Trim(), out emp);
            }

            if (emp == null)
            {
                // Edge Case: Unregistered / unmapped biometric ID -> notify admins with warning badge
                var unmappedNotification = new LivePunchNotificationDto
                {
                    EmployeeId = null,
                    EmployeeCode = p.BiometricDeviceId,
                    EmployeeName = $"Unregistered ID ({p.BiometricDeviceId})",
                    DepartmentName = "Unmapped Device",
                    PunchTime = p.Timestamp,
                    Action = "CheckIn",
                    ShiftName = "No Shift Assigned",
                    IsDutyRoster = false,
                    StatusText = $"Biometric punch captured for unmapped ID: {p.BiometricDeviceId}",
                    BadgeVariant = "checkout",
                    IsLate = false,
                    LateMinutes = 0,
                    DeviceName = deviceName
                };
                try
                {
                    await _notifier.NotifyLivePunchAsync(unmappedNotification, ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to broadcast SignalR live punch notification for unmapped ID {Id}", p.BiometricDeviceId);
                }
                continue;
            }

            var punchDate = DateOnly.FromDateTime(p.Timestamp);
            var punchTime = TimeOnly.FromDateTime(p.Timestamp);
            var resolvedShift = ShiftPairingEngine.ResolveShift(emp, punchDate, rosterLookup, shifts, rules);

            existingDailies.TryGetValue((emp.Id, punchDate), out var existingDaily);

            bool isCheckIn = existingDaily == null || existingDaily.FirstPunchIn == null;
            string action = isCheckIn ? "CheckIn" : "CheckOut";
            bool isLate = false;
            int lateMins = 0;

            if (isCheckIn)
            {
                if (resolvedShift.IsOvernightShift)
                {
                    lateMins = ShiftPairingEngine.ComputeLateMinutes(punchTime, resolvedShift.ShiftStart, resolvedShift.GraceLateMinutes, resolvedShift.GraceMode);
                }
                else if (punchTime >= new TimeOnly(17, 0))
                {
                    // Evening/night session check-in: not late against morning shift
                    lateMins = 0;
                }
                else
                {
                    lateMins = ShiftPairingEngine.ComputeLateMinutes(punchTime, resolvedShift.ShiftStart, resolvedShift.GraceLateMinutes, resolvedShift.GraceMode);
                }
                isLate = lateMins > 0;
            }

            string shiftTypeLabel = resolvedShift.IsRoster ? "Duty Roster Shift" : "Standard Shift";
            string statusText = isCheckIn
                ? $"Checked IN for {shiftTypeLabel} ({resolvedShift.Name}){(isLate ? $" • {lateMins}m late" : "")}"
                : $"Checked OUT of {shiftTypeLabel} ({resolvedShift.Name})";

            string badgeVariant = resolvedShift.IsOvernightShift ? "night" : (isCheckIn ? "checkin" : "checkout");

            var notification = new LivePunchNotificationDto
            {
                EmployeeId = emp.Id,
                EmployeeCode = emp.Code,
                EmployeeName = emp.FullName,
                DepartmentName = emp.Department?.Name ?? emp.Category,
                PunchTime = p.Timestamp,
                Action = action,
                ShiftName = resolvedShift.Name,
                IsDutyRoster = resolvedShift.IsRoster,
                StatusText = statusText,
                BadgeVariant = badgeVariant,
                IsLate = isLate,
                LateMinutes = lateMins,
                DeviceName = deviceName
            };

            try
            {
                await _notifier.NotifyLivePunchAsync(notification, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to broadcast SignalR live punch notification for employee {Code}", emp.Code);
            }
        }

        // 4. Run existing ShiftPairingEngine to keep DailyAttendance in real-time sync
        var targetEmpList = activeEmployees.Where(e => affectedEmployeeIds.Contains(e.Id)).ToList();
        var allPunchesForRange = await _context.RawPunchLogs
            .Where(r => r.EmployeeId.HasValue && affectedEmployeeIds.Contains(r.EmployeeId.Value) &&
                        r.PunchTimestamp >= minDate.ToDateTime(TimeOnly.MinValue) &&
                        r.PunchTimestamp < maxDate.AddDays(1).ToDateTime(TimeOnly.MinValue))
            .ToListAsync(ct);

        var recomputedRecords = _pairingEngine.PairAndComputeDailyAttendance(
            allPunchesForRange,
            targetEmpList,
            shifts,
            holidays,
            batchId,
            "REALTIME_SYNC",
            rosterAssignments,
            rules);

        var lockedRuns = await _context.PayrollRuns
            .AsNoTracking()
            .Where(r => r.Status == NextGenBytes.ERP.Domain.Payroll.Enums.PayrollRunStatus.Approved
                     || r.Status == NextGenBytes.ERP.Domain.Payroll.Enums.PayrollRunStatus.Paid)
            .Select(r => new { r.MonthYear, r.DepartmentCategory })
            .ToListAsync(ct);
        var empCategoryById = targetEmpList.ToDictionary(e => e.Id, e => e.Category);

        foreach (var daily in recomputedRecords)
        {
            var ym = daily.Date.ToString("yyyy-MM");
            empCategoryById.TryGetValue(daily.EmployeeId, out var empCategory);
            bool isLocked = lockedRuns.Any(r => r.MonthYear == ym &&
                (string.IsNullOrEmpty(r.DepartmentCategory) ||
                 string.Equals(r.DepartmentCategory, empCategory, StringComparison.OrdinalIgnoreCase)));
            if (isLocked)
                continue;

            if (existingDailies.TryGetValue((daily.EmployeeId, daily.Date), out var existing))
            {
                if (existing.IsResolved || existing.HasManualTimelineOverride || existing.Source == "MANUAL")
                {
                    continue; // Preserve supervisor manual resolution & reconstructed timeline
                }

                existing.FirstPunchIn = daily.FirstPunchIn;
                existing.LastPunchOut = daily.LastPunchOut;
                existing.TotalPunches = daily.TotalPunches;
                existing.LateMinutes = daily.LateMinutes;
                existing.EarlyLeaveMinutes = daily.EarlyLeaveMinutes;
                existing.WorkedMinutes = daily.WorkedMinutes;
                existing.PaidBreakMinutes = daily.PaidBreakMinutes;
                existing.UnauthorizedAbsenceMinutes = daily.UnauthorizedAbsenceMinutes;
                existing.AuthorizedPaidAbsenceMinutes = daily.AuthorizedPaidAbsenceMinutes;
                existing.PayableMinutes = daily.PayableMinutes;
                existing.OvertimeMinutes = daily.OvertimeMinutes;
                existing.IsNightShift = daily.IsNightShift;
                existing.IsAbsent = daily.IsAbsent;
                existing.IsWeekend = daily.IsWeekend;
                existing.IsHoliday = daily.IsHoliday;
                existing.HasException = daily.HasException;
                existing.IsSinglePunchMissing = daily.IsSinglePunchMissing;
                existing.ExceptionType = daily.ExceptionType;
                existing.ResolutionNotes = daily.ResolutionNotes;
                existing.PendingOvertimeMinutes = daily.PendingOvertimeMinutes;
                existing.PendingPayMultiplier = daily.PendingPayMultiplier;
                existing.IsOvertimeApproved = daily.IsOvertimeApproved;
                existing.PunchTimelineJson = daily.PunchTimelineJson;
                existing.MidShiftIntervalsJson = daily.MidShiftIntervalsJson;
                existing.HasManualTimelineOverride = daily.HasManualTimelineOverride;
                existing.UpdatedAt = DateTime.UtcNow;
                existing.UpdatedBy = "REALTIME_SYNC";
            }
            else
            {
                daily.Source = "REALTIME_INGESTION";
                _context.DailyAttendances.Add(daily);
            }
        }

        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Real-time ingestion processed {Count} punches and updated DailyAttendance records.", newPunches.Count);

        return newPunches.Count;
    }
}
