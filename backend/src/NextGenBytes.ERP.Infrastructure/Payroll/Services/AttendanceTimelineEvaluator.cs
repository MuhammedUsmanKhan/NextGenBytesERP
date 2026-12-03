using System.Text.Json;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services;

public static class AttendanceTimelineEvaluator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public readonly record struct BreakWindow(DateTime StartDt, DateTime EndDt, bool IsPaid);

    public sealed record TimelineEvaluationResult
    {
        public bool IsValidSequence { get; init; } = true;
        public string? ValidationError { get; init; }

        public TimeOnly? FirstPunchIn { get; init; }
        public TimeOnly? LastPunchOut { get; init; }
        public DateTime? FirstPunchDateTime { get; init; }
        public DateTime? LastPunchDateTime { get; init; }
        public int TotalPunches { get; init; }

        public int WorkedMinutes { get; init; }
        public int PaidBreakMinutes { get; init; }
        public int LateMinutes { get; init; }
        public int EarlyLeaveMinutes { get; init; }
        public int UnauthorizedAbsenceMinutes { get; init; }
        public int AuthorizedPaidAbsenceMinutes { get; init; }
        public int PayableMinutes { get; init; }
        public int OvertimeMinutes { get; init; }

        public bool IsNightShift { get; init; }
        public bool IsAbsent { get; init; }
        public bool IsWeekend { get; init; }
        public bool IsHoliday { get; init; }
        public bool IsExcusedPostNightRest { get; init; }

        public bool HasException { get; init; }
        public bool IsSinglePunchMissing { get; init; }
        public string? ExceptionType { get; init; }
        public bool IsBaseWageApproved { get; init; }
        public bool IsOvertimeApproved { get; init; }
        public int PendingOvertimeMinutes { get; init; }
        public decimal? ShiftPayMultiplier { get; init; }
        public decimal? PendingPayMultiplier { get; init; }
        public string? SuggestedNotes { get; init; }

        public List<PunchTimelineItemDto> TimelinePunches { get; init; } = [];
        public List<MidShiftIntervalDto> MidShiftIntervals { get; init; } = [];
    }

    public static string SerializeTimeline(IEnumerable<PunchTimelineItemDto> items) =>
        JsonSerializer.Serialize(items, JsonOptions);

    public static List<PunchTimelineItemDto> DeserializeTimeline(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<PunchTimelineItemDto>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public static string SerializeIntervals(IEnumerable<MidShiftIntervalDto> items) =>
        JsonSerializer.Serialize(items, JsonOptions);

    public static List<MidShiftIntervalDto> DeserializeIntervals(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<MidShiftIntervalDto>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public static List<PunchTimelineItemDto> BuildInitialTimeline(IReadOnlyList<RawPunchLog> punches)
    {
        var sorted = punches.OrderBy(p => p.PunchTimestamp).ToList();
        var items = new List<PunchTimelineItemDto>(sorted.Count);
        for (int i = 0; i < sorted.Count; i++)
        {
            var raw = sorted[i];
            var dir = i % 2 == 0 ? "IN" : "OUT";
            items.Add(new PunchTimelineItemDto
            {
                EventId = raw.Id != Guid.Empty ? $"raw-{raw.Id}" : $"idx-{i}",
                RawPunchLogId = raw.Id == Guid.Empty ? null : raw.Id,
                Timestamp = raw.PunchTimestamp,
                OriginalTimestamp = raw.PunchTimestamp,
                Direction = dir,
                OriginalDirection = dir,
                Source = "Biometric",
                IsIgnored = false,
                IsManuallyAdded = false
            });
        }
        return items;
    }

    public static BreakWindow? ResolveBreakWindow(
        DateOnly workDate,
        ShiftPairingEngine.ResolvedShift resolvedShift,
        AttendanceRulesDto rules,
        bool isNightShiftEffective)
    {
        TimeOnly? start = null;
        TimeOnly? end = null;
        bool isPaid = rules.DefaultIsBreakPaid;
        var dayOfWeek = workDate.DayOfWeek;

        // 1. Roster assignment break override (highest precedence)
        if (resolvedShift.RosterAssignment?.BreakStart is { } rosterStart &&
            resolvedShift.RosterAssignment.BreakEnd is { } rosterEnd)
        {
            start = rosterStart;
            end = rosterEnd;
            isPaid = resolvedShift.RosterAssignment.IsBreakPaid ?? rules.DefaultIsBreakPaid;
        }
        // 2. Shift day-of-week break override (including explicit NoBreak for a weekday)
        else if (resolvedShift.BreakByDay?.FirstOrDefault(b => b.DayOfWeek == dayOfWeek) is { } shiftDayBreak)
        {
            if (shiftDayBreak.NoBreak)
                return null;

            if (shiftDayBreak.BreakStart.HasValue && shiftDayBreak.BreakEnd.HasValue)
            {
                start = shiftDayBreak.BreakStart.Value;
                end = shiftDayBreak.BreakEnd.Value;
                isPaid = shiftDayBreak.IsBreakPaid ?? resolvedShift.IsBreakPaid ?? rules.DefaultIsBreakPaid;
            }
        }
        // 3. Shift base break override
        else if (!resolvedShift.IsRoster && resolvedShift.BreakStart.HasValue && resolvedShift.BreakEnd.HasValue)
        {
            start = resolvedShift.BreakStart.Value;
            end = resolvedShift.BreakEnd.Value;
            isPaid = resolvedShift.IsBreakPaid ?? rules.DefaultIsBreakPaid;
        }
        // 4. Company attendance rule day-of-week break override (day shifts only)
        else if (!resolvedShift.IsOvernightShift && !isNightShiftEffective &&
                 rules.DefaultBreakByDay?.FirstOrDefault(b => b.DayOfWeek == dayOfWeek) is { } ruleDayBreak)
        {
            if (ruleDayBreak.NoBreak)
                return null;

            if (ruleDayBreak.BreakStart.HasValue && ruleDayBreak.BreakEnd.HasValue)
            {
                start = ruleDayBreak.BreakStart.Value;
                end = ruleDayBreak.BreakEnd.Value;
                isPaid = ruleDayBreak.IsBreakPaid ?? rules.DefaultIsBreakPaid;
            }
        }
        // 5. Company default break window (day shifts only)
        else if (!resolvedShift.IsOvernightShift && !isNightShiftEffective &&
                 rules.DefaultBreakStart.HasValue && rules.DefaultBreakEnd.HasValue)
        {
            start = rules.DefaultBreakStart.Value;
            end = rules.DefaultBreakEnd.Value;
            isPaid = rules.DefaultIsBreakPaid;
        }

        if (!start.HasValue || !end.HasValue || start.Value == end.Value)
            return null;

        DateTime breakDate = workDate.ToDateTime(TimeOnly.MinValue);
        if (resolvedShift.IsOvernightShift && start.Value < resolvedShift.ShiftStart)
            breakDate = workDate.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var startDt = breakDate.Add(start.Value.ToTimeSpan());
        var endDt = end.Value > start.Value
            ? breakDate.Add(end.Value.ToTimeSpan())
            : breakDate.AddDays(1).Add(end.Value.ToTimeSpan());

        return new BreakWindow(startDt, endDt, isPaid);
    }

    public static int ComputeOverlapMinutes(DateTime aStart, DateTime aEnd, DateTime bStart, DateTime bEnd)
    {
        var start = aStart > bStart ? aStart : bStart;
        var end = aEnd < bEnd ? aEnd : bEnd;
        if (end <= start) return 0;
        return (int)(end - start).TotalMinutes;
    }

    public static TimelineEvaluationResult Evaluate(
        DateOnly date,
        ShiftPairingEngine.ResolvedShift resolvedShift,
        AttendanceRulesDto rules,
        IReadOnlyList<PunchTimelineItemDto> rawTimeline,
        bool isWeekend,
        bool isHoliday,
        bool isDay2PostNightGate,
        bool hasManualTimelineOverride,
        IReadOnlyList<IntervalDecisionInput>? intervalDecisions = null,
        bool markPresentWithStandardHours = false,
        bool markDayAbsent = false,
        bool approveAsNightShift = false,
        bool approveOvertime = false,
        decimal? approvedMultiplier = null,
        string? hrReviewer = null,
        DateTime? reviewedAt = null)
    {
        var orderedAll = rawTimeline.OrderBy(t => t.Timestamp).ToList();
        var active = orderedAll.Where(t => !t.IsIgnored).ToList();

        if (markDayAbsent && !approveAsNightShift)
        {
            var markedIgnored = orderedAll
                .Select(t => t with { IsIgnored = true })
                .ToList();

            return new TimelineEvaluationResult
            {
                TotalPunches = 0,
                IsAbsent = !isWeekend && !isHoliday,
                IsWeekend = isWeekend,
                IsHoliday = isHoliday,
                HasException = false,
                IsSinglePunchMissing = false,
                IsBaseWageApproved = false,
                TimelinePunches = markedIgnored,
                MidShiftIntervals = []
            };
        }

        if (markDayAbsent && approveAsNightShift && active.Count == 0)
        {
            return new TimelineEvaluationResult
            {
                TotalPunches = 0,
                IsAbsent = !isWeekend && !isHoliday,
                IsNightShift = true,
                ShiftPayMultiplier = approvedMultiplier ?? 1.5m,
                IsWeekend = isWeekend,
                IsHoliday = isHoliday,
                HasException = false,
                IsSinglePunchMissing = false,
                IsBaseWageApproved = false,
                TimelinePunches = orderedAll,
                MidShiftIntervals = []
            };
        }

        // Normalize directions cleanly for non-overridden automated sequences
        if (!hasManualTimelineOverride)
        {
            int activeIdx = 0;
            orderedAll = orderedAll.Select(t =>
            {
                if (t.IsIgnored) return t;
                var dir = (activeIdx++ % 2 == 0) ? "IN" : "OUT";
                return t with { Direction = dir, OriginalDirection = t.OriginalDirection ?? dir };
            }).ToList();
            active = orderedAll.Where(t => !t.IsIgnored).ToList();
        }
        else
        {
            // Validate manual timeline sequence unless marking single/present with standard hours
            if (active.Count == 0 && !markPresentWithStandardHours)
            {
                return new TimelineEvaluationResult
                {
                    IsValidSequence = false,
                    ValidationError = "Timeline has no active punches. Mark the day as Absent or add check-in/check-out punches.",
                    TimelinePunches = orderedAll
                };
            }

            if (active.Count == 1 && !markPresentWithStandardHours)
            {
                return new TimelineEvaluationResult
                {
                    IsValidSequence = false,
                    ValidationError = "A single active punch requires inserting the missing punch or enabling 'Mark Present with Standard Hours'.",
                    TimelinePunches = orderedAll
                };
            }

            if (active.Count >= 2 && active.Count % 2 != 0 && !markPresentWithStandardHours)
            {
                return new TimelineEvaluationResult
                {
                    IsValidSequence = false,
                    ValidationError = "Timeline must contain paired IN/OUT punches (even number of active punches).",
                    TimelinePunches = orderedAll
                };
            }

            if (active.Count >= 2 && active.Count % 2 == 0)
            {
                for (int i = 0; i < active.Count; i++)
                {
                    string expectedDir = (i % 2 == 0) ? "IN" : "OUT";
                    if (!string.Equals(active[i].Direction, expectedDir, StringComparison.OrdinalIgnoreCase))
                    {
                        return new TimelineEvaluationResult
                        {
                            IsValidSequence = false,
                            ValidationError = $"Punch #{i + 1} at {active[i].Timestamp:HH:mm} must be '{expectedDir}' to form valid IN/OUT pairs.",
                            TimelinePunches = orderedAll
                        };
                    }
                    if (i > 0 && active[i].Timestamp < active[i - 1].Timestamp)
                    {
                        return new TimelineEvaluationResult
                        {
                            IsValidSequence = false,
                            ValidationError = "Punch timestamps must be in chronological order.",
                            TimelinePunches = orderedAll
                        };
                    }
                }
            }
        }

        // Standard hours override path (e.g., HR resolves a lone punch with full shift credit)
        if (hasManualTimelineOverride && markPresentWithStandardHours)
        {
            var firstTs = active.Count > 0 ? active[0].Timestamp : date.ToDateTime(resolvedShift.ShiftStart);
            var stdEnd = resolvedShift.ShiftEnd > resolvedShift.ShiftStart
                ? date.ToDateTime(resolvedShift.ShiftEnd)
                : date.AddDays(1).ToDateTime(resolvedShift.ShiftEnd);
            var lastTs = active.Count >= 2 ? active[^1].Timestamp : stdEnd;
            var firstTime = TimeOnly.FromDateTime(firstTs);
            var lastTime = TimeOnly.FromDateTime(lastTs);

            return new TimelineEvaluationResult
            {
                FirstPunchIn = firstTime,
                LastPunchOut = lastTime,
                FirstPunchDateTime = firstTs,
                LastPunchDateTime = lastTs,
                TotalPunches = Math.Max(active.Count, 1),
                WorkedMinutes = resolvedShift.ShiftDurationMinutes,
                PaidBreakMinutes = 0,
                LateMinutes = 0,
                EarlyLeaveMinutes = 0,
                UnauthorizedAbsenceMinutes = 0,
                AuthorizedPaidAbsenceMinutes = 0,
                PayableMinutes = resolvedShift.ShiftDurationMinutes,
                OvertimeMinutes = 0,
                IsNightShift = approveAsNightShift || resolvedShift.IsOvernightShift,
                IsAbsent = false,
                IsWeekend = isWeekend,
                IsHoliday = isHoliday,
                HasException = false,
                IsSinglePunchMissing = false,
                ExceptionType = null,
                IsBaseWageApproved = true,
                TimelinePunches = orderedAll,
                MidShiftIntervals = []
            };
        }

        if (active.Count == 0)
        {
            return new TimelineEvaluationResult
            {
                TotalPunches = 0,
                IsAbsent = !isWeekend && !isHoliday,
                IsWeekend = isWeekend,
                IsHoliday = isHoliday,
                HasException = false,
                IsSinglePunchMissing = false,
                IsBaseWageApproved = false,
                TimelinePunches = orderedAll,
                MidShiftIntervals = []
            };
        }

        DateTime shiftStartDt = date.ToDateTime(resolvedShift.ShiftStart);
        DateTime shiftEndDt = resolvedShift.ShiftEnd > resolvedShift.ShiftStart
            ? date.ToDateTime(resolvedShift.ShiftEnd)
            : date.AddDays(1).ToDateTime(resolvedShift.ShiftEnd);

        // Odd count (1, 3, 5, ...) — incomplete biometric sequence -> never auto-deduct, always hold for HR
        if (active.Count == 1 || active.Count % 2 != 0)
        {
            bool hasMiniSession = HasMiniWorkSession(active, rules.MinWorkSessionMinutes);
            DateTime firstTs = active[0].Timestamp;
            TimeOnly firstTime = TimeOnly.FromDateTime(firstTs);
            DateTime lastTs = active[^1].Timestamp;
            TimeOnly lastTime = TimeOnly.FromDateTime(lastTs);

            if (active.Count == 1)
            {
                bool isCheckIn = ClassifySinglePunchAsCheckIn(firstTs, shiftStartDt, shiftEndDt, resolvedShift, rules);
                return new TimelineEvaluationResult
                {
                    FirstPunchIn = isCheckIn ? firstTime : null,
                    LastPunchOut = isCheckIn ? null : firstTime,
                    FirstPunchDateTime = isCheckIn ? firstTs : null,
                    LastPunchDateTime = isCheckIn ? null : firstTs,
                    TotalPunches = 1,
                    WorkedMinutes = 0,
                    PaidBreakMinutes = 0,
                    LateMinutes = isCheckIn && !isWeekend && !isHoliday
                        ? ComputeLateMinutes(firstTime, resolvedShift, rules)
                        : 0,
                    EarlyLeaveMinutes = 0,
                    UnauthorizedAbsenceMinutes = 0,
                    AuthorizedPaidAbsenceMinutes = 0,
                    PayableMinutes = 0,
                    OvertimeMinutes = 0,
                    IsNightShift = approveAsNightShift || resolvedShift.IsOvernightShift,
                    IsAbsent = false,
                    IsWeekend = isWeekend,
                    IsHoliday = isHoliday,
                    HasException = true,
                    IsSinglePunchMissing = true,
                    ExceptionType = isCheckIn ? "MISSING_CHECKOUT" : "MISSING_CHECKIN",
                    IsBaseWageApproved = false,
                    TimelinePunches = orderedAll,
                    MidShiftIntervals = []
                };
            }

            return new TimelineEvaluationResult
            {
                FirstPunchIn = firstTime,
                LastPunchOut = lastTime,
                FirstPunchDateTime = firstTs,
                LastPunchDateTime = lastTs,
                TotalPunches = active.Count,
                WorkedMinutes = 0,
                PaidBreakMinutes = 0,
                LateMinutes = !isWeekend && !isHoliday ? ComputeLateMinutes(firstTime, resolvedShift, rules) : 0,
                EarlyLeaveMinutes = 0,
                UnauthorizedAbsenceMinutes = 0,
                AuthorizedPaidAbsenceMinutes = 0,
                PayableMinutes = 0,
                OvertimeMinutes = 0,
                IsNightShift = approveAsNightShift || resolvedShift.IsOvernightShift,
                IsAbsent = false,
                IsWeekend = isWeekend,
                IsHoliday = isHoliday,
                HasException = true,
                IsSinglePunchMissing = true,
                ExceptionType = hasMiniSession ? "AMBIGUOUS_PUNCH_SEQUENCE" : "ODD_PUNCH_SEQUENCE",
                IsBaseWageApproved = false,
                TimelinePunches = orderedAll,
                MidShiftIntervals = []
            };
        }

        // Even count >= 2
        DateTime firstPunchDt = active[0].Timestamp;
        DateTime lastPunchDt = active[^1].Timestamp;
        TimeOnly firstPunchTime = TimeOnly.FromDateTime(firstPunchDt);
        TimeOnly lastPunchTime = TimeOnly.FromDateTime(lastPunchDt);

        bool isContinuous24h = active.Count >= 4 && lastPunchDt.Date > firstPunchDt.Date && !resolvedShift.IsOvernightShift;
        bool isNightShiftEffective = approveAsNightShift || resolvedShift.IsOvernightShift;

        // Automated anomaly guard: detect accidental < MinWorkSessionMinutes paired work sessions
        // (e.g., [18:00, 18:02] parity shift after missed mid-shift OUT, or [08:00, 08:03] slow double-tap)
        // or a double-tap near shift end (e.g., 18:00 + 18:05) followed by a short same-evening tail.
        bool hasPostShiftTapAnomaly = !isWeekend && !isHoliday && !resolvedShift.IsOvernightShift &&
            HasAmbiguousPostShiftHandoverTap(active, shiftEndDt, resolvedShift.EarlyDepartureMarginMinutes, rules.MinWorkSessionMinutes);
        if (!hasManualTimelineOverride && (HasMiniWorkSession(active, rules.MinWorkSessionMinutes) || hasPostShiftTapAnomaly))
        {
            var previewGaps = BuildDiagnosticMidShiftGaps(active);
            return new TimelineEvaluationResult
            {
                FirstPunchIn = firstPunchTime,
                LastPunchOut = lastPunchTime,
                FirstPunchDateTime = firstPunchDt,
                LastPunchDateTime = lastPunchDt,
                TotalPunches = active.Count,
                WorkedMinutes = 0,
                PaidBreakMinutes = 0,
                LateMinutes = !isWeekend && !isHoliday && !resolvedShift.IsOvernightShift
                    ? ComputeLateMinutes(firstPunchTime, resolvedShift, rules)
                    : 0,
                EarlyLeaveMinutes = 0,
                UnauthorizedAbsenceMinutes = 0,
                AuthorizedPaidAbsenceMinutes = 0,
                PayableMinutes = 0,
                OvertimeMinutes = 0,
                IsNightShift = isNightShiftEffective,
                IsAbsent = false,
                IsWeekend = isWeekend,
                IsHoliday = isHoliday,
                HasException = true,
                IsSinglePunchMissing = true,
                ExceptionType = "AMBIGUOUS_PUNCH_SEQUENCE",
                IsBaseWageApproved = false,
                TimelinePunches = orderedAll,
                MidShiftIntervals = previewGaps
            };
        }

        // Detect shift mismatch / unscheduled night shift when not overridden
        string? shiftExceptionType = null;
        bool hasShiftException = false;
        bool isBaseApproved = true;
        bool isOvertimeApproved = approveOvertime || (resolvedShift.IsRoster && resolvedShift.RosterAssignment != null);
        decimal? shiftPayMultiplier = approvedMultiplier ?? (resolvedShift.IsRoster ? resolvedShift.PayMultiplier : null);
        decimal? pendingPayMultiplier = null;
        string? suggestedNotes = null;

        if (!isWeekend && !isHoliday && !hasManualTimelineOverride)
        {
            if (resolvedShift.IsOvernightShift &&
                !resolvedShift.IsRoster &&
                firstPunchTime < rules.MorningCutoffTime &&
                lastPunchTime >= rules.MorningCutoffTime &&
                lastPunchDt.Date == firstPunchDt.Date &&
                !isDay2PostNightGate)
            {
                isNightShiftEffective = false;
                hasShiftException = true;
                shiftExceptionType = "SHIFT_MISMATCH";
                isOvertimeApproved = false;
                suggestedNotes = $"Employee was scheduled for overnight shift {resolvedShift.ShiftStart:HH:mm}-{resolvedShift.ShiftEnd:HH:mm} but punched in daytime {firstPunchTime:HH:mm}-{lastPunchTime:HH:mm}. Flagged for review.";
            }
            else if (!resolvedShift.IsOvernightShift && !resolvedShift.IsRoster)
            {
                if (active.Count == 2 && (firstPunchTime >= rules.EveningCutoffTime || firstPunchTime < new TimeOnly(5, 0)))
                {
                    if (!approveAsNightShift && !isDay2PostNightGate)
                    {
                        isNightShiftEffective = true;
                        hasShiftException = true;
                        shiftExceptionType = "UNSCHEDULED_NIGHT_SHIFT";
                        suggestedNotes = "Overnight shift worked without prior duty roster assignment. Pending supervisor approval.";
                        shiftPayMultiplier = null;
                        pendingPayMultiplier = 1.5m;
                        isOvertimeApproved = false;
                    }
                }
                else if (lastPunchDt.Date > firstPunchDt.Date ||
                         (active.Count >= 4 &&
                          lastPunchDt.TimeOfDay >= rules.EveningCutoffTime.ToTimeSpan() &&
                          (lastPunchDt - firstPunchDt).TotalHours >= 12.0))
                {
                    isNightShiftEffective = true;
                    if (!approveAsNightShift)
                    {
                        hasShiftException = true;
                        shiftExceptionType = "UNSCHEDULED_NIGHT_SHIFT";
                        var dayIn = active[0].Timestamp.ToString("HH:mm");
                        var dayOut = active.Count >= 2 ? active[1].Timestamp.ToString("HH:mm") : "--:--";
                        var nightIn = active.Count >= 3 ? active[2].Timestamp.ToString("HH:mm") : "--:--";
                        var nightOut = active.Count >= 4 ? active[3].Timestamp.ToString("HH:mm") : lastPunchTime.ToString("HH:mm");
                        suggestedNotes = $"Day: {dayIn} - {dayOut} | Night: {nightIn} - {nightOut}. Continuous double-duty / overnight shift worked without prior duty roster assignment. Pending supervisor approval.";
                        shiftPayMultiplier = null;
                        pendingPayMultiplier = 1.5m;
                        isOvertimeApproved = false;
                    }
                }
            }
        }

        // Resolve fixed scheduled break window
        BreakWindow? breakWindow = (!isWeekend && !isHoliday && !isDay2PostNightGate && !resolvedShift.Name.Contains("Gate", StringComparison.OrdinalIgnoreCase))
            ? ResolveBreakWindow(
                date,
                resolvedShift,
                rules,
                isNightShiftEffective)
            : null;

        // Only disable pre-ShiftStart clamping when HR approves Night Shift on a pure night-only
        // arrival (not Day+Night continuous duty that began in morning/daytime hours).
        bool isPureNightArrival = !isContinuous24h &&
            (firstPunchTime < new TimeOnly(5, 0) || firstPunchTime >= rules.EveningCutoffTime);

        // Sum physical work sessions (WorkedMinutes) & shift-window eligible minutes (ignoring pre-shift early arrival)
        bool clampPreShiftStart =
            !isWeekend &&
            !isHoliday &&
            !isDay2PostNightGate &&
            resolvedShift.ShiftDurationMinutes > 0 &&
            shiftEndDt > shiftStartDt &&
            !(approveAsNightShift && !resolvedShift.IsOvernightShift && isPureNightArrival) &&
            shiftExceptionType != "SHIFT_MISMATCH" &&
            !(shiftExceptionType == "UNSCHEDULED_NIGHT_SHIFT" && active.Count == 2);

        int workedMinutes = 0;
        int eligibleWorkedMinutes = 0;
        for (int i = 0; i < active.Count; i += 2)
        {
            workedMinutes += Math.Max(0, (int)(active[i + 1].Timestamp - active[i].Timestamp).TotalMinutes);
            eligibleWorkedMinutes += ComputeShiftWindowMinutes(
                active[i].Timestamp,
                active[i + 1].Timestamp,
                shiftStartDt,
                clampPreShiftStart);
        }

        var decisionsMap = (intervalDecisions ?? [])
            .GroupBy(d => d.IntervalId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);

        var intervals = new List<MidShiftIntervalDto>();
        int paidBreakMinutes = 0;
        int unauthorizedMidShiftMinutes = 0;
        int authorizedMidShiftMinutes = 0;
        bool hasMidShiftReview = false;

        for (int i = 1; i < active.Count - 1; i += 2)
        {
            DateTime exitDt = active[i].Timestamp;
            DateTime returnDt = active[i + 1].Timestamp;
            // Exit+return completed entirely before scheduled ShiftStart is not a mid-shift absence
            if (clampPreShiftStart && returnDt <= shiftStartDt) continue;
            int gapMinutes = Math.Max(0, (int)(returnDt - exitDt).TotalMinutes);
            if (gapMinutes <= 0) continue;

            string intervalId = $"gap-{(i - 1) / 2}";

            // Handover between day shift and continuous overnight double-duty (>= shiftEndDt, crossing midnight)
            if (isContinuous24h && exitDt >= shiftEndDt)
            {
                intervals.Add(new MidShiftIntervalDto
                {
                    IntervalId = intervalId,
                    Kind = "ShiftHandover",
                    ExitTime = exitDt,
                    ReturnTime = returnDt,
                    TotalMinutes = gapMinutes,
                    ScheduledBreakMinutes = 0,
                    ExcessMinutes = 0,
                    PaidMinutes = 0,
                    UnpaidMinutes = 0,
                    Status = "ScheduledBreak",
                    EmployeeNote = null
                });
                continue;
            }

            int breakOverlap = breakWindow.HasValue
                ? ComputeOverlapMinutes(exitDt, returnDt, breakWindow.Value.StartDt, breakWindow.Value.EndDt)
                : 0;

            bool isPaidBreakWindow = breakWindow?.IsPaid ?? true;
            int creditedPaidBreak = isPaidBreakWindow ? breakOverlap : 0;
            int unpaidBreakPortion = !isPaidBreakWindow ? breakOverlap : 0;
            paidBreakMinutes += creditedPaidBreak;

            int excessMinutes = Math.Max(0, gapMinutes - breakOverlap);

            // Base status for pure break exit vs overrun / outside-break exit
            string status;
            int paidGapExtra = 0;
            int unpaidGapExtra = unpaidBreakPortion;
            string? hrNotes = null;
            string? reviewer = null;
            DateTime? revAt = null;

            if (excessMinutes == 0)
            {
                status = isPaidBreakWindow ? "ScheduledBreak" : "UnpaidBreak";
            }
            else if (decisionsMap.TryGetValue(intervalId, out var decision) &&
                     !string.Equals(decision.Decision, "PendingReview", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(decision.Decision, "AuthorizedPaid", StringComparison.OrdinalIgnoreCase))
                {
                    status = "AuthorizedPaid";
                    paidGapExtra = excessMinutes;
                    authorizedMidShiftMinutes += excessMinutes;
                }
                else
                {
                    status = "UnauthorizedUnpaid";
                    unpaidGapExtra += excessMinutes;
                    unauthorizedMidShiftMinutes += excessMinutes;
                }
                hrNotes = decision.HrNotes;
                reviewer = hrReviewer;
                revAt = reviewedAt;
            }
            else if (rules.MidShiftAbsencePolicy == AbsenceHandlingMode.AutoDeduct && !hasManualTimelineOverride)
            {
                status = "UnauthorizedUnpaid";
                unpaidGapExtra += excessMinutes;
                unauthorizedMidShiftMinutes += excessMinutes;
            }
            else
            {
                status = "PendingReview";
                hasMidShiftReview = true;
            }

            intervals.Add(new MidShiftIntervalDto
            {
                IntervalId = intervalId,
                Kind = excessMinutes == 0 ? "ScheduledBreak" : "MidShiftExit",
                ExitTime = exitDt,
                ReturnTime = returnDt,
                TotalMinutes = gapMinutes,
                ScheduledBreakMinutes = breakOverlap,
                ExcessMinutes = excessMinutes,
                PaidMinutes = creditedPaidBreak + paidGapExtra,
                UnpaidMinutes = unpaidGapExtra,
                Status = status,
                HrNotes = hrNotes,
                EmployeeNote = null,
                ReviewedBy = reviewer,
                ReviewedAt = revAt
            });
        }

        // Compute late minutes & early leave minutes
        int lateMinutes = 0;
        int earlyLeaveMinutes = 0;
        int unauthorizedEarlyLeaveMinutes = 0;
        int authorizedEarlyLeaveMinutes = 0;
        bool hasEarlyLeaveReview = false;

        if (!isWeekend && !isHoliday)
        {
            if (!isDay2PostNightGate)
            {
                lateMinutes = ComputeLateMinutes(firstPunchTime, resolvedShift, rules);
            }

            if (!isDay2PostNightGate &&
                !isContinuous24h &&
                !resolvedShift.IsOvernightShift &&
                !isNightShiftEffective &&
                lastPunchDt < shiftEndDt)
            {
                int rawEarlyLeave = Math.Max(0, (int)(shiftEndDt - lastPunchDt).TotalMinutes);
                earlyLeaveMinutes = rawEarlyLeave;

                if (rawEarlyLeave > 0)
                {
                    int earlyBreakOverlap = breakWindow.HasValue && breakWindow.Value.IsPaid
                        ? ComputeOverlapMinutes(lastPunchDt, shiftEndDt, breakWindow.Value.StartDt, breakWindow.Value.EndDt)
                        : 0;
                    int netEarlyUnpaid = Math.Max(0, rawEarlyLeave - earlyBreakOverlap);

                    // Guard: permanent exit near scheduled break leaving >= 3h unworked always requires HR review
                    bool leftAtBreakWithMajorShortfall = breakWindow.HasValue &&
                        lastPunchDt >= breakWindow.Value.StartDt.AddMinutes(-15) &&
                        lastPunchDt <= breakWindow.Value.EndDt.AddMinutes(15) &&
                        rawEarlyLeave >= 180;

                    if (netEarlyUnpaid > 0)
                    {
                        const string earlyId = "early-leave";
                        string elStatus;
                        int elPaid = earlyBreakOverlap;
                        int elUnpaid = 0;
                        string? elNotes = null;
                        string? elReviewer = null;
                        DateTime? elRevAt = null;

                        if (decisionsMap.TryGetValue(earlyId, out var elDecision) &&
                            !string.Equals(elDecision.Decision, "PendingReview", StringComparison.OrdinalIgnoreCase))
                        {
                            if (string.Equals(elDecision.Decision, "AuthorizedPaid", StringComparison.OrdinalIgnoreCase))
                            {
                                elStatus = "AuthorizedPaid";
                                elPaid += netEarlyUnpaid;
                                authorizedEarlyLeaveMinutes += netEarlyUnpaid;
                            }
                            else
                            {
                                elStatus = "UnauthorizedUnpaid";
                                elUnpaid = netEarlyUnpaid;
                                unauthorizedEarlyLeaveMinutes += netEarlyUnpaid;
                            }
                            elNotes = elDecision.HrNotes;
                            elReviewer = hrReviewer;
                            elRevAt = reviewedAt;
                        }
                        else if (!leftAtBreakWithMajorShortfall &&
                                 rules.EarlyLeavePolicy == AbsenceHandlingMode.AutoDeduct &&
                                 !hasManualTimelineOverride)
                        {
                            elStatus = "UnauthorizedUnpaid";
                            elUnpaid = netEarlyUnpaid;
                            unauthorizedEarlyLeaveMinutes += netEarlyUnpaid;
                        }
                        else
                        {
                            elStatus = "PendingReview";
                            hasEarlyLeaveReview = true;
                        }

                        intervals.Add(new MidShiftIntervalDto
                        {
                            IntervalId = earlyId,
                            Kind = "EarlyLeave",
                            ExitTime = lastPunchDt,
                            ReturnTime = shiftEndDt,
                            TotalMinutes = rawEarlyLeave,
                            ScheduledBreakMinutes = earlyBreakOverlap,
                            ExcessMinutes = netEarlyUnpaid,
                            PaidMinutes = elPaid,
                            UnpaidMinutes = elUnpaid,
                            Status = elStatus,
                            HrNotes = elNotes,
                            EmployeeNote = null,
                            ReviewedBy = elReviewer,
                            ReviewedAt = elRevAt
                        });
                    }
                }
            }
            else if (!isDay2PostNightGate && resolvedShift.IsOvernightShift && lastPunchDt < shiftEndDt)
            {
                earlyLeaveMinutes = Math.Max(0, (int)(shiftEndDt - lastPunchDt).TotalMinutes);
            }
        }

        // Payable & Overtime calculation
        int effectiveShiftDuration = isDay2PostNightGate ? 240 : resolvedShift.ShiftDurationMinutes;
        int totalAuthorizedPaid = authorizedMidShiftMinutes + authorizedEarlyLeaveMinutes;
        int totalUnauthorized = unauthorizedMidShiftMinutes + unauthorizedEarlyLeaveMinutes;
        int overtimeMinutes = 0;
        int pendingOvertimeMinutes = 0;
        int payableMinutes;

        if (isWeekend || isHoliday)
        {
            overtimeMinutes = workedMinutes;
            if (!isOvertimeApproved)
                pendingOvertimeMinutes = overtimeMinutes;

            if (hasManualTimelineOverride && !isOvertimeApproved)
            {
                overtimeMinutes = 0;
                payableMinutes = 0;
            }
            else
            {
                payableMinutes = workedMinutes + paidBreakMinutes;
            }
        }
        else if (isDay2PostNightGate)
        {
            int extraMins = Math.Max(0, workedMinutes - 240);
            if (extraMins >= rules.OvertimeThresholdMinutes)
            {
                overtimeMinutes = extraMins;
                if (!isOvertimeApproved)
                    pendingOvertimeMinutes = extraMins;
            }
            if (hasManualTimelineOverride && !isOvertimeApproved)
            {
                overtimeMinutes = 0;
            }
            payableMinutes = resolvedShift.ShiftDurationMinutes + overtimeMinutes;
            suggestedNotes ??= "Post-double-duty presence gate applied (4h base). Excess hours credited as Overtime.";
        }
        else if (shiftExceptionType == "UNSCHEDULED_NIGHT_SHIFT" && active.Count == 2)
        {
            pendingOvertimeMinutes = workedMinutes;
            payableMinutes = workedMinutes;
        }
        else if (shiftExceptionType == "SHIFT_MISMATCH")
        {
            lateMinutes = 0;
            payableMinutes = workedMinutes;
        }
        else
        {
            int effectiveTotal = eligibleWorkedMinutes + paidBreakMinutes;
            int extraMins = Math.Max(0, effectiveTotal - effectiveShiftDuration);
            if (resolvedShift.IsRoster && resolvedShift.RosterAssignment != null && !hasManualTimelineOverride)
            {
                if (extraMins > rules.OvertimeThresholdMinutes)
                {
                    overtimeMinutes = extraMins;
                    hasShiftException = true;
                    shiftExceptionType ??= "EXTRA_HOURS_OVERTIME";
                    isOvertimeApproved = false;
                    pendingOvertimeMinutes = extraMins;
                    suggestedNotes ??= $"Punched out {extraMins} mins after scheduled shift end ({resolvedShift.ShiftEnd:HH:mm}). Overtime pending supervisor sign-off.";
                }
            }
            else if (extraMins >= rules.OvertimeThresholdMinutes)
            {
                overtimeMinutes = extraMins;
                if (!resolvedShift.IsOvernightShift && !isOvertimeApproved)
                    pendingOvertimeMinutes = extraMins;
            }

            int baseTotal = eligibleWorkedMinutes + paidBreakMinutes + totalAuthorizedPaid;
            if (hasManualTimelineOverride)
            {
                int approvedOt = isOvertimeApproved ? overtimeMinutes : 0;
                overtimeMinutes = approvedOt;
                int regularPayable = Math.Min(baseTotal, effectiveShiftDuration);
                payableMinutes = regularPayable + approvedOt;
            }
            else
            {
                payableMinutes = baseTotal;
            }
        }

        // Day Shift Absent + Night Shift Present (independent Day deduction + Night 1.5x credit)
        bool isDayShiftAbsentWithNight = markDayAbsent && approveAsNightShift;
        if (isDayShiftAbsentWithNight)
        {
            shiftPayMultiplier ??= approvedMultiplier ?? 1.5m;
            payableMinutes = 0;
            lateMinutes = 0;
            earlyLeaveMinutes = 0;
            unauthorizedMidShiftMinutes = 0;
            unauthorizedEarlyLeaveMinutes = 0;
            totalUnauthorized = 0;
            hasShiftException = false;
            hasMidShiftReview = false;
            hasEarlyLeaveReview = false;
            shiftExceptionType = null;
            isBaseApproved = false;
            overtimeMinutes = approveOvertime ? overtimeMinutes : 0;
            isOvertimeApproved = approveOvertime;
        }

        // Determine highest-priority unresolved exception
        bool finalHasException = hasShiftException || hasMidShiftReview || hasEarlyLeaveReview;
        string? finalExceptionType = shiftExceptionType
            ?? (hasMidShiftReview ? "MID_SHIFT_EXIT_REVIEW" : null)
            ?? (hasEarlyLeaveReview ? "EARLY_LEAVE_REVIEW" : null);

        if (active.Count >= 4 && string.IsNullOrEmpty(suggestedNotes) && !hasMidShiftReview && !hasEarlyLeaveReview)
        {
            var dIn = active[0].Timestamp.ToString("HH:mm");
            var dOut = active.Count >= 2 ? active[1].Timestamp.ToString("HH:mm") : "--:--";
            var nIn = active.Count >= 3 ? active[2].Timestamp.ToString("HH:mm") : "--:--";
            var nOut = active.Count >= 4 ? active[3].Timestamp.ToString("HH:mm") : lastPunchTime.ToString("HH:mm");
            suggestedNotes = $"Day: {dIn} - {dOut} | Night: {nIn} - {nOut}";
        }

        return new TimelineEvaluationResult
        {
            IsValidSequence = true,
            FirstPunchIn = firstPunchTime,
            LastPunchOut = lastPunchTime,
            FirstPunchDateTime = firstPunchDt,
            LastPunchDateTime = lastPunchDt,
            TotalPunches = active.Count,
            WorkedMinutes = workedMinutes,
            PaidBreakMinutes = paidBreakMinutes,
            LateMinutes = lateMinutes,
            EarlyLeaveMinutes = earlyLeaveMinutes,
            UnauthorizedAbsenceMinutes = totalUnauthorized,
            AuthorizedPaidAbsenceMinutes = totalAuthorizedPaid,
            PayableMinutes = payableMinutes,
            OvertimeMinutes = overtimeMinutes,
            IsNightShift = isNightShiftEffective || isDayShiftAbsentWithNight,
            IsAbsent = isDayShiftAbsentWithNight && !isWeekend && !isHoliday,
            IsWeekend = isWeekend,
            IsHoliday = isHoliday,
            IsExcusedPostNightRest = false,
            HasException = finalHasException,
            IsSinglePunchMissing = false,
            ExceptionType = finalExceptionType,
            IsBaseWageApproved = isBaseApproved,
            IsOvertimeApproved = isOvertimeApproved,
            PendingOvertimeMinutes = pendingOvertimeMinutes,
            ShiftPayMultiplier = shiftPayMultiplier,
            PendingPayMultiplier = pendingPayMultiplier,
            SuggestedNotes = suggestedNotes,
            TimelinePunches = orderedAll,
            MidShiftIntervals = intervals
        };
    }

    /// <summary>
    /// Computes worked minutes for a session, optionally clamping pre-shift early check-ins
    /// forward to <paramref name="shiftStartDt"/> so unapproved early arrivals count toward
    /// physical WorkedMinutes only rather than regular PayableMinutes or Overtime.
    /// </summary>
    internal static int ComputeShiftWindowMinutes(
        DateTime sessionStart,
        DateTime sessionEnd,
        DateTime shiftStartDt,
        bool clampPreShiftStart)
    {
        DateTime effectiveStart = clampPreShiftStart && sessionStart < shiftStartDt
            ? shiftStartDt
            : sessionStart;
        return Math.Max(0, (int)(sessionEnd - effectiveStart).TotalMinutes);
    }

    internal static bool HasAmbiguousPostShiftHandoverTap(
        IReadOnlyList<PunchTimelineItemDto> active,
        DateTime shiftEndDt,
        int earlyDepartureMarginMinutes,
        int minWorkSessionMinutes)
    {
        if (minWorkSessionMinutes <= 0 || active.Count < 4 || active.Count % 2 != 0)
            return false;

        DateTime eveningBoundary = shiftEndDt.AddMinutes(-earlyDepartureMarginMinutes);
        DateTime workDayDate = active[0].Timestamp.Date;

        // Detect an end-of-shift double-tap (OUT->IN gap <= MinWorkSessionMinutes near/after ShiftEnd)
        // followed by a short same-evening tail (< 120m) caused by an open overnight IN sitting on the same date.
        for (int i = 1; i <= active.Count - 3; i += 2)
        {
            DateTime gapExit = active[i].Timestamp;
            DateTime gapReturn = active[i + 1].Timestamp;
            DateTime nextSessionEnd = active[i + 2].Timestamp;

            double gapMins = (gapReturn - gapExit).TotalMinutes;
            double nextSessionMins = (nextSessionEnd - gapReturn).TotalMinutes;

            if (gapExit >= eveningBoundary &&
                gapMins >= 0 &&
                gapMins <= minWorkSessionMinutes &&
                nextSessionEnd.Date == workDayDate &&
                nextSessionMins >= 0 &&
                nextSessionMins < 120)
            {
                return true;
            }
        }

        return false;
    }

    public static bool HasMiniWorkSession(IReadOnlyList<PunchTimelineItemDto> active, int minWorkSessionMinutes)
    {
        if (minWorkSessionMinutes <= 0) return false;
        int pairLimit = active.Count - (active.Count % 2);
        for (int i = 0; i < pairLimit; i += 2)
        {
            var sessionMins = (active[i + 1].Timestamp - active[i].Timestamp).TotalMinutes;
            if (sessionMins >= 0 && sessionMins < minWorkSessionMinutes)
                return true;
        }
        return false;
    }

    private static List<MidShiftIntervalDto> BuildDiagnosticMidShiftGaps(IReadOnlyList<PunchTimelineItemDto> active)
    {
        var list = new List<MidShiftIntervalDto>();
        int limit = active.Count - (active.Count % 2);
        for (int i = 1; i < limit - 1; i += 2)
        {
            var exitDt = active[i].Timestamp;
            var retDt = active[i + 1].Timestamp;
            int mins = Math.Max(0, (int)Math.Round((retDt - exitDt).TotalMinutes));
            list.Add(new MidShiftIntervalDto
            {
                IntervalId = $"gap-{(i - 1) / 2}",
                Kind = "MidShiftExit",
                ExitTime = exitDt,
                ReturnTime = retDt,
                TotalMinutes = mins,
                ScheduledBreakMinutes = 0,
                ExcessMinutes = mins,
                PaidMinutes = 0,
                UnpaidMinutes = 0,
                Status = "PendingReview",
                EmployeeNote = null
            });
        }
        return list;
    }

    private static bool ClassifySinglePunchAsCheckIn(
        DateTime punch,
        DateTime shiftStartDt,
        DateTime shiftEndDt,
        ShiftPairingEngine.ResolvedShift resolvedShift,
        AttendanceRulesDto rules)
    {
        var arrivalWindowStart = shiftStartDt.AddMinutes(-resolvedShift.EarlyArrivalMarginMinutes);
        var arrivalWindowEnd = shiftStartDt.AddMinutes(resolvedShift.LateArrivalMarginMinutes);
        var departureWindowStart = shiftEndDt.AddMinutes(-resolvedShift.EarlyDepartureMarginMinutes);
        var departureWindowEnd = shiftEndDt.AddMinutes(resolvedShift.MaxOvertimeMarginMinutes);

        bool inArrival = punch >= arrivalWindowStart && punch <= arrivalWindowEnd;
        bool inDeparture = punch >= departureWindowStart && punch <= departureWindowEnd;

        if (inArrival && !inDeparture) return true;
        if (inDeparture && !inArrival) return false;

        var distToStart = Math.Abs((punch - shiftStartDt).TotalMinutes);
        var distToEnd = Math.Abs((punch - shiftEndDt).TotalMinutes);
        if (Math.Abs(distToStart - distToEnd) > 30)
            return distToStart < distToEnd;

        return TimeOnly.FromDateTime(punch) < rules.MorningCutoffTime;
    }

    public static int ComputeLateMinutes(TimeOnly punchIn, ShiftPairingEngine.ResolvedShift shift, AttendanceRulesDto rules)
    {
        var scheduledStart = shift.ShiftStart;
        int late = 0;

        if (punchIn > scheduledStart)
        {
            late = (int)(punchIn - scheduledStart).TotalMinutes;
        }
        else if (shift.IsOvernightShift && punchIn < new TimeOnly(6, 0) && scheduledStart > new TimeOnly(12, 0))
        {
            late = (int)((24 * 60 - scheduledStart.ToTimeSpan().TotalMinutes) + punchIn.ToTimeSpan().TotalMinutes);
        }

        int grace = shift.GraceLateMinutes;
        var mode = shift.GraceMode;

        if (late <= grace) return 0;
        return mode == GraceDeductionMode.DeductExcessPastGrace ? late - grace : late;
    }
}
