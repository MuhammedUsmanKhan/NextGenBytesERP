using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services;

public sealed class ShiftPairingEngine : IShiftPairingEngine
{
    public readonly record struct ResolvedShift(
        string Name,
        TimeOnly ShiftStart,
        TimeOnly ShiftEnd,
        int ShiftDurationMinutes,
        int GraceLateMinutes,
        GraceDeductionMode GraceMode,
        bool IsOvernightShift,
        decimal PayMultiplier,
        bool ExcuseOverlappingDayShift,
        bool IsRoster,
        ShiftRosterAssignment? RosterAssignment,
        int EarlyArrivalMarginMinutes = 120,
        int LateArrivalMarginMinutes = 120,
        int EarlyDepartureMarginMinutes = 120,
        int MaxOvertimeMarginMinutes = 360,
        TimeOnly? BreakStart = null,
        TimeOnly? BreakEnd = null,
        bool? IsBreakPaid = null,
        IReadOnlyList<DayBreakScheduleItemDto>? BreakByDay = null);

    public List<DailyAttendance> PairAndComputeDailyAttendance(
        List<RawPunchLog> punches,
        List<Employee> employees,
        List<ShiftDefinition> shifts,
        List<CompanyCalendarHoliday> holidays,
        string importBatchId,
        string userId,
        List<ShiftRosterAssignment>? rosterAssignments = null,
        AttendanceRulesDto? rules = null)
    {
        var effectiveRules = rules ?? new AttendanceRulesDto();
        var result = new List<DailyAttendance>();
        var empDict = employees.ToDictionary(e => e.Id);

        // Index roster assignments by (EmployeeId, Date) and active department/default shifts once
        var rosterLookup = (rosterAssignments ?? [])
            .GroupBy(r => (r.EmployeeId, r.Date))
            .ToDictionary(g => g.Key, g => g.First());

        var activeDeptShifts = shifts
            .Where(s => s.IsActive && s.DepartmentId.HasValue)
            .GroupBy(s => s.DepartmentId!.Value)
            .ToDictionary(g => g.Key, g => g.First());
        var defaultActiveShift = shifts.FirstOrDefault(s => s.IsActive);

        // Group punches by EmployeeId (skip unmapped)
        var punchesByEmp = punches
            .Where(p => p.EmployeeId.HasValue)
            .GroupBy(p => p.EmployeeId!.Value);

        foreach (var empGroup in punchesByEmp)
        {
            var empId = empGroup.Key;
            if (!empDict.TryGetValue(empId, out var emp))
                continue;

            // Sort punches chronologically
            var sortedPunches = empGroup.OrderBy(p => p.PunchTimestamp).ToList();

            // Stage 1: Mark rapid duplicate scans within configured window
            var validPunches = new List<RawPunchLog>();
            RawPunchLog? lastAcceptedPunch = null;

            foreach (var punch in sortedPunches)
            {
                if (lastAcceptedPunch == null)
                {
                    punch.IsDuplicateFiltered = false;
                    validPunches.Add(punch);
                    lastAcceptedPunch = punch;
                }
                else
                {
                    var diffSeconds = (punch.PunchTimestamp - lastAcceptedPunch.PunchTimestamp).TotalSeconds;
                    if (diffSeconds < effectiveRules.DuplicateScanWindowSeconds)
                    {
                        punch.IsDuplicateFiltered = true;
                    }
                    else
                    {
                        punch.IsDuplicateFiltered = false;
                        validPunches.Add(punch);
                        lastAcceptedPunch = punch;
                    }
                }
            }

            if (validPunches.Count == 0)
                continue;

            // Stage 2: Bind punches to Shift Dates (Logical Work Date Model)
            var eveningDates = validPunches
                .Where(p => TimeOnly.FromDateTime(p.PunchTimestamp) >= effectiveRules.EveningCutoffTime)
                .Select(p => DateOnly.FromDateTime(p.PunchTimestamp))
                .ToHashSet();
            var morningCountsByDate = validPunches
                .Where(p => TimeOnly.FromDateTime(p.PunchTimestamp) < effectiveRules.MorningCutoffTime)
                .GroupBy(p => DateOnly.FromDateTime(p.PunchTimestamp))
                .ToDictionary(g => g.Key, g => g.Count());
            var punchesByShiftDate = new Dictionary<DateOnly, List<RawPunchLog>>();

            foreach (var punch in validPunches)
            {
                var ts = punch.PunchTimestamp;
                var time = TimeOnly.FromDateTime(ts);
                var punchDate = DateOnly.FromDateTime(ts);
                DateOnly targetShiftDate = punchDate;

                // Dynamic Shift Window Resolution:
                // Check if punch falls in the morning checkout window of yesterday's shift
                var prevDate = punchDate.AddDays(-1);
                var prevShift = ResolveShiftFast(emp, prevDate, rosterLookup, activeDeptShifts, defaultActiveShift, effectiveRules);

                if (punchesByShiftDate.TryGetValue(prevDate, out var prevAssignedPunches) && prevAssignedPunches.Count > 0)
                {
                    // Check if previous shift date has an open (unpaired) check-in OR
                    // scheduled overnight shift had a midnight break-out before shift end.
                    bool hasOpenPunch = prevAssignedPunches.Count % 2 != 0;
                    var lastPrevPunch = prevAssignedPunches[^1];
                    var lastPrevTime = TimeOnly.FromDateTime(lastPrevPunch.PunchTimestamp);
                    var prevShiftEndDt = punchDate.ToDateTime(prevShift.ShiftEnd);
                    var elapsedFromLastExitHours = (ts - lastPrevPunch.PunchTimestamp).TotalHours;

                    bool isNightBreakReturn = prevShift.IsOvernightShift && !hasOpenPunch &&
                        lastPrevPunch.PunchTimestamp < prevShiftEndDt.AddMinutes(-prevShift.EarlyDepartureMarginMinutes) &&
                        elapsedFromLastExitHours > 0 && elapsedFromLastExitHours <= 4.0 &&
                        ts <= prevShiftEndDt.AddMinutes(prevShift.MaxOvertimeMarginMinutes);

                    if (hasOpenPunch || isNightBreakReturn)
                    {
                        // Condition A: Is the previous open punch an overnight or continuous check-in?
                        bool isNightCheckin = false;
                        if (prevShift.IsOvernightShift)
                        {
                            // Scheduled overnight shift (roster or default overnight)
                            isNightCheckin = true;
                        }
                        else if (prevAssignedPunches.Count >= 3)
                        {
                            // Multi-session / continuous 24h duty: a prior session was completed,
                            // and this odd punch may be a continuous night shift check-in.
                            // K40 PunchState flags are untrusted across the pairing engine; guard purely by
                            // chronological Day-2 structure so we never steal a normal workday's lone morning IN
                            // when today has a single morning arrival plus an evening departure.
                            bool todayHasEveningPunch = eveningDates.Contains(punchDate);
                            int todayMorningCount = morningCountsByDate.GetValueOrDefault(punchDate);
                            bool safeOvernightCloseForDay2 = !todayHasEveningPunch || todayMorningCount >= 2;

                            var eveningDepartureWindow = prevShift.ShiftEnd.AddMinutes(-prevShift.EarlyDepartureMarginMinutes);
                            if (safeOvernightCloseForDay2 &&
                                (lastPrevTime >= effectiveRules.EveningCutoffTime || lastPrevTime >= eveningDepartureWindow))
                            {
                                isNightCheckin = true;
                            }
                        }
                        else
                        {
                            // Day-scheduled worker with a single punch on prevDate:
                            // Check if today also has an evening punch (normal consecutive day shifts)
                            bool todayHasEveningPunch = eveningDates.Contains(punchDate);

                            // Unscheduled night shift only if:
                            // 1. The previous punch was in night window (>= 20:00)
                            // 2. Today does NOT have an evening departure punch (today is not a day shift)
                            if (!todayHasEveningPunch && lastPrevTime >= new TimeOnly(20, 0))
                            {
                                isNightCheckin = true;
                            }
                        }

                        // Condition B: Elapsed time from check-in must be within allowed duration
                        double maxShiftDuration = prevShift.ShiftDurationMinutes > 0
                            ? (prevShift.ShiftDurationMinutes + prevShift.MaxOvertimeMarginMinutes) / 60.0
                            : effectiveRules.MaxShiftHours;
                        double allowedDurationHours = prevShift.IsOvernightShift
                            ? Math.Max(effectiveRules.MaxShiftHours, maxShiftDuration)
                            : (prevAssignedPunches.Count >= 3
                                ? Math.Max(effectiveRules.MaxShiftHours, 16.0)
                                : effectiveRules.MaxShiftHours);

                        var elapsedHours = (ts - lastPrevPunch.PunchTimestamp).TotalHours;
                        bool withinAllowedDuration = elapsedHours > 0 && elapsedHours <= allowedDurationHours;

                        // Condition C: Morning window check (before cutoff or within shift checkout overtime window)
                        bool inMorningWindow = time < effectiveRules.MorningCutoffTime
                            || (prevShift.IsOvernightShift && time <= prevShift.ShiftEnd.AddMinutes(prevShift.MaxOvertimeMarginMinutes));

                        if (isNightCheckin && withinAllowedDuration && inMorningWindow)
                        {
                            targetShiftDate = prevDate;
                        }
                    }
                }
                else
                {
                    // Afternoon/evening punch belongs to today's shift date
                    targetShiftDate = punchDate;
                }

                if (!punchesByShiftDate.TryGetValue(targetShiftDate, out var pList))
                {
                    pList = [];
                    punchesByShiftDate[targetShiftDate] = pList;
                }
                pList.Add(punch);
            }

            // Stage 3: Process each shift date
            foreach (var (shiftDate, dayPunches) in punchesByShiftDate)
            {
                var resolvedShift = ResolveShiftFast(emp, shiftDate, rosterLookup, activeDeptShifts, defaultActiveShift, effectiveRules);

                // Detect if prior shift date was an overnight / double-duty session (exclude normal 4-punch day lunch breaks)
                bool isPostNightGateShift = false;
                var prevDate = shiftDate.AddDays(-1);
                if (!resolvedShift.IsRoster && punchesByShiftDate.TryGetValue(prevDate, out var prevDayPunches) && prevDayPunches.Count > 0)
                {
                    var prevFirst = prevDayPunches.First().PunchTimestamp;
                    var prevLast = prevDayPunches.Last().PunchTimestamp;
                    if (prevLast.Date > prevFirst.Date ||
                        (prevDayPunches.Count >= 4 &&
                         prevLast.TimeOfDay >= effectiveRules.EveningCutoffTime.ToTimeSpan() &&
                         (prevLast - prevFirst).TotalHours >= 11.5))
                    {
                        isPostNightGateShift = true;
                    }
                }

                var daily = new DailyAttendance
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = empId,
                    Date = shiftDate,
                    TotalPunches = dayPunches.Count,
                    ImportBatchId = importBatchId,
                    Source = "DAT_IMPORT",
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = userId
                };

                // Calendar Rest / Holiday Checks
                var dayOfWeek = shiftDate.DayOfWeek;
                var isRestDay = dayOfWeek == DayOfWeek.Sunday;
                var matchingHoliday = holidays.FirstOrDefault(h => h.Date == shiftDate || (h.IsRecurringYearly && h.Date.Month == shiftDate.Month && h.Date.Day == shiftDate.Day));

                bool isHoliday = matchingHoliday != null;
                bool isWeekend = !isHoliday && isRestDay;

                var timeline = AttendanceTimelineEvaluator.BuildInitialTimeline(dayPunches);
                var eval = AttendanceTimelineEvaluator.Evaluate(
                    shiftDate,
                    resolvedShift,
                    effectiveRules,
                    timeline,
                    isWeekend: isWeekend,
                    isHoliday: isHoliday,
                    isDay2PostNightGate: isPostNightGateShift,
                    hasManualTimelineOverride: false);

                daily.FirstPunchIn = eval.FirstPunchIn;
                daily.LastPunchOut = eval.LastPunchOut;
                daily.TotalPunches = eval.TotalPunches;
                daily.WorkedMinutes = eval.WorkedMinutes;
                daily.PaidBreakMinutes = eval.PaidBreakMinutes;
                daily.LateMinutes = eval.LateMinutes;
                daily.EarlyLeaveMinutes = eval.EarlyLeaveMinutes;
                daily.UnauthorizedAbsenceMinutes = eval.UnauthorizedAbsenceMinutes;
                daily.AuthorizedPaidAbsenceMinutes = eval.AuthorizedPaidAbsenceMinutes;
                daily.PayableMinutes = eval.PayableMinutes;
                daily.OvertimeMinutes = eval.OvertimeMinutes;
                daily.IsNightShift = eval.IsNightShift;
                daily.IsAbsent = eval.IsAbsent;
                daily.IsWeekend = eval.IsWeekend;
                daily.IsHoliday = eval.IsHoliday;
                daily.IsExcusedPostNightRest = eval.IsExcusedPostNightRest;
                daily.HasException = eval.HasException;
                daily.IsSinglePunchMissing = eval.IsSinglePunchMissing;
                daily.ExceptionType = eval.ExceptionType;
                daily.IsBaseWageApproved = eval.IsBaseWageApproved;
                daily.IsOvertimeApproved = eval.IsOvertimeApproved;
                daily.PendingOvertimeMinutes = eval.PendingOvertimeMinutes;
                daily.ShiftPayMultiplier = eval.ShiftPayMultiplier;
                daily.PendingPayMultiplier = eval.PendingPayMultiplier;
                daily.PunchTimelineJson = AttendanceTimelineEvaluator.SerializeTimeline(eval.TimelinePunches);
                daily.MidShiftIntervalsJson = AttendanceTimelineEvaluator.SerializeIntervals(eval.MidShiftIntervals);
                daily.HasManualTimelineOverride = false;

                if (eval.ExceptionType is "MISSING_CHECKOUT" or "MISSING_CHECKIN" && eval.TotalPunches == 1)
                {
                    var loneTime = eval.FirstPunchIn ?? eval.LastPunchOut;
                    daily.ResolutionNotes = eval.ExceptionType == "MISSING_CHECKOUT"
                        ? $"Checked in at {loneTime:HH:mm} but missing check-out. Base wage held pending supervisor resolution."
                        : $"Checked out at {loneTime:HH:mm} but missing check-in. Base wage held pending supervisor resolution.";
                }
                else if (eval.ExceptionType == "ODD_PUNCH_SEQUENCE")
                {
                    daily.ResolutionNotes = $"Odd biometric sequence ({eval.TotalPunches} punches). Base wage held pending HR timeline resolution.";
                }
                else if (eval.ExceptionType == "AMBIGUOUS_PUNCH_SEQUENCE")
                {
                    daily.ResolutionNotes = "Suspicious short/mismatched biometric sequence detected (< min session threshold). Held pending HR timeline reconstruction.";
                }
                else if (eval.ExceptionType == "MID_SHIFT_EXIT_REVIEW")
                {
                    int pendingMins = eval.MidShiftIntervals.Where(i => i.Status == "PendingReview").Sum(i => i.ExcessMinutes);
                    daily.ResolutionNotes = $"Unscheduled mid-shift/break excess absence ({pendingMins} mins) pending HR review.";
                }
                else if (eval.ExceptionType == "EARLY_LEAVE_REVIEW")
                {
                    daily.ResolutionNotes = $"Early departure ({eval.EarlyLeaveMinutes} mins before shift end) pending HR review.";
                }
                else
                {
                    daily.ResolutionNotes = eval.SuggestedNotes;
                }

                result.Add(daily);
            }

            // Stage 4: Post-Night Rest — Roster-Controlled
            // Rest after night shifts is strictly governed by the Duty Roster.
            // If an employee should rest after a night shift, HR simply does not roster them on the following day.
            // The monthly attendance evaluation naturally treats unrostered days without punches as scheduled offs.
            // No synthetic DailyAttendance records are injected, preventing collisions with 24h continuous shifts.
        }

