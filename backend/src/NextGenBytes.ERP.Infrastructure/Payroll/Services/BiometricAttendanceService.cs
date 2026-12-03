using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services;

public sealed class BiometricAttendanceService : IBiometricAttendanceService
{
    private readonly AppDbContext _context;
    private readonly IDatFileParser _datParser;
    private readonly IShiftPairingEngine _pairingEngine;
    private readonly IAttendanceRulesProvider _rulesProvider;

    public BiometricAttendanceService(
        AppDbContext context,
        IDatFileParser datParser,
        IShiftPairingEngine pairingEngine,
        IAttendanceRulesProvider rulesProvider)
    {
        _context = context;
        _datParser = datParser;
        _pairingEngine = pairingEngine;
        _rulesProvider = rulesProvider;
    }

    public async Task<ApiResponse<BiometricUploadResponse>> UploadAndProcessDatAsync(
        Stream fileStream,
        string fileName,
        string userId,
        CancellationToken ct = default)
    {
        var batchId = $"BATCH-{DateTime.UtcNow:yyyyMMddHHmmss}";

        // 1. Parse raw punches from file
        List<ParsedPunchDto> parsedPunches;
        try
        {
            parsedPunches = await _datParser.ParseDatFileAsync(fileStream, ct);
        }
        catch (InvalidOperationException ex)
        {
            return ApiResponse<BiometricUploadResponse>.Fail(ex.Message);
        }

        if (parsedPunches.Count == 0)
        {
            return ApiResponse<BiometricUploadResponse>.Fail("No valid biometric punches found in the file. (Verify format and timestamps).");
        }

        // 2. Load active employees with their assigned shifts
        var activeEmployees = await _context.Employees
            .Include(e => e.ShiftDefinition)
            .Include(e => e.Department)
            .Where(e => e.Status == "Active")
            .ToListAsync(ct);

        var employeeMap = activeEmployees
            .Where(e => !string.IsNullOrWhiteSpace(e.BiometricDeviceId))
            .GroupBy(e => e.BiometricDeviceId!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        // Also fallback to EmployeeCode match if device id matches employee code
        var employeeCodeMap = activeEmployees
            .GroupBy(e => e.Code.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        // 3. Create RawPunchLog records with cross-source deduplication
        var minTs = parsedPunches.Min(p => p.Timestamp);
        var maxTs = parsedPunches.Max(p => p.Timestamp);
        var deviceIds = parsedPunches.Select(p => p.BiometricDeviceId).Distinct().ToList();

        var existingPunchKeys = await _context.RawPunchLogs
            .Where(r => deviceIds.Contains(r.BiometricDeviceId) && r.PunchTimestamp >= minTs && r.PunchTimestamp <= maxTs)
            .Select(r => new { r.BiometricDeviceId, r.PunchTimestamp })
            .ToListAsync(ct);

        var existingKeySet = existingPunchKeys
            .Select(k => (k.BiometricDeviceId, k.PunchTimestamp))
            .ToHashSet();

        var rawLogs = new List<RawPunchLog>();
        var seenInBatch = new HashSet<(string, DateTime)>();
        var unmappedCount = 0;

        foreach (var p in parsedPunches)
        {
            var key = (p.BiometricDeviceId, p.Timestamp);
            if (existingKeySet.Contains(key) || !seenInBatch.Add(key))
            {
                continue; // Skip duplicate punches already ingested or duplicated within batch
            }

            Employee? matchedEmp = null;
            if (!employeeMap.TryGetValue(p.BiometricDeviceId, out matchedEmp))
            {
                employeeCodeMap.TryGetValue(p.BiometricDeviceId, out matchedEmp);
            }

            if (matchedEmp == null)
            {
                unmappedCount++;
            }

            rawLogs.Add(new RawPunchLog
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
            });
        }

        if (rawLogs.Count > 0)
        {
            await _context.RawPunchLogs.AddRangeAsync(rawLogs, ct);
            await _context.SaveChangesAsync(ct);
        }

        // 4. Load shifts, calendar holidays & temporary duty roster assignments
        var shifts = await _context.ShiftDefinitions.ToListAsync(ct);
        var holidays = await _context.CompanyCalendarHolidays.ToListAsync(ct);
        var rosterAssignments = await _context.ShiftRosterAssignments.ToListAsync(ct);
        var rules = await _rulesProvider.GetRulesAsync(ct);

        // 5. Run shift pairing engine
        var dailyRecords = _pairingEngine.PairAndComputeDailyAttendance(
            rawLogs,
            activeEmployees,
            shifts,
            holidays,
            batchId,
            userId,
            rosterAssignments,
            rules);

        var exceptionsFlagged = dailyRecords.Count(d => d.HasException);

        // 6. Upsert into DailyAttendance table (skipping locked Approved/Paid payroll runs)
        if (dailyRecords.Count > 0)
        {
            var empIds = dailyRecords.Select(d => d.EmployeeId).Distinct().ToList();
            var dates = dailyRecords.Select(d => d.Date).Distinct().ToList();
            var empCategoryById = activeEmployees.ToDictionary(e => e.Id, e => e.Category);

            var lockedRuns = await _context.PayrollRuns
                .AsNoTracking()
                .Where(r => r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid)
                .Select(r => new { r.MonthYear, r.DepartmentCategory })
                .ToListAsync(ct);

            var existingDaily = await _context.DailyAttendances
                .Where(d => empIds.Contains(d.EmployeeId) && dates.Contains(d.Date))
                .ToDictionaryAsync(d => (d.EmployeeId, d.Date), ct);

            var unlockedMonths = new HashSet<string>();
            foreach (var daily in dailyRecords)
            {
                var ym = daily.Date.ToString("yyyy-MM");
                empCategoryById.TryGetValue(daily.EmployeeId, out var empCategory);
                bool isLocked = lockedRuns.Any(r => r.MonthYear == ym &&
                    (string.IsNullOrEmpty(r.DepartmentCategory) ||
                     string.Equals(r.DepartmentCategory, empCategory, StringComparison.OrdinalIgnoreCase)));
                if (isLocked) continue;

                unlockedMonths.Add(ym);
                if (existingDaily.TryGetValue((daily.EmployeeId, daily.Date), out var existing))
                {
                    if (existing.IsResolved || existing.HasManualTimelineOverride || existing.Source == "MANUAL")
                    {
                        // NEVER overwrite resolved, reconstructed, or manual daily records
                        continue;
                    }

                    // Update existing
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
                    existing.PunchTimelineJson = daily.PunchTimelineJson;
                    existing.MidShiftIntervalsJson = daily.MidShiftIntervalsJson;
                    existing.HasManualTimelineOverride = daily.HasManualTimelineOverride;
                    existing.ImportBatchId = batchId;
                    existing.UpdatedAt = DateTime.UtcNow;
                    existing.UpdatedBy = userId;
                }
                else
                {
                    _context.DailyAttendances.Add(daily);
                }
            }

            await _context.SaveChangesAsync(ct);

            // 7. Automatically sync into monthly attendance summaries for unlocked months in the upload
            foreach (var ym in unlockedMonths)
            {
                await SyncToMonthlySummaryInternalAsync(ym, userId, ct);
            }
        }

        var unmappedIds = rawLogs
            .Where(r => !r.EmployeeId.HasValue)
            .Select(r => r.BiometricDeviceId)
            .Distinct()
            .OrderBy(id => id)
            .ToList();

        var discardedResetPunches = (_datParser as DatFileParser)?.LastDiscardedResetCount ?? 0;

        var response = new BiometricUploadResponse
        {
            BatchId = batchId,
            TotalLinesRead = parsedPunches.Count,
            ValidPunchesImported = rawLogs.Count,
            DiscardedResetPunches = discardedResetPunches,
            UnmappedPunches = unmappedCount,
            DailyRecordsCreated = dailyRecords.Count,
            ExceptionsFlagged = exceptionsFlagged,
            UnmappedBiometricIds = unmappedIds
        };

        return ApiResponse<BiometricUploadResponse>.Ok(response);
    }

    public async Task<ApiResponse<PagedResponse<DailyAttendanceResponse>>> GetDailyAttendancesAsync(
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        Guid? departmentId = null,
        Guid? employeeId = null,
        bool? hasException = null,
        int page = 1,
        int pageSize = 50)
    {
        var query = _context.DailyAttendances
            .Include(d => d.Employee)
                .ThenInclude(e => e.Department)
            .Include(d => d.Employee)
                .ThenInclude(e => e.ShiftDefinition)
            .AsNoTracking();

        if (startDate.HasValue)
            query = query.Where(d => d.Date >= startDate.Value);

        if (endDate.HasValue)
            query = query.Where(d => d.Date <= endDate.Value);

        if (departmentId.HasValue)
            query = query.Where(d => d.Employee.DepartmentId == departmentId.Value);

        if (employeeId.HasValue)
            query = query.Where(d => d.EmployeeId == employeeId.Value);

        if (hasException.HasValue)
            query = query.Where(d => d.HasException == hasException.Value);

        var total = await query.CountAsync();

        var entities = await query
            .OrderByDescending(d => d.Date)
            .ThenBy(d => d.Employee.FullName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var items = entities.Select(MapDailyToResponse).ToList();

        return ApiResponse<PagedResponse<DailyAttendanceResponse>>.Ok(
            new PagedResponse<DailyAttendanceResponse>
            {
                Items = items,
                TotalCount = total,
                Page = page,
                PageSize = pageSize
            });
    }

    public async Task<ApiResponse<List<AttendanceExceptionResponse>>> GetUnresolvedExceptionsAsync(
        string monthYear,
        Guid? departmentId = null)
    {
        if (!DateTime.TryParse($"{monthYear}-01", out var date))
        {
            return ApiResponse<List<AttendanceExceptionResponse>>.Fail("Invalid monthYear format. Use YYYY-MM.");
        }

        var start = DateOnly.FromDateTime(date);
        var end = start.AddMonths(1).AddDays(-1);

        var query = _context.DailyAttendances
            .Include(d => d.Employee)
                .ThenInclude(e => e.Department)
            .Where(d => d.Date >= start && d.Date <= end && d.HasException && !d.IsResolved);

        if (departmentId.HasValue)
        {
            query = query.Where(d => d.Employee.DepartmentId == departmentId.Value);
        }

        var entities = await query
            .OrderBy(d => d.Date)
            .ThenBy(d => d.Employee.FullName)
            .ToListAsync();

        var items = entities.Select(d => new AttendanceExceptionResponse
        {
            DailyAttendanceId = d.Id,
            EmployeeId = d.EmployeeId,
            EmployeeCode = d.Employee.Code,
            EmployeeName = d.Employee.FullName,
            DepartmentName = d.Employee.Department?.Name,
            BiometricDeviceId = d.Employee.BiometricDeviceId,
            Date = d.Date,
            RecordedPunchIn = d.FirstPunchIn,
            RecordedPunchOut = d.LastPunchOut,
            FirstPunchIn = d.FirstPunchIn,
            LastPunchOut = d.LastPunchOut,
            IsSinglePunchMissing = d.IsSinglePunchMissing,
            ExceptionType = d.ExceptionType ?? "AMBIGUOUS_PUNCH",
            Description = FormatExceptionDescription(d),
            IsResolved = d.IsResolved,
            ResolutionNotes = d.ResolutionNotes,
            IsNightShift = d.IsNightShift,
            TotalPunches = d.TotalPunches,
            LateMinutes = d.LateMinutes,
            EarlyLeaveMinutes = d.EarlyLeaveMinutes,
            WorkedMinutes = d.WorkedMinutes,
            PaidBreakMinutes = d.PaidBreakMinutes,
            UnauthorizedAbsenceMinutes = d.UnauthorizedAbsenceMinutes,
            AuthorizedPaidAbsenceMinutes = d.AuthorizedPaidAbsenceMinutes,
            PayableMinutes = d.PayableMinutes,
            HasManualTimelineOverride = d.HasManualTimelineOverride,
            TimelinePunches = AttendanceTimelineEvaluator.DeserializeTimeline(d.PunchTimelineJson),
            MidShiftIntervals = AttendanceTimelineEvaluator.DeserializeIntervals(d.MidShiftIntervalsJson)
        }).ToList();

        return ApiResponse<List<AttendanceExceptionResponse>>.Ok(items);
    }

    public async Task<ApiResponse<DailyTimelineDetailDto>> GetDailyTimelineAsync(
        Guid dailyAttendanceId,
        CancellationToken ct = default)
    {
        var record = await _context.DailyAttendances
            .Include(d => d.Employee)
                .ThenInclude(e => e.Department)
            .Include(d => d.Employee)
                .ThenInclude(e => e.ShiftDefinition)
            .FirstOrDefaultAsync(d => d.Id == dailyAttendanceId, ct);

        if (record == null)
        {
            return ApiResponse<DailyTimelineDetailDto>.Fail("Daily attendance record not found.");
        }

        var ctx = await BuildTimelineContextAsync(record, ct);
        var timeline = await ResolveInitialTimelineAsync(record, ctx.Rules, ct);
        var intervals = AttendanceTimelineEvaluator.DeserializeIntervals(record.MidShiftIntervalsJson);

        // Fallback compute diagnostic intervals if not yet persisted (e.g. legacy records)
        if (intervals.Count == 0 && timeline.Count >= 2 && !record.IsAbsent)
        {
            var diagEval = AttendanceTimelineEvaluator.Evaluate(
                record.Date,
                ctx.ResolvedShift,
                ctx.Rules,
                timeline,
                isWeekend: record.IsWeekend,
                isHoliday: record.IsHoliday,
                isDay2PostNightGate: ctx.IsDay2PostNightGate,
                hasManualTimelineOverride: record.HasManualTimelineOverride);
            intervals = diagEval.MidShiftIntervals;
        }

        var breakWindow = AttendanceTimelineEvaluator.ResolveBreakWindow(
            record.Date,
            ctx.ResolvedShift,
            ctx.Rules,
            record.IsNightShift);

        var (isLocked, lockReason) = await CheckPayrollLockAsync(record.Date.ToString("yyyy-MM"), record.Employee.Category, ct);

        var detail = new DailyTimelineDetailDto
        {
            Attendance = MapDailyToResponse(record),
            RawPunches = ctx.RawPunches.Select(r => new RawPunchItemDto
            {
                Id = r.Id,
                PunchTimestamp = r.PunchTimestamp,
                PunchState = r.PunchState,
                PunchStateLabel = r.PunchState switch
                {
                    0 => "Check In",
                    1 => "Check Out",
                    2 => "Break Out",
                    3 => "Break In",
                    4 => "OT In",
                    5 => "OT Out",
                    _ => "Scan"
                },
                IsDuplicateFiltered = r.IsDuplicateFiltered,
                TerminalId = r.TerminalId.ToString()
            }).ToList(),
            TimelinePunches = timeline,
            MidShiftIntervals = intervals,
            ExpectedShiftName = ctx.ResolvedShift.Name,
            ExpectedShiftStart = ctx.ResolvedShift.ShiftStart,
            ExpectedShiftEnd = ctx.ResolvedShift.ShiftEnd,
            ScheduledBreakStart = breakWindow.HasValue ? TimeOnly.FromDateTime(breakWindow.Value.StartDt) : null,
            ScheduledBreakEnd = breakWindow.HasValue ? TimeOnly.FromDateTime(breakWindow.Value.EndDt) : null,
            ScheduledIsBreakPaid = breakWindow?.IsPaid ?? ctx.Rules.DefaultIsBreakPaid,
            MinuteRate = ctx.MinuteRate,
            IsPayrollLocked = isLocked,
            PayrollLockReason = lockReason
        };

        return ApiResponse<DailyTimelineDetailDto>.Ok(detail);
    }

    public async Task<ApiResponse<TimelinePreviewResponse>> PreviewTimelineAsync(
        Guid dailyAttendanceId,
        TimelinePreviewRequest request,
        CancellationToken ct = default)
    {
        var record = await _context.DailyAttendances
            .Include(d => d.Employee)
                .ThenInclude(e => e.Department)
            .Include(d => d.Employee)
                .ThenInclude(e => e.ShiftDefinition)
            .FirstOrDefaultAsync(d => d.Id == dailyAttendanceId, ct);

        if (record == null)
        {
            return ApiResponse<TimelinePreviewResponse>.Fail("Daily attendance record not found.");
        }

        var ctx = await BuildTimelineContextAsync(record, ct);
        var normalizedTimeline = await EnrichWithOriginalRawMetadataAsync(request.TimelinePunches, record.EmployeeId, ct);

        var eval = AttendanceTimelineEvaluator.Evaluate(
            record.Date,
            ctx.ResolvedShift,
            ctx.Rules,
            normalizedTimeline,
            isWeekend: record.IsWeekend,
            isHoliday: record.IsHoliday,
            isDay2PostNightGate: ctx.IsDay2PostNightGate,
            hasManualTimelineOverride: true,
            intervalDecisions: request.IntervalDecisions,
            markPresentWithStandardHours: request.MarkPresentWithStandardHours,
            markDayAbsent: request.MarkDayAbsent,
            approveAsNightShift: request.ApproveAsNightShift,
            approveOvertime: request.ApproveOvertime,
            approvedMultiplier: request.ApprovedMultiplier);

        if (!eval.IsValidSequence)
        {
            return ApiResponse<TimelinePreviewResponse>.Fail(eval.ValidationError ?? "Invalid punch timeline sequence.");
        }

        int finalOvertime = request.ApproveOvertime ? eval.OvertimeMinutes : 0;

        var response = new TimelinePreviewResponse
        {
            FirstPunchIn = eval.FirstPunchIn,
            LastPunchOut = eval.LastPunchOut,
            TotalPunches = eval.TotalPunches,
            WorkedMinutes = eval.WorkedMinutes,
            PaidBreakMinutes = eval.PaidBreakMinutes,
            LateMinutes = eval.LateMinutes,
            EarlyLeaveMinutes = eval.EarlyLeaveMinutes,
            UnauthorizedAbsenceMinutes = eval.UnauthorizedAbsenceMinutes,
            AuthorizedPaidAbsenceMinutes = eval.AuthorizedPaidAbsenceMinutes,
            PayableMinutes = eval.PayableMinutes,
            OvertimeMinutes = finalOvertime,
            HasException = eval.HasException,
            ExceptionType = eval.ExceptionType,
            IsNightShift = eval.IsNightShift,
            TimelinePunches = eval.TimelinePunches,
            MidShiftIntervals = eval.MidShiftIntervals,
            EstimatedUnauthorizedDeduction = Math.Round(eval.UnauthorizedAbsenceMinutes * ctx.MinuteRate, 2)
        };

        return ApiResponse<TimelinePreviewResponse>.Ok(response);
    }

    public async Task<ApiResponse<DailyAttendanceResponse>> ResolveExceptionAsync(
        Guid dailyAttendanceId,
        ResolveAttendanceExceptionRequest request,
        string userId)
    {
        var record = await _context.DailyAttendances
            .Include(d => d.Employee)
                .ThenInclude(e => e.Department)
            .Include(d => d.Employee)
                .ThenInclude(e => e.ShiftDefinition)
            .FirstOrDefaultAsync(d => d.Id == dailyAttendanceId);

        if (record == null)
        {
            return ApiResponse<DailyAttendanceResponse>.Fail("Daily attendance record not found.");
        }

        var ym = record.Date.ToString("yyyy-MM");
        var (isLocked, lockReason) = await CheckPayrollLockAsync(ym, record.Employee.Category, CancellationToken.None);
        if (isLocked)
        {
            return ApiResponse<DailyAttendanceResponse>.Fail(lockReason ?? $"Payroll for {ym} is Approved or Paid and cannot be modified.");
        }

        var effectiveNotes = !string.IsNullOrWhiteSpace(request.ResolutionNotes)
            ? request.ResolutionNotes.Trim()
            : (request.Notes?.Trim() ?? string.Empty);

        bool hasInteractiveTimelinePayload =
            (request.TimelinePunches != null && request.TimelinePunches.Count > 0) ||
            (request.IntervalDecisions != null && request.IntervalDecisions.Count > 0) ||
            request.MarkDayAbsent;

        if (hasInteractiveTimelinePayload && string.IsNullOrWhiteSpace(effectiveNotes))
        {
            return ApiResponse<DailyAttendanceResponse>.Fail("Resolution notes / reason are required when modifying the attendance timeline or absence intervals.");
        }

        var ctx = await BuildTimelineContextAsync(record, CancellationToken.None);
        var utcNow = DateTime.UtcNow;

        if (hasInteractiveTimelinePayload || request.MarkPresentWithStandardHours)
        {
            List<PunchTimelineItemDto> workingTimeline;
            if (request.TimelinePunches != null && request.TimelinePunches.Count > 0)
            {
                workingTimeline = await EnrichWithOriginalRawMetadataAsync(request.TimelinePunches, record.EmployeeId, CancellationToken.None);
            }
            else
            {
                workingTimeline = await ResolveInitialTimelineAsync(record, ctx.Rules, CancellationToken.None);

                // Apply fallback PunchIn/PunchOut edits if provided without full TimelinePunches array
                var reqIn = request.CorrectedPunchIn ?? request.PunchInTime;
                var reqOut = request.CorrectedPunchOut ?? request.PunchOutTime;
                if (reqIn.HasValue || reqOut.HasValue)
                {
                    if (workingTimeline.Count == 1 && reqIn.HasValue && reqOut.HasValue)
                    {
                        var inDt = record.Date.ToDateTime(reqIn.Value);
                        var outDt = reqOut.Value >= reqIn.Value
                            ? record.Date.ToDateTime(reqOut.Value)
                            : record.Date.AddDays(1).ToDateTime(reqOut.Value);
                        workingTimeline =
                        [
                            workingTimeline[0] with { Timestamp = inDt, Direction = "IN", Source = workingTimeline[0].Timestamp == inDt ? workingTimeline[0].Source : "ManualEdit" },
                            new PunchTimelineItemDto
                            {
                                EventId = $"manual-out-{Guid.NewGuid():N}",
                                Timestamp = outDt,
                                OriginalTimestamp = null,
                                Direction = "OUT",
                                Source = "ManualInsert",
                                IsManuallyAdded = true,
                                Note = effectiveNotes
                            }
                        ];
                    }
                }
            }

            var eval = AttendanceTimelineEvaluator.Evaluate(
                record.Date,
                ctx.ResolvedShift,
                ctx.Rules,
                workingTimeline,
                isWeekend: record.IsWeekend,
                isHoliday: record.IsHoliday,
                isDay2PostNightGate: ctx.IsDay2PostNightGate,
                hasManualTimelineOverride: true,
                intervalDecisions: request.IntervalDecisions,
                markPresentWithStandardHours: request.MarkPresentWithStandardHours,
                markDayAbsent: request.MarkDayAbsent,
                approveAsNightShift: request.ApproveAsNightShift ?? record.IsNightShift,
                approveOvertime: request.ApproveOvertime ?? record.IsOvertimeApproved,
                approvedMultiplier: request.ApprovedMultiplier,
                hrReviewer: userId,
                reviewedAt: utcNow);

            if (!eval.IsValidSequence)
            {
                return ApiResponse<DailyAttendanceResponse>.Fail(eval.ValidationError ?? "Invalid punch timeline sequence.");
            }

            string oldSnapshot = $"Worked:{record.WorkedMinutes}m,Unauth:{record.UnauthorizedAbsenceMinutes}m,Ex:{record.ExceptionType ?? "None"}";

            record.FirstPunchIn = eval.FirstPunchIn;
            record.LastPunchOut = eval.LastPunchOut;
            record.TotalPunches = eval.TotalPunches;
            record.WorkedMinutes = eval.WorkedMinutes;
            record.PaidBreakMinutes = eval.PaidBreakMinutes;
            record.LateMinutes = eval.LateMinutes;
            record.EarlyLeaveMinutes = eval.EarlyLeaveMinutes;
            record.UnauthorizedAbsenceMinutes = eval.UnauthorizedAbsenceMinutes;
            record.AuthorizedPaidAbsenceMinutes = eval.AuthorizedPaidAbsenceMinutes;
            record.PayableMinutes = eval.PayableMinutes;
            record.OvertimeMinutes = eval.OvertimeMinutes;
            record.IsAbsent = eval.IsAbsent;
            record.IsNightShift = eval.IsNightShift;
            record.HasManualTimelineOverride = true;
            record.PunchTimelineJson = AttendanceTimelineEvaluator.SerializeTimeline(eval.TimelinePunches);
            record.MidShiftIntervalsJson = AttendanceTimelineEvaluator.SerializeIntervals(eval.MidShiftIntervals);

            if (request.ApproveAsNightShift == true)
            {
                record.IsNightShift = true;
                record.ShiftPayMultiplier = request.ApprovedMultiplier ?? 1.5m;
                if (record.WorkedMinutes == 0 && !request.MarkDayAbsent)
                {
                    record.WorkedMinutes = 840;
                    record.PayableMinutes = 840;
                }
            }
            else if (request.ApproveAsNightShift == false)
            {
                record.IsNightShift = false;
            }

            if (request.ApproveOvertime == false)
            {
                record.OvertimeMinutes = 0;
                record.IsOvertimeApproved = false;
            }
            else if (request.ApproveOvertime == true)
            {
                record.IsOvertimeApproved = true;
            }

            // If HR left any interval PendingReview, keep HasException = true so payroll lock remains until decided
            bool hasRemainingPendingIntervals = eval.MidShiftIntervals.Any(i => i.Status == "PendingReview");
            record.IsBaseWageApproved = !request.MarkDayAbsent;
            record.IsSinglePunchMissing = false;
            record.HasException = hasRemainingPendingIntervals;
            record.ExceptionType = hasRemainingPendingIntervals ? eval.ExceptionType : null;
            record.IsResolved = !hasRemainingPendingIntervals;
            record.ResolvedBy = userId;
            record.ResolvedAt = utcNow;
            record.ResolutionNotes = effectiveNotes;
            record.UpdatedAt = utcNow;
            record.UpdatedBy = userId;

            var existingSummary = await _context.AttendanceSummaries
                .FirstOrDefaultAsync(s => s.EmployeeId == record.EmployeeId && s.MonthYear == ym);
            if (existingSummary != null)
            {
                _context.AttendanceSummaryAudits.Add(new AttendanceSummaryAudit
                {
                    Id = Guid.NewGuid(),
                    SummaryId = existingSummary.Id,
                    Action = "TIMELINE_RECONSTRUCTED",
                    Field = $"Daily_{record.Date:yyyyMMdd}",
                    OldValue = oldSnapshot,
                    NewValue = $"Worked:{record.WorkedMinutes}m,PaidBreak:{record.PaidBreakMinutes}m,Unauth:{record.UnauthorizedAbsenceMinutes}m,AuthPaid:{record.AuthorizedPaidAbsenceMinutes}m,Payable:{record.PayableMinutes}m",
                    UserId = userId,
                    Reason = effectiveNotes,
                    Timestamp = utcNow
                });
            }
        }
        else
        {
            // Legacy/quick resolution path (also accepts PunchInTime/PunchOutTime & Notes aliases)
            var reqIn = request.CorrectedPunchIn ?? request.PunchInTime;
            var reqOut = request.CorrectedPunchOut ?? request.PunchOutTime;

            if (reqIn.HasValue)
                record.FirstPunchIn = reqIn.Value;

            if (reqOut.HasValue)
                record.LastPunchOut = reqOut.Value;

            if (record.FirstPunchIn.HasValue && record.LastPunchOut.HasValue)
            {
                var sessionInDt = record.Date.ToDateTime(record.FirstPunchIn.Value);
                var sessionOutDt = record.LastPunchOut.Value >= record.FirstPunchIn.Value
                    ? record.Date.ToDateTime(record.LastPunchOut.Value)
                    : record.Date.AddDays(1).ToDateTime(record.LastPunchOut.Value);
                var worked = Math.Max(0, (int)(sessionOutDt - sessionInDt).TotalMinutes);
                record.WorkedMinutes = worked;

                var shiftDuration = ctx.ResolvedShift.ShiftDurationMinutes > 0
                    ? ctx.ResolvedShift.ShiftDurationMinutes
                    : (record.Employee.ShiftDefinition?.ShiftDurationMinutes ?? 540);
                var effectiveNight = request.ApproveAsNightShift ?? (record.IsNightShift || ctx.ResolvedShift.IsOvernightShift);
                var eligibleWorked = AttendanceTimelineEvaluator.ComputeShiftWindowMinutes(
                    sessionInDt,
                    sessionOutDt,
                    record.Date.ToDateTime(ctx.ResolvedShift.ShiftStart),
                    !record.IsWeekend && !record.IsHoliday && shiftDuration > 0 && !(effectiveNight && !ctx.ResolvedShift.IsOvernightShift));
                record.OvertimeMinutes = Math.Max(0, eligibleWorked - shiftDuration);
                record.PayableMinutes = eligibleWorked + record.PaidBreakMinutes + record.AuthorizedPaidAbsenceMinutes;

                record.PunchTimelineJson = AttendanceTimelineEvaluator.SerializeTimeline([
                    new PunchTimelineItemDto
                    {
                        EventId = "manual-in",
                        Timestamp = record.Date.ToDateTime(record.FirstPunchIn.Value),
                        Direction = "IN",
                        Source = "ManualEdit",
                        IsManuallyAdded = reqIn.HasValue
                    },
                    new PunchTimelineItemDto
                    {
                        EventId = "manual-out",
                        Timestamp = record.LastPunchOut.Value >= record.FirstPunchIn.Value
                            ? record.Date.ToDateTime(record.LastPunchOut.Value)
                            : record.Date.AddDays(1).ToDateTime(record.LastPunchOut.Value),
                        Direction = "OUT",
                        Source = "ManualEdit",
                        IsManuallyAdded = reqOut.HasValue
                    }
                ]);
                record.TotalPunches = 2;
            }

            if (ctx.ResolvedShift.RosterAssignment != null && record.FirstPunchIn.HasValue)
            {
                var diff = (int)(record.FirstPunchIn.Value - ctx.ResolvedShift.RosterAssignment.ShiftStart).TotalMinutes;
                record.LateMinutes = diff > 15 ? diff : 0;
                if (ctx.ResolvedShift.RosterAssignment.IsOvernightShift)
                {
                    record.IsNightShift = true;
                    record.ShiftPayMultiplier = ctx.ResolvedShift.RosterAssignment.PayMultiplier;
                }
            }

            if (request.ApproveAsNightShift.HasValue)
            {
                record.IsNightShift = request.ApproveAsNightShift.Value;
                if (request.ApproveAsNightShift.Value)
                {
                    record.ShiftPayMultiplier = request.ApprovedMultiplier ?? 1.5m;
                    if (record.WorkedMinutes == 0)
                    {
                        record.WorkedMinutes = 840;
                        record.PayableMinutes = 840;
                    }
                }
            }

            if (request.ApproveOvertime.HasValue && !request.ApproveOvertime.Value)
            {
                record.OvertimeMinutes = 0;
                record.IsOvertimeApproved = false;
            }
            else if (request.ApproveOvertime == true || record.ShiftPayMultiplier != null)
            {
                record.IsOvertimeApproved = true;
            }

            record.HasManualTimelineOverride = true;
            record.IsBaseWageApproved = true;
            record.HasException = false;
            record.IsSinglePunchMissing = false;
            record.IsResolved = true;
            record.ResolvedBy = userId;
            record.ResolvedAt = utcNow;
            record.ResolutionNotes = string.IsNullOrWhiteSpace(effectiveNotes) ? request.ResolutionNotes : effectiveNotes;
            record.UpdatedAt = utcNow;
            record.UpdatedBy = userId;
        }

        await _context.SaveChangesAsync();

        // Immediately sync to monthly summary so numbers update on screen
        await SyncToMonthlySummaryInternalAsync(ym, userId, CancellationToken.None);

        return ApiResponse<DailyAttendanceResponse>.Ok(MapDailyToResponse(record));
    }

    public async Task<ApiResponse<List<BulkResolvePreviewItem>>> GetBulkResolvePreviewAsync(
        string monthYear,
        Guid? departmentId = null,
        Guid? employeeId = null,
        CancellationToken ct = default)
    {
        if (!DateTime.TryParse($"{monthYear}-01", out var date))
        {
            return ApiResponse<List<BulkResolvePreviewItem>>.Fail("Invalid monthYear format. Use YYYY-MM.");
        }

        var start = DateOnly.FromDateTime(date);
        var end = start.AddMonths(1).AddDays(-1);

        var query = _context.DailyAttendances
            .Include(d => d.Employee)
                .ThenInclude(e => e.Department)
            .Include(d => d.Employee)
                .ThenInclude(e => e.ShiftDefinition)
            .Where(d => d.Date >= start && d.Date <= end && d.IsSinglePunchMissing && !d.IsResolved);

        if (departmentId.HasValue)
            query = query.Where(d => d.Employee.DepartmentId == departmentId.Value);

        if (employeeId.HasValue)
            query = query.Where(d => d.EmployeeId == employeeId.Value);

        var unresolvedSinglePunches = await query
            .OrderBy(d => d.Date)
            .ThenBy(d => d.Employee.FullName)
            .ToListAsync(ct);

        if (unresolvedSinglePunches.Count == 0)
        {
            return ApiResponse<List<BulkResolvePreviewItem>>.Ok([]);
        }

        var empIds = unresolvedSinglePunches.Select(d => d.EmployeeId).Distinct().ToList();
        var rosterAssignments = await _context.ShiftRosterAssignments
            .Where(r => r.Date >= start && r.Date <= end && empIds.Contains(r.EmployeeId))
            .ToDictionaryAsync(r => (r.EmployeeId, r.Date), ct);

        var previewItems = new List<BulkResolvePreviewItem>();

        foreach (var record in unresolvedSinglePunches)
        {
            var hasRoster = rosterAssignments.TryGetValue((record.EmployeeId, record.Date), out var roster);
            TimeOnly suggestedOut;
            string source;
            bool isNight = record.IsNightShift;
            decimal proposedMultiplier = 1.0m;

            if (hasRoster && roster != null)
            {
                suggestedOut = roster.ShiftEnd;
                source = "ROSTER_SHIFT_END";
                isNight = roster.IsOvernightShift;
                proposedMultiplier = roster.PayMultiplier;
            }
            else
            {
                var empShift = record.Employee.ShiftDefinition;
                if (record.FirstPunchIn.HasValue && record.FirstPunchIn.Value.Hour >= 16)
                {
                    // Evening punch in without roster -> suggested overnight shift end at 08:00
                    suggestedOut = new TimeOnly(8, 0);
                    source = "DEFAULT_NIGHT_END";
                    isNight = true;
                    proposedMultiplier = 1.5m;
                }
                else
                {
                    suggestedOut = empShift?.ShiftEnd ?? new TimeOnly(17, 0);
                    source = "DEFAULT_SHIFT_END";
                    isNight = false;
                    proposedMultiplier = 1.0m;
                }
            }

            int computedWorkedMinutes = 0;
            if (record.FirstPunchIn.HasValue)
            {
                var diff = (int)(suggestedOut.ToTimeSpan() - record.FirstPunchIn.Value.ToTimeSpan()).TotalMinutes;
                if (diff < 0) diff += 1440;
                computedWorkedMinutes = Math.Max(0, diff);
            }

            previewItems.Add(new BulkResolvePreviewItem
            {
                DailyAttendanceId = record.Id,
                EmployeeId = record.EmployeeId,
                EmployeeCode = record.Employee.Code,
                EmployeeName = record.Employee.FullName,
                DepartmentName = record.Employee.Department?.Name,
                Date = record.Date,
                RecordedPunchIn = record.FirstPunchIn,
                SuggestedPunchOut = suggestedOut,
                SuggestedSource = source,
                ComputedWorkedMinutes = computedWorkedMinutes,
                IsNightShift = isNight,
                ProposedMultiplier = proposedMultiplier
            });
        }

        return ApiResponse<List<BulkResolvePreviewItem>>.Ok(previewItems);
    }

    public async Task<ApiResponse<int>> BulkResolveExceptionsAsync(
        BulkResolveExceptionsRequest request,
        string userId,
        CancellationToken ct = default)
    {
        if (request.DailyAttendanceIds.Count == 0)
        {
            return ApiResponse<int>.Fail("No attendance records provided for bulk resolution.");
        }

        var records = await _context.DailyAttendances
            .Include(d => d.Employee)
                .ThenInclude(e => e.ShiftDefinition)
            .Where(d => request.DailyAttendanceIds.Contains(d.Id))
            .ToListAsync(ct);

        if (records.Count == 0)
        {
            return ApiResponse<int>.Fail("No matching attendance records found.");
        }

        // Enforce payroll lock before resolving any exceptions
        var monthYears = records.Select(r => r.Date.ToString("yyyy-MM")).Distinct().ToList();
        var lockedRuns = await _context.PayrollRuns
            .AsNoTracking()
            .Where(r => monthYears.Contains(r.MonthYear) &&
                        (r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid))
            .Select(r => new { r.MonthYear, r.DepartmentCategory })
            .ToListAsync(ct);

        foreach (var rec in records)
        {
            var ym = rec.Date.ToString("yyyy-MM");
            var cat = rec.Employee.Category;
            if (lockedRuns.Any(r => r.MonthYear == ym &&
                (string.IsNullOrEmpty(r.DepartmentCategory) ||
                 string.Equals(r.DepartmentCategory, cat, StringComparison.OrdinalIgnoreCase))))
            {
                return ApiResponse<int>.Fail($"Cannot bulk-resolve attendance: payroll run for '{ym}' ({cat}) is Approved or Paid.");
            }
        }

        var dates = records.Select(r => r.Date).Distinct().ToList();
        var minDate = dates.Min();
        var maxDate = dates.Max();
        var empIds = records.Select(r => r.EmployeeId).Distinct().ToList();

        var rosterAssignments = await _context.ShiftRosterAssignments
            .Where(r => r.Date >= minDate && r.Date <= maxDate && empIds.Contains(r.EmployeeId))
            .ToDictionaryAsync(r => (r.EmployeeId, r.Date), ct);

        int resolvedCount = 0;

        foreach (var record in records)
        {
            var hasRoster = rosterAssignments.TryGetValue((record.EmployeeId, record.Date), out var roster);
            TimeOnly punchOut;

            if (request.UseRosterShiftEndIfAvailable && hasRoster && roster != null)
            {
                punchOut = roster.ShiftEnd;
                record.IsNightShift = roster.IsOvernightShift;
                if (request.ApproveOvertimePremium)
                {
                    record.ShiftPayMultiplier = roster.PayMultiplier;
                    record.IsOvertimeApproved = true;
                }
                else
                {
                    record.PendingPayMultiplier = roster.PayMultiplier;
                    record.IsOvertimeApproved = false;
                }
            }
            else if (request.DefaultSuggestedPunchOut.HasValue)
            {
                punchOut = request.DefaultSuggestedPunchOut.Value;
                if (request.ApproveOvertimePremium)
                {
                    record.ShiftPayMultiplier = request.ApprovedMultiplier;
                    record.IsOvertimeApproved = true;
                }
                else
                {
                    record.PendingPayMultiplier = request.ApprovedMultiplier;
                    record.IsOvertimeApproved = false;
                }
            }
            else
            {
                if (record.FirstPunchIn.HasValue && record.FirstPunchIn.Value.Hour >= 16)
                {
                    punchOut = new TimeOnly(8, 0);
                    record.IsNightShift = true;
                }
                else
                {
                    punchOut = record.Employee.ShiftDefinition?.ShiftEnd ?? new TimeOnly(17, 0);
                }

                if (request.ApproveOvertimePremium)
                {
                    record.ShiftPayMultiplier = request.ApprovedMultiplier;
                    record.IsOvertimeApproved = true;
                }
                else
                {
                    record.PendingPayMultiplier = request.ApprovedMultiplier;
                    record.IsOvertimeApproved = false;
                }
            }

            int eligibleWorked = record.WorkedMinutes;
            if (!record.FirstPunchIn.HasValue && record.LastPunchOut.HasValue)
            {
                // Missing morning check-in (employee checked out in evening)
                var shiftStart = hasRoster && roster != null
                    ? roster.ShiftStart
                    : (record.Employee.ShiftDefinition?.ShiftStart ?? new TimeOnly(8, 0));
                record.FirstPunchIn = shiftStart;
                var diff = (int)(record.LastPunchOut.Value.ToTimeSpan() - shiftStart.ToTimeSpan()).TotalMinutes;
                if (diff < 0) diff += 1440;
                record.WorkedMinutes = Math.Max(0, diff);
                eligibleWorked = record.WorkedMinutes;

                var shiftDuration = hasRoster && roster != null
                    ? roster.ShiftDurationMinutes
                    : (record.Employee.ShiftDefinition?.ShiftDurationMinutes ?? 540);

                if (eligibleWorked > shiftDuration)
                {
                    record.OvertimeMinutes = eligibleWorked - shiftDuration;
                }
            }
            else
            {
                // Missing evening check-out (employee checked in in morning)
                record.LastPunchOut = punchOut;
                if (record.FirstPunchIn.HasValue)
                {
                    var sessionInDt = record.Date.ToDateTime(record.FirstPunchIn.Value);
                    var sessionOutDt = punchOut >= record.FirstPunchIn.Value
                        ? record.Date.ToDateTime(punchOut)
                        : record.Date.AddDays(1).ToDateTime(punchOut);
                    record.WorkedMinutes = Math.Max(0, (int)(sessionOutDt - sessionInDt).TotalMinutes);

                    var shiftStart = hasRoster && roster != null
                        ? roster.ShiftStart
                        : (record.Employee.ShiftDefinition?.ShiftStart ?? new TimeOnly(8, 0));
                    var shiftDuration = hasRoster && roster != null
                        ? roster.ShiftDurationMinutes
                        : (record.Employee.ShiftDefinition?.ShiftDurationMinutes ?? 540);
                    bool isRosterOrDefOvernight = (hasRoster && roster != null && roster.IsOvernightShift)
                        || (record.Employee.ShiftDefinition?.IsOvernightShift ?? false);

                    eligibleWorked = AttendanceTimelineEvaluator.ComputeShiftWindowMinutes(
                        sessionInDt,
                        sessionOutDt,
                        record.Date.ToDateTime(shiftStart),
                        !record.IsWeekend && !record.IsHoliday && shiftDuration > 0 && !(record.IsNightShift && !isRosterOrDefOvernight));

                    if (eligibleWorked > shiftDuration)
                    {
                        record.OvertimeMinutes = eligibleWorked - shiftDuration;
                    }
                }
            }

            record.PayableMinutes = eligibleWorked + record.PaidBreakMinutes + record.AuthorizedPaidAbsenceMinutes;
            record.IsBaseWageApproved = request.ApproveBaseWage;
            record.HasException = false;
            record.IsSinglePunchMissing = false;
            record.IsResolved = true;
            record.ResolvedBy = userId;
            record.ResolvedAt = DateTime.UtcNow;
            record.ResolutionNotes = string.IsNullOrWhiteSpace(request.SupervisorNotes)
                ? $"Bulk resolved with punch out {punchOut:HH:mm}."
                : request.SupervisorNotes;
            record.UpdatedAt = DateTime.UtcNow;
            record.UpdatedBy = userId;

            resolvedCount++;
        }

        await _context.SaveChangesAsync(ct);

        var affectedMonths = records.Select(r => r.Date.ToString("yyyy-MM")).Distinct();
        foreach (var m in affectedMonths)
        {
            await SyncToMonthlySummaryInternalAsync(m, userId, ct);
        }

        return ApiResponse<int>.Ok(resolvedCount);
    }

    public async Task<ApiResponse<int>> SyncToMonthlySummaryAsync(string monthYear, string userId)
    {
        return await SyncToMonthlySummaryInternalAsync(monthYear, userId, CancellationToken.None);
    }

    public async Task<ApiResponse<int>> RecalculateAttendanceAsync(
        string monthYear,
        Guid? employeeId = null,
        string? userId = null,
        CancellationToken ct = default)
    {
        if (!DateTime.TryParse($"{monthYear}-01", out var monthStartDt))
        {
            return ApiResponse<int>.Fail("Invalid monthYear format. Use YYYY-MM.");
        }

        var start = DateOnly.FromDateTime(monthStartDt);
        var end = start.AddMonths(1).AddDays(-1);

        // Include 1 day before and 1 day after to capture boundary overnight shifts
        var queryStartDt = start.AddDays(-1).ToDateTime(TimeOnly.MinValue);
        var queryEndDt = end.AddDays(2).ToDateTime(TimeOnly.MinValue);

        // 1. Fetch active employees
        var empQuery = _context.Employees
            .Include(e => e.ShiftDefinition)
            .Include(e => e.Department)
            .Where(e => e.Status == "Active");

        if (employeeId.HasValue)
        {
            empQuery = empQuery.Where(e => e.Id == employeeId.Value);
        }

        var activeEmployees = await empQuery.ToListAsync(ct);
        if (activeEmployees.Count == 0)
        {
            return ApiResponse<int>.Ok(0, "No active employees found to recalculate.");
        }

        var targetEmpIds = activeEmployees.Select(e => e.Id).ToList();

        // Check payroll lock before modifying any DailyAttendance records
        var lockedRuns = await _context.PayrollRuns
            .AsNoTracking()
            .Where(r => r.MonthYear == monthYear &&
                        (r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid))
            .Select(r => r.DepartmentCategory)
            .ToListAsync(ct);

        if (lockedRuns.Any(c => string.IsNullOrEmpty(c)))
        {
            return ApiResponse<int>.Fail($"Cannot recalculate attendance: payroll run for '{monthYear}' is Approved or Paid.");
        }

        if (employeeId.HasValue)
        {
            var singleCategory = activeEmployees[0].Category;
            if (lockedRuns.Any(c => string.Equals(c, singleCategory, StringComparison.OrdinalIgnoreCase)))
            {
                return ApiResponse<int>.Fail($"Cannot recalculate attendance: payroll run for '{monthYear}' ({singleCategory}) is Approved or Paid.");
            }
        }
        else if (lockedRuns.Count > 0)
        {
            var lockedCats = lockedRuns.Where(c => !string.IsNullOrEmpty(c)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            activeEmployees = activeEmployees.Where(e => !lockedCats.Contains(e.Category)).ToList();
            targetEmpIds = activeEmployees.Select(e => e.Id).ToList();
            if (targetEmpIds.Count == 0)
            {
                return ApiResponse<int>.Fail($"Cannot recalculate attendance: all active categories for '{monthYear}' are locked by Approved or Paid payroll runs.");
            }
        }

        // 2. Fetch raw punch logs in the date range
        var rawLogs = await _context.RawPunchLogs
            .Where(p => p.EmployeeId.HasValue && targetEmpIds.Contains(p.EmployeeId.Value) &&
                        p.PunchTimestamp >= queryStartDt && p.PunchTimestamp < queryEndDt)
            .ToListAsync(ct);

        // Self-heal any unmapped punches matching target employees
        var deviceMap = activeEmployees
            .Where(e => !string.IsNullOrWhiteSpace(e.BiometricDeviceId))
            .GroupBy(e => e.BiometricDeviceId!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var codeMap = activeEmployees
            .GroupBy(e => e.Code.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var unmappedLogs = await _context.RawPunchLogs
            .Where(p => !p.EmployeeId.HasValue && p.PunchTimestamp >= queryStartDt && p.PunchTimestamp < queryEndDt)
            .ToListAsync(ct);

        foreach (var p in unmappedLogs)
        {
            if (deviceMap.TryGetValue(p.BiometricDeviceId.Trim(), out var emp) ||
                codeMap.TryGetValue(p.BiometricDeviceId.Trim(), out emp))
            {
                p.EmployeeId = emp.Id;
                if (targetEmpIds.Contains(emp.Id))
                {
                    rawLogs.Add(p);
                }
            }
        }

        // 3. Load shifts, holidays, and latest roster assignments
        var shifts = await _context.ShiftDefinitions.ToListAsync(ct);
        var holidays = await _context.CompanyCalendarHolidays.ToListAsync(ct);
        var rosterAssignments = await _context.ShiftRosterAssignments
            .Where(r => targetEmpIds.Contains(r.EmployeeId) && r.Date >= start.AddDays(-1) && r.Date <= end.AddDays(1))
            .ToListAsync(ct);

        // 4. Run shift pairing engine
        var rules = await _rulesProvider.GetRulesAsync(ct);

        // 4. Run shift pairing engine
        var recomputedRecords = _pairingEngine.PairAndComputeDailyAttendance(
            rawLogs,
            activeEmployees,
            shifts,
            holidays,
            $"RECALC_{DateTime.UtcNow.Ticks}",
            userId ?? "system",
            rosterAssignments,
            rules);

        // Filter to target month
        var monthRecords = recomputedRecords
            .Where(d => d.Date >= start && d.Date <= end)
            .ToList();

        // 5. Upsert into DailyAttendance
        var existingDailies = await _context.DailyAttendances
            .Where(d => targetEmpIds.Contains(d.EmployeeId) && d.Date >= start && d.Date <= end)
            .ToDictionaryAsync(d => (d.EmployeeId, d.Date), ct);

        foreach (var daily in monthRecords)
        {
            if (existingDailies.TryGetValue((daily.EmployeeId, daily.Date), out var existing))
            {
                if (existing.Source == "MANUAL" || existing.IsResolved || existing.HasManualTimelineOverride)
                {
                    // Preserve supervisor's manual punch corrections, timeline reconstructions, & manual records
                    continue;
                }
                else
                {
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
                    existing.IsExcusedPostNightRest = daily.IsExcusedPostNightRest;
                    existing.ShiftPayMultiplier = daily.ShiftPayMultiplier;
                    existing.IsBaseWageApproved = daily.IsBaseWageApproved;
                    existing.IsOvertimeApproved = daily.IsOvertimeApproved;
                    existing.PendingOvertimeMinutes = daily.PendingOvertimeMinutes;
                    existing.PendingPayMultiplier = daily.PendingPayMultiplier;
                    existing.HasException = daily.HasException;
                    existing.IsSinglePunchMissing = daily.IsSinglePunchMissing;
                    existing.ExceptionType = daily.ExceptionType;
                    existing.ResolutionNotes = daily.ResolutionNotes;
                    existing.PunchTimelineJson = daily.PunchTimelineJson;
                    existing.MidShiftIntervalsJson = daily.MidShiftIntervalsJson;
                    existing.HasManualTimelineOverride = daily.HasManualTimelineOverride;
                    existing.UpdatedAt = DateTime.UtcNow;
                    existing.UpdatedBy = userId ?? "system";
                }
            }
            else
            {
                _context.DailyAttendances.Add(daily);
            }
        }

        await _context.SaveChangesAsync(ct);

        // 6. Sync monthly summaries
        await SyncToMonthlySummaryInternalAsync(monthYear, userId ?? "system", ct);

        return ApiResponse<int>.Ok(monthRecords.Count, $"Successfully recalculated {monthRecords.Count} daily attendance records for {monthYear}.");
    }

    private async Task<ApiResponse<int>> SyncToMonthlySummaryInternalAsync(
        string monthYear,
        string userId,
        CancellationToken ct = default)
    {
        if (!DateTime.TryParse($"{monthYear}-01", out var date))
        {
            return ApiResponse<int>.Fail("Invalid monthYear format. Use YYYY-MM.");
        }

        // Check payroll lock (respecting category scope)
        var lockedRuns = await _context.PayrollRuns
            .AsNoTracking()
            .Where(r => r.MonthYear == monthYear && (r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid))
            .Select(r => r.DepartmentCategory)
            .ToListAsync(ct);
        if (lockedRuns.Any(c => string.IsNullOrEmpty(c)))
        {
            return ApiResponse<int>.Ok(0, $"Monthly attendance summary synchronization skipped for {monthYear} because payroll is approved/finalized for this period.");
        }
        var lockedCategories = lockedRuns.Where(c => !string.IsNullOrEmpty(c)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var start = DateOnly.FromDateTime(date);
        var end = start.AddMonths(1).AddDays(-1);

        // Load all active employees and their active contracts
        var activeEmployees = await _context.Employees
            .Include(e => e.Contracts.Where(c => c.IsActive))
            .Where(e => e.Status == "Active")
            .ToListAsync(ct);

        // Load calendar holidays & configured weekly-off policy (no hardcoded Sundays)
        var calendarHolidays = await _context.CompanyCalendarHolidays
            .Where(h => (h.Date >= start && h.Date <= end) || h.IsRecurringYearly || (h.RestDayOfWeek != null && h.Date == default))
            .ToListAsync(ct);

        var holidayDates = calendarHolidays
            .Where(h => (h.Date >= start && h.Date <= end) || (h.IsRecurringYearly && h.Date.Month == start.Month))
            .Select(h => new DateOnly(start.Year, h.Date.Month, h.Date.Day))
            .ToHashSet();
        var defaultWeeklyOff = calendarHolidays.FirstOrDefault(h => h.RestDayOfWeek != null && h.Date == default)?.RestDayOfWeek ?? DayOfWeek.Sunday;

        // Load duty roster assignments for target month
        var rosterAssignments = await _context.ShiftRosterAssignments
            .Where(r => r.Date >= start && r.Date <= end)
            .ToListAsync(ct);
        var rosterLookup = rosterAssignments.ToLookup(r => (r.EmployeeId, r.Date));

        // Load all daily records for this month
        var dailyRecords = await _context.DailyAttendances
            .Where(d => d.Date >= start && d.Date <= end)
            .ToListAsync(ct);

        if (dailyRecords.Count == 0)
        {
            return ApiResponse<int>.Fail($"No daily attendance records found for {monthYear}. Please import biometric data first.");
        }

        var grouped = dailyRecords.GroupBy(d => d.EmployeeId).ToDictionary(g => g.Key, g => g.ToList());
        var existingSummaries = (await _context.AttendanceSummaries
            .Where(s => s.MonthYear == monthYear)
            .ToListAsync(ct))
            .GroupBy(s => s.EmployeeId)
            .ToDictionary(g => g.Key, g => g.First());

        var updatedCount = 0;

        foreach (var emp in activeEmployees)
        {
            if (lockedCategories.Contains(emp.Category))
            {
                continue;
            }

            var activeContract = emp.Contracts.FirstOrDefault(c => c.IsActive);
            var defaultNightMins = activeContract?.NightShiftMinutes ?? 840;

            int daysPresent = 0;
            int pendingExceptions = 0;
            int absentDays = 0;
            int weeklyOffDays = 0;
            int holidayDays = 0;
            int lateMinutes = 0;
            int overtimeMinutes = 0;
            int unauthorizedAbsenceMinutes = 0;
            int authorizedPaidAbsenceMinutes = 0;
            int totalPayableMinutes = 0;
            int nightShiftsCount = 0;
            int nightShiftMinutes = 0;
            int totalPendingOtMins = 0;
            int totalCalendarDays = (end.Day - start.Day + 1);

            if (grouped.TryGetValue(emp.Id, out var empDailies))
            {
                var empDailiesByDate = empDailies.GroupBy(d => d.Date).ToDictionary(g => g.Key, g => g.ToList());

                // Day-by-day independent calendar evaluation across all dates of the month
                for (var curr = start; curr <= end; curr = curr.AddDays(1))
                {
                    var isHoliday = holidayDates.Contains(curr);
                    var hasRoster = rosterLookup.Contains((emp.Id, curr));
                    var isScheduledWorkDay = (curr.DayOfWeek != defaultWeeklyOff && !isHoliday) || hasRoster;

                    if (!isScheduledWorkDay)
                    {
                        if (isHoliday)
                            holidayDays++;
                        else
                            weeklyOffDays++;

                        // Weekly off or holiday.
                        // If employee worked on this off day or holiday, credit as Present
                        if (empDailiesByDate.TryGetValue(curr, out var nonSchedDailies))
                        {
                            if (nonSchedDailies.Any(d => d.WorkedMinutes > 0 || (d.IsResolved && d.IsBaseWageApproved)))
                            {
                                daysPresent++;
                            }
                        }
                        continue;
                    }

                    if (empDailiesByDate.TryGetValue(curr, out var dailiesForDay))
                    {
                        if (dailiesForDay.Any(d => d.IsIncompleteShift))
                        {
                            pendingExceptions++;
                        }
                        else if (dailiesForDay.All(d => d.IsAbsent && !d.IsExcusedPostNightRest))
                        {
                            absentDays++;
                        }
                        else if (dailiesForDay.Any(d => d.WorkedMinutes > 0 || (d.IsResolved && d.IsBaseWageApproved)))
                        {
                            daysPresent++;
                        }
                        else if (dailiesForDay.Any(d => d.IsExcusedPostNightRest && !d.IsWeekend && curr.DayOfWeek != defaultWeeklyOff))
                        {
                            // Excused post-night rest falling on a scheduled working day counts as Present!
                            daysPresent++;
                        }
                    }
                    else
                    {
                        // Scheduled working day with ZERO punches and NO excused rest = TRUE ABSENT!
                        absentDays++;
                    }
                }

                lateMinutes = empDailies.Where(d => !d.IsAbsent).Sum(d => d.LateMinutes);
                overtimeMinutes = empDailies.Where(d => !d.IsAbsent).Sum(d => d.OvertimeMinutes);
                unauthorizedAbsenceMinutes = empDailies.Where(d => !d.IsAbsent).Sum(d => d.UnauthorizedAbsenceMinutes);
                authorizedPaidAbsenceMinutes = empDailies.Where(d => !d.IsAbsent).Sum(d => d.AuthorizedPaidAbsenceMinutes);
                totalPayableMinutes = empDailies.Where(d => !d.IsAbsent)
                    .Sum(d => d.PayableMinutes > 0
                        ? d.PayableMinutes
                        : d.WorkedMinutes + d.PaidBreakMinutes + d.AuthorizedPaidAbsenceMinutes);

                // Only night shifts with approved multiplier count towards active NightShiftMinutes
                nightShiftsCount = empDailies.Count(d => d.IsNightShift && (d.ShiftPayMultiplier != null || d.IsResolved || d.IsOvertimeApproved));
                nightShiftMinutes = empDailies
                    .Where(d => d.IsNightShift && (d.ShiftPayMultiplier != null || d.IsResolved || d.IsOvertimeApproved))
                    .Sum(d => d.WorkedMinutes);
                if (nightShiftMinutes == 0 && nightShiftsCount > 0)
                {
                    nightShiftMinutes = nightShiftsCount * defaultNightMins;
                }

                // Pending/unapproved night shifts & pending extra hours overtime go to pending
                var pendingNightMins = empDailies
                    .Where(d => d.IsNightShift && d.ShiftPayMultiplier == null && !d.IsResolved && !d.IsOvertimeApproved)
                    .Sum(d => d.WorkedMinutes);
                var pendingExtraOtMins = empDailies.Sum(d => d.PendingOvertimeMinutes);
                totalPendingOtMins = pendingNightMins + pendingExtraOtMins;
            }
            else
            {
                // Employee has no punch logs for this month: count all scheduled work days as absent
                for (var curr = start; curr <= end; curr = curr.AddDays(1))
                {
                    var isHoliday = holidayDates.Contains(curr);
                    var hasRoster = rosterLookup.Contains((emp.Id, curr));
                    var isScheduledWorkDay = (curr.DayOfWeek != defaultWeeklyOff && !isHoliday) || hasRoster;
                    if (!isScheduledWorkDay)
                    {
                        if (isHoliday) holidayDays++;
                        else weeklyOffDays++;
                    }
                    else
                    {
                        absentDays++;
                    }
                }
            }

            var payableDays = activeContract?.PayType == PayType.DailyWage
                ? (decimal)daysPresent
                : Math.Max(0m, (decimal)(totalCalendarDays - absentDays));

            var latestValuesDict = new Dictionary<string, object>
            {
                ["DaysPresent"] = (decimal)daysPresent,
                ["AbsentDays"] = (decimal)absentDays,
                ["WeeklyOffDays"] = weeklyOffDays,
                ["HolidayDays"] = holidayDays,
                ["TotalPayableDays"] = payableDays,
                ["TotalCalendarDays"] = totalCalendarDays,
                ["LateMinutes"] = lateMinutes,
                ["UnauthorizedAbsenceMinutes"] = unauthorizedAbsenceMinutes,
                ["AuthorizedPaidAbsenceMinutes"] = authorizedPaidAbsenceMinutes,
                ["TotalPayableMinutes"] = totalPayableMinutes,
                ["OvertimeHours"] = Math.Round((decimal)overtimeMinutes / 60m, 2),
                ["OvertimeMinutes"] = overtimeMinutes,
                ["NightShiftsCount"] = nightShiftsCount,
                ["NightShiftMinutes"] = nightShiftMinutes,
                ["PendingExceptionsCount"] = pendingExceptions,
                ["PendingOvertimeMinutes"] = totalPendingOtMins
            };
            var latestBiometricJson = JsonSerializer.Serialize(latestValuesDict);
            var utcNow = DateTime.UtcNow;

            if (!existingSummaries.TryGetValue(emp.Id, out var summary))
            {
                summary = new AttendanceSummary
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = emp.Id,
                    MonthYear = monthYear,
                    DaysPresent = daysPresent,
                    AbsentDays = absentDays,
                    WeeklyOffDays = weeklyOffDays,
                    HolidayDays = holidayDays,
                    TotalPayableDays = payableDays,
                    TotalCalendarDays = totalCalendarDays,
                    LateMinutes = lateMinutes,
                    UnauthorizedAbsenceMinutes = unauthorizedAbsenceMinutes,
                    AuthorizedPaidAbsenceMinutes = authorizedPaidAbsenceMinutes,
                    TotalPayableMinutes = totalPayableMinutes,
                    OvertimeMinutes = overtimeMinutes,
                    OvertimeHours = Math.Round((decimal)overtimeMinutes / 60m, 2),
                    NightShiftsCount = nightShiftsCount,
                    NightShiftMinutes = nightShiftMinutes,
                    PendingExceptionsCount = pendingExceptions,
                    PendingOvertimeMinutes = totalPendingOtMins,
                    OriginalBiometricValues = latestBiometricJson,
                    LatestBiometricValues = latestBiometricJson,
                    LastBiometricSyncAt = utcNow,
                    CreatedAt = utcNow,
                    CreatedBy = userId
                };
                _context.AttendanceSummaries.Add(summary);
                existingSummaries[emp.Id] = summary;
            }
            else
            {
                var overriddenFields = summary.GetOverriddenFieldsSet();
                bool protectOvertime = overriddenFields.Contains(nameof(summary.OvertimeHours)) ||
                                       overriddenFields.Contains(nameof(summary.OvertimeMinutes)) ||
                                       overriddenFields.Contains("OvertimeHours") ||
                                       overriddenFields.Contains("OvertimeMinutes");

                if (!overriddenFields.Contains(nameof(summary.DaysPresent)) && !overriddenFields.Contains("DaysPresent"))
                    summary.DaysPresent = daysPresent;

                if (!overriddenFields.Contains(nameof(summary.AbsentDays)) && !overriddenFields.Contains("AbsentDays"))
                    summary.AbsentDays = absentDays;

                summary.WeeklyOffDays = weeklyOffDays;
                summary.HolidayDays = holidayDays;
                summary.TotalCalendarDays = totalCalendarDays;
                summary.TotalPayableDays = activeContract?.PayType == PayType.DailyWage
                    ? summary.DaysPresent
                    : Math.Max(0m, (decimal)(totalCalendarDays - summary.AbsentDays));

                if (!overriddenFields.Contains(nameof(summary.LateMinutes)) && !overriddenFields.Contains("LateMinutes"))
                    summary.LateMinutes = lateMinutes;

                if (!overriddenFields.Contains(nameof(summary.UnauthorizedAbsenceMinutes)) && !overriddenFields.Contains("UnauthorizedAbsenceMinutes"))
                    summary.UnauthorizedAbsenceMinutes = unauthorizedAbsenceMinutes;

                summary.AuthorizedPaidAbsenceMinutes = authorizedPaidAbsenceMinutes;
                summary.TotalPayableMinutes = totalPayableMinutes;

                if (!protectOvertime)
                {
                    summary.OvertimeMinutes = overtimeMinutes;
                    summary.OvertimeHours = Math.Round((decimal)overtimeMinutes / 60m, 2);
                }

                if (!overriddenFields.Contains(nameof(summary.NightShiftsCount)) && !overriddenFields.Contains("NightShiftsCount"))
                    summary.NightShiftsCount = nightShiftsCount;

                if (!overriddenFields.Contains(nameof(summary.NightShiftMinutes)) && !overriddenFields.Contains("NightShiftMinutes"))
                    summary.NightShiftMinutes = nightShiftMinutes;

                summary.PendingExceptionsCount = pendingExceptions;
                summary.PendingOvertimeMinutes = totalPendingOtMins;

                if (string.IsNullOrEmpty(summary.OriginalBiometricValues))
                    summary.OriginalBiometricValues = latestBiometricJson;

                summary.LatestBiometricValues = latestBiometricJson;
                summary.LastBiometricSyncAt = utcNow;
                summary.UpdatedAt = utcNow;
                summary.UpdatedBy = userId;
            }

            updatedCount++;
        }

        if (updatedCount > 0)
        {
            await _context.SaveChangesAsync(ct);
        }

        return ApiResponse<int>.Ok(updatedCount);
    }

    private sealed record TimelineContext(
        AttendanceRulesDto Rules,
        ShiftPairingEngine.ResolvedShift ResolvedShift,
        bool IsDay2PostNightGate,
        List<RawPunchLog> RawPunches,
        decimal MinuteRate);

    private async Task<TimelineContext> BuildTimelineContextAsync(DailyAttendance record, CancellationToken ct)
    {
        var rules = await _rulesProvider.GetRulesAsync(ct);
        var shifts = await _context.ShiftDefinitions
            .AsNoTracking()
            .Where(s => s.IsActive)
            .ToListAsync(ct);

        var roster = await _context.ShiftRosterAssignments
            .AsNoTracking()
            .Where(r => r.EmployeeId == record.EmployeeId && r.Date == record.Date)
            .ToListAsync(ct);
        var rosterDict = roster.ToDictionary(r => (r.EmployeeId, r.Date));

        var resolvedShift = ShiftPairingEngine.ResolveShift(record.Employee, record.Date, rosterDict, shifts, rules);

        var prevDate = record.Date.AddDays(-1);
        var prevDaily = await _context.DailyAttendances
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.EmployeeId == record.EmployeeId && d.Date == prevDate, ct);
        bool isDay2PostNightGate = !resolvedShift.IsRoster && prevDaily != null &&
            ((prevDaily.WorkedMinutes >= 690) ||
             (prevDaily.IsNightShift && prevDaily.WorkedMinutes >= 600));

        var dayStart = record.Date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = record.Date.AddDays(1).ToDateTime(rules.MorningCutoffTime.AddMinutes(resolvedShift.MaxOvertimeMarginMinutes));

        var allRaw = await _context.RawPunchLogs
            .AsNoTracking()
            .Where(r => r.EmployeeId == record.EmployeeId &&
                        r.PunchTimestamp >= dayStart &&
                        r.PunchTimestamp <= dayEnd)
            .OrderBy(r => r.PunchTimestamp)
            .ToListAsync(ct);

        var persistedIds = AttendanceTimelineEvaluator.DeserializeTimeline(record.PunchTimelineJson)
            .Where(t => t.RawPunchLogId.HasValue)
            .Select(t => t.RawPunchLogId!.Value)
            .ToHashSet();

        var filteredRaw = allRaw
            .Where(r => persistedIds.Contains(r.Id) ||
                        DateOnly.FromDateTime(r.PunchTimestamp) == record.Date ||
                        record.IsNightShift ||
                        resolvedShift.IsOvernightShift)
            .ToList();

        var recordDateStart = record.Date.ToDateTime(TimeOnly.MinValue);
        var recordDateEnd = record.Date.ToDateTime(TimeOnly.MaxValue);
        var contract = await _context.EmployeeContracts
            .AsNoTracking()
            .Where(c => c.EmployeeId == record.EmployeeId &&
                        c.EffectiveFrom <= recordDateEnd &&
                        (c.EffectiveTo == null || c.EffectiveTo >= recordDateStart))
            .OrderByDescending(c => c.EffectiveFrom)
            .FirstOrDefaultAsync(ct)
            ?? await _context.EmployeeContracts
                .AsNoTracking()
                .Where(c => c.EmployeeId == record.EmployeeId && c.IsActive)
                .FirstOrDefaultAsync(ct);

        int daysInMonth = DateTime.DaysInMonth(record.Date.Year, record.Date.Month);
        decimal shiftHours = contract != null && contract.DailyShiftHours > 0
            ? contract.DailyShiftHours
            : (resolvedShift.ShiftDurationMinutes > 0 ? resolvedShift.ShiftDurationMinutes / 60m : 9m);
        decimal minuteRate = contract != null && shiftHours > 0 && daysInMonth > 0
            ? contract.BasicRate / (daysInMonth * shiftHours * 60m)
            : 0m;

        return new TimelineContext(rules, resolvedShift, isDay2PostNightGate, filteredRaw, minuteRate);
    }

    private async Task<List<PunchTimelineItemDto>> ResolveInitialTimelineAsync(
        DailyAttendance record,
        AttendanceRulesDto rules,
        CancellationToken ct)
    {
        var existing = AttendanceTimelineEvaluator.DeserializeTimeline(record.PunchTimelineJson);
        if (existing.Count > 0)
            return existing.OrderBy(t => t.Timestamp).ToList();

        var dayStart = record.Date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = record.Date.AddDays(1).ToDateTime(rules.MorningCutoffTime.AddMinutes(360));
        var raw = await _context.RawPunchLogs
            .AsNoTracking()
            .Where(r => r.EmployeeId == record.EmployeeId &&
                        !r.IsDuplicateFiltered &&
                        r.PunchTimestamp >= dayStart &&
                        r.PunchTimestamp <= dayEnd &&
                        (DateOnly.FromDateTime(r.PunchTimestamp) == record.Date || record.IsNightShift))
            .OrderBy(r => r.PunchTimestamp)
            .ToListAsync(ct);

        if (raw.Count > 0)
        {
            return AttendanceTimelineEvaluator.BuildInitialTimeline(raw);
        }

        // Legacy fallback from FirstPunchIn / LastPunchOut
        var list = new List<PunchTimelineItemDto>();
        if (record.FirstPunchIn.HasValue)
        {
            list.Add(new PunchTimelineItemDto
            {
                EventId = "legacy-in",
                Timestamp = record.Date.ToDateTime(record.FirstPunchIn.Value),
                OriginalTimestamp = record.Date.ToDateTime(record.FirstPunchIn.Value),
                Direction = "IN",
                OriginalDirection = "IN",
                Source = record.Source == "MANUAL" ? "ManualInsert" : "Biometric"
            });
        }
        if (record.LastPunchOut.HasValue)
        {
            var outDt = record.FirstPunchIn.HasValue && record.LastPunchOut.Value < record.FirstPunchIn.Value
                ? record.Date.AddDays(1).ToDateTime(record.LastPunchOut.Value)
                : record.Date.ToDateTime(record.LastPunchOut.Value);
            list.Add(new PunchTimelineItemDto
            {
                EventId = "legacy-out",
                Timestamp = outDt,
                OriginalTimestamp = outDt,
                Direction = "OUT",
                OriginalDirection = "OUT",
                Source = record.Source == "MANUAL" ? "ManualInsert" : "Biometric"
            });
        }
        return list;
    }

    private async Task<List<PunchTimelineItemDto>> EnrichWithOriginalRawMetadataAsync(
        List<PunchTimelineItemDto> items,
        Guid employeeId,
        CancellationToken ct)
    {
        var rawIds = items
            .Where(i => i.RawPunchLogId.HasValue)
            .Select(i => i.RawPunchLogId!.Value)
            .Distinct()
            .ToList();

        var rawMap = rawIds.Count > 0
            ? await _context.RawPunchLogs
                .AsNoTracking()
                .Where(r => r.EmployeeId == employeeId && rawIds.Contains(r.Id))
                .ToDictionaryAsync(r => r.Id, ct)
            : new Dictionary<Guid, RawPunchLog>();

        return items.Select((item, idx) =>
        {
            var eventId = string.IsNullOrWhiteSpace(item.EventId) ? $"tl-{idx}-{Guid.NewGuid():N}" : item.EventId;
            if (item.RawPunchLogId.HasValue && rawMap.TryGetValue(item.RawPunchLogId.Value, out var raw))
            {
                bool tsEdited = item.Timestamp != raw.PunchTimestamp;
                return item with
                {
                    EventId = eventId,
                    OriginalTimestamp = raw.PunchTimestamp,
                    Source = tsEdited ? "ManualEdit" : (string.IsNullOrWhiteSpace(item.Source) ? "Biometric" : item.Source),
                    IsManuallyAdded = false
                };
            }

            return item with
            {
                EventId = eventId,
                Source = item.IsManuallyAdded ? "ManualInsert" : (string.IsNullOrWhiteSpace(item.Source) ? "ManualInsert" : item.Source),
                IsManuallyAdded = true
            };
        }).ToList();
    }

    private async Task<(bool IsLocked, string? Reason)> CheckPayrollLockAsync(
        string monthYear,
        string? employeeCategory,
        CancellationToken ct)
    {
        var lockedRun = await _context.PayrollRuns
            .AsNoTracking()
            .Where(r => r.MonthYear == monthYear &&
                        (r.Status == PayrollRunStatus.Approved || r.Status == PayrollRunStatus.Paid) &&
                        (r.DepartmentCategory == null || r.DepartmentCategory == "" || r.DepartmentCategory == employeeCategory))
            .Select(r => new { r.Status, r.DepartmentCategory })
            .FirstOrDefaultAsync(ct);

        if (lockedRun == null)
            return (false, null);

        var scope = string.IsNullOrEmpty(lockedRun.DepartmentCategory) ? "All Categories" : lockedRun.DepartmentCategory;
        return (true, $"Payroll for {monthYear} ({scope}) is {lockedRun.Status} and locked against attendance edits.");
    }

    private static DailyAttendanceResponse MapDailyToResponse(DailyAttendance d) => new()
    {
        Id = d.Id,
        EmployeeId = d.EmployeeId,
        EmployeeCode = d.Employee.Code,
        EmployeeName = d.Employee.FullName,
        DepartmentName = d.Employee.Department?.Name,
        ShiftName = d.Employee.ShiftDefinition?.Name ?? "Standard Shift",
        Date = d.Date,
        FirstPunchIn = d.FirstPunchIn,
        LastPunchOut = d.LastPunchOut,
        TotalPunches = d.TotalPunches,
        LateMinutes = d.LateMinutes,
        EarlyLeaveMinutes = d.EarlyLeaveMinutes,
        WorkedMinutes = d.WorkedMinutes,
        PaidBreakMinutes = d.PaidBreakMinutes,
        UnauthorizedAbsenceMinutes = d.UnauthorizedAbsenceMinutes,
        AuthorizedPaidAbsenceMinutes = d.AuthorizedPaidAbsenceMinutes,
        PayableMinutes = d.PayableMinutes,
        OvertimeMinutes = d.OvertimeMinutes,
        IsNightShift = d.IsNightShift,
        IsAbsent = d.IsAbsent,
        IsWeekend = d.IsWeekend,
        IsHoliday = d.IsHoliday,
        IsExcusedPostNightRest = d.IsExcusedPostNightRest,
        ShiftPayMultiplier = d.ShiftPayMultiplier,
        IsBaseWageApproved = d.IsBaseWageApproved,
        IsOvertimeApproved = d.IsOvertimeApproved,
        PendingOvertimeMinutes = d.PendingOvertimeMinutes,
        PendingPayMultiplier = d.PendingPayMultiplier,
        HasException = d.HasException,
        IsSinglePunchMissing = d.IsSinglePunchMissing,
        ExceptionType = d.ExceptionType,
        IsResolved = d.IsResolved,
        ResolvedBy = d.ResolvedBy,
        ResolvedAt = d.ResolvedAt,
        ResolutionNotes = d.ResolutionNotes,
        HasManualTimelineOverride = d.HasManualTimelineOverride,
        TimelinePunches = AttendanceTimelineEvaluator.DeserializeTimeline(d.PunchTimelineJson),
        MidShiftIntervals = AttendanceTimelineEvaluator.DeserializeIntervals(d.MidShiftIntervalsJson),
        Source = d.Source
    };

    private static string FormatExceptionDescription(DailyAttendance d) => d.ExceptionType switch
    {
        "MISSING_CHECKOUT" => "Employee checked in without a recorded check-out scan.",
        "MISSING_CHECKIN" => "Employee checked out without a recorded check-in scan.",
        "ODD_PUNCH_SEQUENCE" => $"Odd biometric punch count ({d.TotalPunches} scans) — requires HR timeline verification.",
        "AMBIGUOUS_PUNCH_SEQUENCE" => "Short/mismatched punch pair detected (< min work session) — possible missed punch or double tap.",
        "MID_SHIFT_EXIT_REVIEW" => d.ResolutionNotes ?? "Mid-shift or break-overrun exit outside scheduled break requires HR review.",
        "EARLY_LEAVE_REVIEW" => d.ResolutionNotes ?? "Early departure prior to shift end requires HR review.",
        "UNSCHEDULED_NIGHT_SHIFT" => d.ResolutionNotes ?? "Overnight work recorded without duty roster assignment.",
        "SHIFT_MISMATCH" => d.ResolutionNotes ?? "Punches do not match scheduled shift hours.",
        "EXTRA_HOURS_OVERTIME" => d.ResolutionNotes ?? "Extra overtime hours pending supervisor sign-off.",
        _ => d.IsSinglePunchMissing
            ? "Single punch recorded. Missing punch time requires HR completion."
            : (d.ResolutionNotes ?? "Punch exception detected.")
    };
}
