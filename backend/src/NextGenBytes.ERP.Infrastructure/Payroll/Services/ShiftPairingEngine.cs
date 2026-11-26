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
        int MaxOvertimeMarginMinutes = 360);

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
                    // Check if previous shift date has an open (unpaired) check-in
                    bool hasOpenPunch = prevAssignedPunches.Count % 2 != 0;

                    if (hasOpenPunch)
                    {
                        var lastPrevPunch = prevAssignedPunches[^1];
                        var lastPrevTime = TimeOnly.FromDateTime(lastPrevPunch.PunchTimestamp);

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
                            // and this odd punch is a re-entry / night shift check-in.
                            var eveningDepartureWindow = prevShift.ShiftEnd.AddMinutes(-prevShift.EarlyDepartureMarginMinutes);
                            if (lastPrevTime >= effectiveRules.EveningCutoffTime || lastPrevTime >= eveningDepartureWindow)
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

                // Detect if prior shift date was an overnight double-duty session
                int effectiveShiftDuration = resolvedShift.ShiftDurationMinutes;
                bool isPostNightGateShift = false;
                var prevDate = shiftDate.AddDays(-1);
                if (!resolvedShift.IsRoster && punchesByShiftDate.TryGetValue(prevDate, out var prevDayPunches) && prevDayPunches.Count > 0)
                {
                    var prevFirst = prevDayPunches.First().PunchTimestamp;
                    var prevLast = prevDayPunches.Last().PunchTimestamp;
                    if (prevLast.Date > prevFirst.Date || prevDayPunches.Count >= 4)
                    {
                        // Factory Post-Night Gate Rule:
                        // 4 hours (08:00 to 12:00) serves as the presence gate to be marked PRESENT.
                        // Any work beyond 4 hours (240 mins) automatically credits as Overtime!
                        effectiveShiftDuration = 240; // 4 hours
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

                var firstPunch = dayPunches.First().PunchTimestamp;
                var lastPunch = dayPunches.Last().PunchTimestamp;

                var firstTime = TimeOnly.FromDateTime(firstPunch);
                var lastTime = TimeOnly.FromDateTime(lastPunch);

                daily.FirstPunchIn = firstTime;
                daily.LastPunchOut = lastTime;

                // Calendar Rest / Holiday Checks
                var dayOfWeek = shiftDate.DayOfWeek;
                var isRestDay = dayOfWeek == DayOfWeek.Sunday;
                var matchingHoliday = holidays.FirstOrDefault(h => h.Date == shiftDate || (h.IsRecurringYearly && h.Date.Month == shiftDate.Month && h.Date.Day == shiftDate.Day));

                if (matchingHoliday != null)
                {
                    daily.IsHoliday = true;
                }
                else if (isRestDay)
                {
                    daily.IsWeekend = true;
                }

                // Check for single punch day (Missing Checkout or Missing Checkin)
                if (dayPunches.Count == 1)
                {
                    daily.HasException = true;
                    daily.IsSinglePunchMissing = true;
                    daily.WorkedMinutes = 0;
                    daily.OvertimeMinutes = 0;
                    daily.IsAbsent = false; // A worked single-punch day is NOT an absence!
                    daily.IsBaseWageApproved = false;

                    var loneTime = TimeOnly.FromDateTime(dayPunches[0].PunchTimestamp);

                    if (loneTime < effectiveRules.MorningCutoffTime)
                    {
                        // Lone morning punch -> Checked in, missing checkout
                        daily.FirstPunchIn = loneTime;
                        daily.LastPunchOut = null;
                        daily.ExceptionType = "MISSING_CHECKOUT";
                        daily.ResolutionNotes = $"Checked in at {loneTime:HH:mm} but missing check-out. Base wage held pending supervisor resolution.";

                        // Late is computed ONLY from arrival time in In window
                        daily.LateMinutes = ComputeLateMinutes(loneTime, resolvedShift.ShiftStart, resolvedShift.GraceLateMinutes, resolvedShift.GraceMode);
                    }
                    else
                    {
                        // Lone evening punch -> Checked out, missing morning checkin
                        daily.FirstPunchIn = null;
                        daily.LastPunchOut = loneTime;
                        daily.ExceptionType = "MISSING_CHECKIN";
                        daily.ResolutionNotes = $"Checked out at {loneTime:HH:mm} but missing check-in. Base wage held pending supervisor resolution.";

                        // CRITICAL: Evening punch must NEVER produce ~600 late minutes!
                        daily.LateMinutes = 0;
                    }

                    if (resolvedShift.IsRoster)
                    {
                        daily.ShiftPayMultiplier = resolvedShift.PayMultiplier;
                        daily.IsNightShift = resolvedShift.IsOvernightShift;
                    }
                    else
                    {
                        daily.IsNightShift = resolvedShift.IsOvernightShift;
                    }

                    result.Add(daily);
                    continue;
                }

                // Paired session calculation (2 or more punches)
                int totalWorkedMinutes = 0;
                if (dayPunches.Count >= 4 && dayPunches.Count % 2 == 0)
                {
                    for (int i = 0; i < dayPunches.Count - 1; i += 2)
                    {
                        var sessionDuration = (int)(dayPunches[i + 1].PunchTimestamp - dayPunches[i].PunchTimestamp).TotalMinutes;
                        if (sessionDuration > 0)
                        {
                            totalWorkedMinutes += sessionDuration;
                        }
                    }
                }
                else
                {
                    totalWorkedMinutes = (int)(lastPunch - firstPunch).TotalMinutes;
                }

                daily.WorkedMinutes = Math.Max(0, totalWorkedMinutes);
                daily.IsBaseWageApproved = true;

                if (resolvedShift.IsRoster && resolvedShift.RosterAssignment != null)
                {
                    // --- Case A: SCHEDULED TEMPORARY SHIFT ---
                    daily.ShiftPayMultiplier = resolvedShift.PayMultiplier;
                    daily.IsNightShift = resolvedShift.IsOvernightShift;
                    daily.IsOvertimeApproved = true;

                    daily.LateMinutes = ComputeLateMinutes(firstTime, resolvedShift.ShiftStart, resolvedShift.GraceLateMinutes, resolvedShift.GraceMode);

                    // Check if punches exceed scheduled shift duration
                    if (daily.WorkedMinutes > resolvedShift.ShiftDurationMinutes)
                    {
                        var extraMins = daily.WorkedMinutes - resolvedShift.ShiftDurationMinutes;
                        if (extraMins > effectiveRules.OvertimeThresholdMinutes)
                        {
                            daily.OvertimeMinutes = extraMins;
                            daily.HasException = true;
                            daily.ExceptionType = "EXTRA_HOURS_OVERTIME";
                            daily.ResolutionNotes = $"Punched out {extraMins} mins after scheduled shift end ({resolvedShift.ShiftEnd:HH:mm}). Overtime pending supervisor sign-off.";
                            daily.IsOvertimeApproved = false;
                            daily.PendingOvertimeMinutes = extraMins;
                        }
                    }
                }
                else
                {
                    // --- Case B: BASELINE DAY SHIFT, OVERNIGHT SHIFT, OR UNSCHEDULED NIGHT SHIFT ---
                    
                    // Check if a night-scheduled employee punched strictly during daytime
                    if (resolvedShift.IsOvernightShift && firstTime < effectiveRules.MorningCutoffTime && lastTime >= effectiveRules.MorningCutoffTime && (lastPunch.Date == firstPunch.Date))
                    {
                        daily.IsNightShift = false;
                        daily.HasException = true;
                        daily.ExceptionType = "SHIFT_MISMATCH";
                        daily.ResolutionNotes = $"Employee was scheduled for overnight shift {resolvedShift.ShiftStart:HH:mm}-{resolvedShift.ShiftEnd:HH:mm} but punched in daytime {firstTime:HH:mm}-{lastTime:HH:mm}. Flagged for review.";
                        daily.IsOvertimeApproved = false;
                        daily.LateMinutes = 0;
                    }
                    else if (resolvedShift.IsOvernightShift)
                    {
                        // Scheduled overnight shift (employee override or department shift)
                        daily.IsNightShift = true;
                        daily.LateMinutes = ComputeLateMinutes(firstTime, resolvedShift.ShiftStart, resolvedShift.GraceLateMinutes, resolvedShift.GraceMode);

                        if (daily.WorkedMinutes > resolvedShift.ShiftDurationMinutes)
                        {
                            var extraMins = daily.WorkedMinutes - resolvedShift.ShiftDurationMinutes;
                            if (extraMins >= effectiveRules.OvertimeThresholdMinutes)
                            {
                                daily.OvertimeMinutes = extraMins;
                            }
                        }
                    }
                    else if (firstTime >= effectiveRules.EveningCutoffTime || firstTime < new TimeOnly(5, 0))
                    {
                        // Unscheduled Night Punch! Flag for supervisor approval
                        daily.IsNightShift = true;
                        daily.HasException = true;
                        daily.ExceptionType = "UNSCHEDULED_NIGHT_SHIFT";
                        daily.ResolutionNotes = "Overnight shift worked without prior duty roster assignment. Pending supervisor approval.";
                        daily.ShiftPayMultiplier = null; // Hold multiplier until supervisor approves
                        daily.PendingPayMultiplier = 1.5m;
                        daily.PendingOvertimeMinutes = daily.WorkedMinutes;
                        daily.IsOvertimeApproved = false;
                    }
                    else
                    {
                        // Standard daytime shift (or continuous multi-session day + night)
                        if (lastPunch.Date > firstPunch.Date || (dayPunches.Count >= 4 && lastPunch.TimeOfDay >= effectiveRules.EveningCutoffTime.ToTimeSpan()))
                        {
                            // Shift extended overnight across midnight or has an evening night session!
                            daily.IsNightShift = true;

                            if (!resolvedShift.IsRoster)
                            {
                                daily.HasException = true;
                                daily.ExceptionType = "UNSCHEDULED_NIGHT_SHIFT";
                                var dayIn = dayPunches[0].PunchTimestamp.ToString("HH:mm");
                                var dayOut = dayPunches.Count >= 2 ? dayPunches[1].PunchTimestamp.ToString("HH:mm") : "--:--";
                                var nightIn = dayPunches.Count >= 3 ? dayPunches[2].PunchTimestamp.ToString("HH:mm") : "--:--";
                                var nightOut = dayPunches.Count >= 4 ? dayPunches[3].PunchTimestamp.ToString("HH:mm") : lastTime.ToString("HH:mm");
                                daily.ResolutionNotes = $"Day: {dayIn} - {dayOut} | Night: {nightIn} - {nightOut}. Continuous double-duty / overnight shift worked without prior duty roster assignment. Pending supervisor approval.";
                                daily.ShiftPayMultiplier = null;
                                daily.PendingPayMultiplier = 1.5m;
                                daily.IsOvertimeApproved = false;
                            }
                        }
                        else
                        {
                            daily.IsNightShift = false;
                        }

                        daily.LateMinutes = ComputeLateMinutes(firstTime, resolvedShift.ShiftStart, resolvedShift.GraceLateMinutes, resolvedShift.GraceMode);

                        if (lastPunch.Date == firstPunch.Date && lastTime < resolvedShift.ShiftEnd && !isPostNightGateShift)
                        {
                            daily.EarlyLeaveMinutes = (int)(resolvedShift.ShiftEnd - lastTime).TotalMinutes;
                        }
                        else if (isPostNightGateShift && lastPunch.Date == firstPunch.Date && lastTime < resolvedShift.ShiftStart.AddMinutes(effectiveShiftDuration))
                        {
                            daily.EarlyLeaveMinutes = (int)(resolvedShift.ShiftStart.AddMinutes(effectiveShiftDuration) - lastTime).TotalMinutes;
                        }

                        if (isPostNightGateShift)
                        {
                            daily.ResolutionNotes = "Post-double-duty presence gate applied (4h base). Excess hours credited as Overtime.";
                        }

                        if (daily.IsHoliday || daily.IsWeekend)
                        {
                            daily.OvertimeMinutes = daily.WorkedMinutes;
                            if (!daily.IsOvertimeApproved)
                            {
                                daily.PendingOvertimeMinutes = daily.WorkedMinutes;
                            }
                        }
                        else if (daily.WorkedMinutes > effectiveShiftDuration)
                        {
                            var extraMins = daily.WorkedMinutes - effectiveShiftDuration;
                            if (extraMins >= effectiveRules.OvertimeThresholdMinutes)
                            {
                                daily.OvertimeMinutes = extraMins;
                                if (!daily.IsOvertimeApproved)
                                {
                                    daily.PendingOvertimeMinutes = extraMins;
                                }
                            }
                        }
                    }
                }

                if (dayPunches.Count >= 4 && string.IsNullOrEmpty(daily.ResolutionNotes))
                {
                    var dIn = dayPunches[0].PunchTimestamp.ToString("HH:mm");
                    var dOut = dayPunches[1].PunchTimestamp.ToString("HH:mm");
                    var nIn = dayPunches[2].PunchTimestamp.ToString("HH:mm");
                    var nOut = dayPunches[3].PunchTimestamp.ToString("HH:mm");
                    daily.ResolutionNotes = $"Day: {dIn} - {dOut} | Night: {nIn} - {nOut}";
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
                MaxOvertimeMarginMinutes: roster.MaxOvertimeMarginMinutes ?? rules.DefaultMaxOvertimeMarginMinutes);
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

        return new ResolvedShift(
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
            MaxOvertimeMarginMinutes: baseShift.MaxOvertimeMarginMinutes > 0 ? baseShift.MaxOvertimeMarginMinutes : rules.DefaultMaxOvertimeMarginMinutes);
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
                MaxOvertimeMarginMinutes: roster.MaxOvertimeMarginMinutes ?? rules.DefaultMaxOvertimeMarginMinutes);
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

        return new ResolvedShift(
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
            MaxOvertimeMarginMinutes: baseShift.MaxOvertimeMarginMinutes > 0 ? baseShift.MaxOvertimeMarginMinutes : rules.DefaultMaxOvertimeMarginMinutes);
    }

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