        // Stage 5: Optional Device-Gap Detection
        if (effectiveRules.DeviceGapThresholdPercentage > 0 && employees.Count >= 5)
        {
            var dates = result.Select(r => r.Date).Distinct().ToList();
            foreach (var date in dates)
            {
                var dayRecords = result.Where(r => r.Date == date).ToList();
                var missingInCount = dayRecords.Count(r => r.ExceptionType == "MISSING_CHECKIN");
                var missingOutCount = dayRecords.Count(r => r.ExceptionType == "MISSING_CHECKOUT");

                if ((decimal)missingInCount / employees.Count * 100m >= effectiveRules.DeviceGapThresholdPercentage)
                {
                    foreach (var rec in dayRecords.Where(r => r.ExceptionType == "MISSING_CHECKIN"))
                    {
                        rec.ExceptionType = "DEVICE_GAP";
                        rec.ResolutionNotes = $"Widespread device blackout: {missingInCount}/{employees.Count} employees missed morning check-in on {date:yyyy-MM-dd}.";
                    }
                }

                if ((decimal)missingOutCount / employees.Count * 100m >= effectiveRules.DeviceGapThresholdPercentage)
                {
                    foreach (var rec in dayRecords.Where(r => r.ExceptionType == "MISSING_CHECKOUT"))
                    {
                        rec.ExceptionType = "DEVICE_GAP";
                        rec.ResolutionNotes = $"Widespread device blackout: {missingOutCount}/{employees.Count} employees missed evening check-out on {date:yyyy-MM-dd}.";
                    }
                }
            }
        }

        return result;
    }

    private static ResolvedShift ResolveShiftFast(
        Employee emp,
        DateOnly date,
        Dictionary<(Guid, DateOnly), ShiftRosterAssignment> rosterLookup,
        Dictionary<Guid, ShiftDefinition> activeDeptShifts,
        ShiftDefinition? defaultActiveShift,
        AttendanceRulesDto rules)
    {
        if (rosterLookup.TryGetValue((emp.Id, date), out var roster))
        {
            return new ResolvedShift(
                roster.ShiftName,
                roster.ShiftStart,
                roster.ShiftEnd,
                roster.ShiftDurationMinutes,
                roster.GraceLateMinutes ?? rules.GraceLateMinutes,
                roster.GraceMode ?? rules.GraceMode,
                roster.IsOvernightShift,
                roster.PayMultiplier,
                roster.ExcuseOverlappingDayShift,
                IsRoster: true,
                RosterAssignment: roster,
                EarlyArrivalMarginMinutes: roster.EarlyArrivalMarginMinutes ?? rules.DefaultEarlyArrivalMarginMinutes,
                LateArrivalMarginMinutes: roster.LateArrivalMarginMinutes ?? rules.DefaultLateArrivalMarginMinutes,
                EarlyDepartureMarginMinutes: roster.EarlyDepartureMarginMinutes ?? rules.DefaultEarlyDepartureMarginMinutes,
                MaxOvertimeMarginMinutes: roster.MaxOvertimeMarginMinutes ?? rules.DefaultMaxOvertimeMarginMinutes,
                BreakStart: roster.BreakStart,
                BreakEnd: roster.BreakEnd,
                IsBreakPaid: roster.IsBreakPaid);
        }

        ShiftDefinition? deptShift = null;
        if (emp.ShiftDefinition == null && emp.DepartmentId.HasValue)
        {
            activeDeptShifts.TryGetValue(emp.DepartmentId.Value, out deptShift);
        }

        var baseShift = emp.ShiftDefinition ?? deptShift ?? defaultActiveShift;
        if (baseShift == null)
        {
            return ResolveShift(emp, date, rosterLookup, [], rules);
        }

        return FromShiftDefinition(baseShift, rules);
    }

    public static ResolvedShift ResolveShift(
        Employee emp,
        DateOnly date,
        Dictionary<(Guid, DateOnly), ShiftRosterAssignment> rosterLookup,
        List<ShiftDefinition> shifts,
        AttendanceRulesDto rules)
    {
        // 1. Roster Assignment takes highest precedence for that specific date
        if (rosterLookup.TryGetValue((emp.Id, date), out var roster))
        {
            return FromRosterAssignment(roster, rules);
        }

        // 2. Employee Individual Shift Override
        // 3. Department Shift
        // 4. Active Shift from system
        // 5. Code Fallback DefaultShift
        var baseShift = emp.ShiftDefinition
            ?? (emp.DepartmentId.HasValue ? shifts.FirstOrDefault(s => s.DepartmentId == emp.DepartmentId.Value && s.IsActive) : null)
            ?? shifts.FirstOrDefault(s => s.IsActive)
            ?? new ShiftDefinition
            {
                Name = "Default Shift (10h)",
                ShiftStart = new TimeOnly(8, 0),
                ShiftEnd = new TimeOnly(18, 0),
                ShiftDurationMinutes = 600,
                GraceLateMinutes = rules.GraceLateMinutes,
                GraceMode = rules.GraceMode,
                IsOvernightShift = false,
                NightShiftStart = new TimeOnly(18, 0),
                NightShiftEnd = new TimeOnly(6, 0),
                EarlyArrivalMarginMinutes = rules.DefaultEarlyArrivalMarginMinutes,
                LateArrivalMarginMinutes = rules.DefaultLateArrivalMarginMinutes,
                EarlyDepartureMarginMinutes = rules.DefaultEarlyDepartureMarginMinutes,
                MaxOvertimeMarginMinutes = rules.DefaultMaxOvertimeMarginMinutes
            };

        return FromShiftDefinition(baseShift, rules);
    }

    private static ResolvedShift FromRosterAssignment(ShiftRosterAssignment roster, AttendanceRulesDto rules) =>
        new(
            roster.ShiftName,
            roster.ShiftStart,
            roster.ShiftEnd,
            roster.ShiftDurationMinutes,
            roster.GraceLateMinutes ?? rules.GraceLateMinutes,
            roster.GraceMode ?? rules.GraceMode,
            roster.IsOvernightShift,
            roster.PayMultiplier,
            roster.ExcuseOverlappingDayShift,
            IsRoster: true,
            RosterAssignment: roster,
            EarlyArrivalMarginMinutes: roster.EarlyArrivalMarginMinutes ?? rules.DefaultEarlyArrivalMarginMinutes,
            LateArrivalMarginMinutes: roster.LateArrivalMarginMinutes ?? rules.DefaultLateArrivalMarginMinutes,
            EarlyDepartureMarginMinutes: roster.EarlyDepartureMarginMinutes ?? rules.DefaultEarlyDepartureMarginMinutes,
            MaxOvertimeMarginMinutes: roster.MaxOvertimeMarginMinutes ?? rules.DefaultMaxOvertimeMarginMinutes,
            BreakStart: roster.BreakStart,
            BreakEnd: roster.BreakEnd,
            IsBreakPaid: roster.IsBreakPaid);

    private static ResolvedShift FromShiftDefinition(ShiftDefinition baseShift, AttendanceRulesDto rules) =>
        new(
            baseShift.Name,
            baseShift.ShiftStart,
            baseShift.ShiftEnd,
            baseShift.ShiftDurationMinutes,
            baseShift.GraceLateMinutes ?? rules.GraceLateMinutes,
            baseShift.GraceMode ?? rules.GraceMode,
            baseShift.IsOvernightShift,
            PayMultiplier: 1.0m,
            ExcuseOverlappingDayShift: false,
            IsRoster: false,
            RosterAssignment: null,
            EarlyArrivalMarginMinutes: baseShift.EarlyArrivalMarginMinutes > 0 ? baseShift.EarlyArrivalMarginMinutes : rules.DefaultEarlyArrivalMarginMinutes,
            LateArrivalMarginMinutes: baseShift.LateArrivalMarginMinutes > 0 ? baseShift.LateArrivalMarginMinutes : rules.DefaultLateArrivalMarginMinutes,
            EarlyDepartureMarginMinutes: baseShift.EarlyDepartureMarginMinutes > 0 ? baseShift.EarlyDepartureMarginMinutes : rules.DefaultEarlyDepartureMarginMinutes,
            MaxOvertimeMarginMinutes: baseShift.MaxOvertimeMarginMinutes > 0 ? baseShift.MaxOvertimeMarginMinutes : rules.DefaultMaxOvertimeMarginMinutes,
            BreakStart: baseShift.BreakStart,
            BreakEnd: baseShift.BreakEnd,
            IsBreakPaid: baseShift.IsBreakPaid,
            BreakByDay: DayBreakScheduleHelper.Deserialize(baseShift.BreakByDayJson));

    public static int ComputeLateMinutes(TimeOnly punchIn, TimeOnly shiftStart, int graceMinutes, GraceDeductionMode graceMode)
    {
        if (punchIn <= shiftStart)
            return 0;

        var diff = (int)(punchIn - shiftStart).TotalMinutes;
        if (diff <= graceMinutes)
            return 0;

        return graceMode switch
        {
            GraceDeductionMode.DeductAllFromStart => diff,
            GraceDeductionMode.DeductExcessPastGrace => diff - graceMinutes,
            _ => diff
        };
    }
}
