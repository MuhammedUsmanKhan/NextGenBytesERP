using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;
using NextGenBytes.ERP.Infrastructure.Payroll.Services;
using NextGenBytes.ERP.Infrastructure.Persistence;
using Xunit;

namespace NextGenBytes.ERP.UnitTests.Payroll;

public sealed class BiometricAttendanceServiceTests
{
    private readonly AppDbContext _context;
    private readonly ShiftPairingEngine _pairingEngine;
    private readonly BiometricAttendanceService _sut;

    public BiometricAttendanceServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new AppDbContext(options);
        _pairingEngine = new ShiftPairingEngine();
        var parser = new DatFileParser();
        var rulesProvider = new AttendanceRulesProvider(_context);
        _sut = new BiometricAttendanceService(_context, parser, _pairingEngine, rulesProvider);
    }

    [Fact]
    public async Task SyncToMonthlySummary_IndependentEvaluation_CalculatesTriStateAccurately()
    {
        // Setup employee in August 2026 (31 days, 5 Sundays, 26 working days)
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-LAB-001",
            FullName = "Abdul Rasheed",
            Category = "Salaries Labor",
            Status = "Active"
        };
        _context.Employees.Add(emp);

        // 14 verified present days (11 worked + 3 weekday rest)
        // Aug 1 (Sat): worked
        _context.DailyAttendances.Add(new DailyAttendance
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 8, 1),
            WorkedMinutes = 600,
            IsAbsent = false,
            CreatedBy = "test"
        });

        // 10 single punch exceptions
        for (int day = 3; day <= 12; day++)
        {
            _context.DailyAttendances.Add(new DailyAttendance
            {
                Id = Guid.NewGuid(),
                EmployeeId = emp.Id,
                Date = new DateOnly(2026, 8, day),
                WorkedMinutes = 0,
                IsSinglePunchMissing = true,
                HasException = true,
                IsResolved = false,
                CreatedBy = "test"
            });
        }

        // Sunday Aug 9: Post night rest falling on a Sunday (must NOT be double counted!)
        _context.DailyAttendances.Add(new DailyAttendance
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 8, 9),
            WorkedMinutes = 0,
            IsExcusedPostNightRest = true,
            IsWeekend = true,
            CreatedBy = "test"
        });

        // Other working days with zero records will be evaluated as absent
        await _context.SaveChangesAsync();

        var result = await _sut.SyncToMonthlySummaryAsync("2026-08", "tester");
        result.Success.Should().BeTrue();

        var summary = await _context.AttendanceSummaries.FirstOrDefaultAsync(s => s.EmployeeId == emp.Id && s.MonthYear == "2026-08");
        summary.Should().NotBeNull();
        summary!.DaysPresent.Should().Be(1); // 1 worked
        summary.PendingExceptionsCount.Should().Be(9); // 9 single punches (Aug 3-12 excluding Sunday Aug 9)
        // Aug 9 is Sunday, so only 9 single punches fell on working days
    }

    [Fact]
    public async Task BulkResolveExceptions_ResolvesAllRecordsAndClearsPending()
    {
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-LAB-001",
            FullName = "Abdul Rasheed",
            Category = "Salaries Labor",
            Status = "Active"
        };
        _context.Employees.Add(emp);

        var d1 = new DailyAttendance
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 8, 3),
            FirstPunchIn = new TimeOnly(18, 16),
            WorkedMinutes = 0,
            IsSinglePunchMissing = true,
            HasException = true,
            IsResolved = false,
            CreatedBy = "test"
        };
        var d2 = new DailyAttendance
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 8, 4),
            FirstPunchIn = new TimeOnly(18, 10),
            WorkedMinutes = 0,
            IsSinglePunchMissing = true,
            HasException = true,
            IsResolved = false,
            CreatedBy = "test"
        };
        _context.DailyAttendances.AddRange(d1, d2);
        await _context.SaveChangesAsync();

        // 1. Get Preview
        var previewRes = await _sut.GetBulkResolvePreviewAsync("2026-08", null, emp.Id);
        previewRes.Success.Should().BeTrue();
        previewRes.Data.Should().HaveCount(2);
        previewRes.Data![0].SuggestedPunchOut.Should().Be(new TimeOnly(8, 0)); // Evening punch defaults to 08:00 AM

        // 2. Execute Bulk Resolve
        var request = new BulkResolveExceptionsRequest
        {
            DailyAttendanceIds = [d1.Id, d2.Id],
            DefaultSuggestedPunchOut = new TimeOnly(8, 0),
            ApproveBaseWage = true,
            ApproveOvertimePremium = true,
            ApprovedMultiplier = 1.5m,
            SupervisorNotes = "Supervisor confirmed attendance."
        };

        var resolveRes = await _sut.BulkResolveExceptionsAsync(request, "supervisor");
        resolveRes.Success.Should().BeTrue();
        resolveRes.Data.Should().Be(2);

        var updated1 = await _context.DailyAttendances.FindAsync(d1.Id);
        updated1!.IsResolved.Should().BeTrue();
        updated1.IsSinglePunchMissing.Should().BeFalse();
        updated1.HasException.Should().BeFalse();
        updated1.LastPunchOut.Should().Be(new TimeOnly(8, 0));
        updated1.WorkedMinutes.Should().Be(824); // 18:16 to 08:00 next day = 13h 44m = 824 mins
    }

    [Fact]
    public async Task SyncToMonthlySummary_FullAugust2026Dataset_Produces14Present10Pending2Absent()
    {
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-LAB-001",
            FullName = "Abdul Rasheed",
            Category = "Salaries Labor",
            Status = "Active"
        };
        _context.Employees.Add(emp);

        // 3 Clean Day Shifts
        foreach (var day in new[] { 1, 15, 25 })
        {
            _context.DailyAttendances.Add(new DailyAttendance
            {
                Id = Guid.NewGuid(),
                EmployeeId = emp.Id,
                Date = new DateOnly(2026, 8, day),
                WorkedMinutes = 600,
                IsAbsent = false,
                CreatedBy = "test"
            });
        }

        // 8 Paired Night Shifts
        foreach (var day in new[] { 7, 10, 11, 12, 17, 18, 21, 28 })
        {
            _context.DailyAttendances.Add(new DailyAttendance
            {
                Id = Guid.NewGuid(),
                EmployeeId = emp.Id,
                Date = new DateOnly(2026, 8, day),
                WorkedMinutes = 840,
                IsNightShift = true,
                ShiftPayMultiplier = 1.5m,
                IsAbsent = false,
                CreatedBy = "test"
            });
        }

        // 3 Weekday Post-Night Rest Days (Aug 6 Thu, Aug 14 Fri, Aug 20 Thu)
        foreach (var day in new[] { 6, 14, 20 })
        {
            _context.DailyAttendances.Add(new DailyAttendance
            {
                Id = Guid.NewGuid(),
                EmployeeId = emp.Id,
                Date = new DateOnly(2026, 8, day),
                WorkedMinutes = 0,
                IsExcusedPostNightRest = true,
                IsWeekend = false,
                CreatedBy = "test"
            });
        }

        // 3 Sunday Post-Night Rest Days (Aug 9, Aug 23, Aug 30) - protected weekend rest
        foreach (var day in new[] { 9, 23, 30 })
        {
            _context.DailyAttendances.Add(new DailyAttendance
            {
                Id = Guid.NewGuid(),
                EmployeeId = emp.Id,
                Date = new DateOnly(2026, 8, day),
                WorkedMinutes = 0,
                IsExcusedPostNightRest = true,
                IsWeekend = true,
                CreatedBy = "test"
            });
        }

        // 10 Single Punch Incomplete Shifts (Aug 3, 4, 5, 8, 13, 19, 22, 27, 29, 31)
        foreach (var day in new[] { 3, 4, 5, 8, 13, 19, 22, 27, 29, 31 })
        {
            _context.DailyAttendances.Add(new DailyAttendance
            {
                Id = Guid.NewGuid(),
                EmployeeId = emp.Id,
                Date = new DateOnly(2026, 8, day),
                WorkedMinutes = 0,
                IsSinglePunchMissing = true,
                HasException = true,
                IsResolved = false,
                CreatedBy = "test"
            });
        }

        // Aug 24 (Mon) & Aug 26 (Wed) have zero punches and no record (True Absences)

        await _context.SaveChangesAsync();

        var result = await _sut.SyncToMonthlySummaryAsync("2026-08", "tester");
        result.Success.Should().BeTrue();

        var summary = await _context.AttendanceSummaries.FirstAsync(s => s.EmployeeId == emp.Id && s.MonthYear == "2026-08");
        summary.DaysPresent.Should().Be(14m); // 3 day + 8 night + 3 weekday rest
        summary.PendingExceptionsCount.Should().Be(10); // 10 single punches on working days
        summary.AbsentDays.Should().Be(2m); // Aug 24 and Aug 26
    }

    private sealed class StubLiveNotifier : ILiveAttendanceNotifier
    {
        public Task NotifyLivePunchAsync(LivePunchNotificationDto notification, CancellationToken ct = default)
            => Task.CompletedTask;
    }

    [Fact]
    public async Task InteractiveTimeline_ReconstructPreviewConfirm_PreservesRawLogsAndSyncsSummary()
    {
        var shift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Day 9h",
            ShiftStart = new TimeOnly(8, 0),
            ShiftEnd = new TimeOnly(17, 0),
            ShiftDurationMinutes = 540,
            IsActive = true
        };
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-TL-01",
            FullName = "Tariq Mehmood",
            Category = "Staff",
            Status = "Active",
            ShiftDefinitionId = shift.Id,
            BiometricDeviceId = "77"
        };
        var contract = new EmployeeContract
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            PayType = PayType.Monthly,
            BasicRate = 27900m,
            DailyShiftHours = 9.0m,
            MonthlyDivisorDays = 31,
            EffectiveFrom = new DateTime(2026, 1, 1),
            IsActive = true
        };
        var rule = new CompanyAttendanceRule
        {
            Id = Guid.NewGuid(),
            DefaultBreakStart = new TimeOnly(13, 0),
            DefaultBreakEnd = new TimeOnly(13, 30),
            DefaultIsBreakPaid = true,
            MinWorkSessionMinutes = 10,
            DuplicateScanWindowSeconds = 60
        };
        _context.ShiftDefinitions.Add(shift);
        _context.Employees.Add(emp);
        _context.EmployeeContracts.Add(contract);
        _context.CompanyAttendanceRules.Add(rule);

        // Handwritten single K40 missed 14:00 OUT scenario: [08:00, 13:00, 13:30, 16:00, 18:00, 18:02]
        var rawTimestamps = new[]
        {
            new DateTime(2026, 8, 10, 8, 0, 0),
            new DateTime(2026, 8, 10, 13, 0, 0),
            new DateTime(2026, 8, 10, 13, 30, 0),
            new DateTime(2026, 8, 10, 16, 0, 0),
            new DateTime(2026, 8, 10, 18, 0, 0),
            new DateTime(2026, 8, 10, 18, 2, 0)
        };
        foreach (var ts in rawTimestamps)
        {
            _context.RawPunchLogs.Add(new RawPunchLog
            {
                Id = Guid.NewGuid(),
                BiometricDeviceId = "77",
                EmployeeId = emp.Id,
                PunchTimestamp = ts,
                ImportBatchId = "B-TL",
                CreatedAt = DateTime.UtcNow
            });
        }
        await _context.SaveChangesAsync();

        var recalcRes = await _sut.RecalculateAttendanceAsync("2026-08", emp.Id, "tester");
        recalcRes.Success.Should().BeTrue();

        var daily = await _context.DailyAttendances.FirstAsync(d => d.EmployeeId == emp.Id && d.Date == new DateOnly(2026, 8, 10));
        daily.HasException.Should().BeTrue();
        daily.ExceptionType.Should().Be("AMBIGUOUS_PUNCH_SEQUENCE");
        daily.IsBaseWageApproved.Should().BeFalse();

        // 1. Load timeline detail for HR editor
        var detailRes = await _sut.GetDailyTimelineAsync(daily.Id);
        detailRes.Success.Should().BeTrue();
        detailRes.Data!.RawPunches.Should().HaveCount(6);
        detailRes.Data.TimelinePunches.Should().HaveCount(6);
        detailRes.Data.MinuteRate.Should().BeGreaterThan(0);

        // 2. Reconstruct timeline: insert missing 14:00 OUT, keep 16:00 IN, set 18:00 OUT, ignore 18:02
        var reconstructedPunches = new List<PunchTimelineItemDto>
        {
            detailRes.Data.TimelinePunches[0], // 08:00 IN
            detailRes.Data.TimelinePunches[1], // 13:00 OUT
            detailRes.Data.TimelinePunches[2], // 13:30 IN
            new()
            {
                EventId = "ins-1400",
                Timestamp = new DateTime(2026, 8, 10, 14, 0, 0),
                Direction = "OUT",
                Source = "ManualInsert",
                IsManuallyAdded = true,
                Note = "Employee confirmed exit at 14:00"
            },
            detailRes.Data.TimelinePunches[3] with { Direction = "IN" },  // 16:00 IN
            detailRes.Data.TimelinePunches[4] with { Direction = "OUT" }, // 18:00 OUT
            detailRes.Data.TimelinePunches[5] with { IsIgnored = true, Note = "Accidental double tap" }
        };

        var decisions = new List<IntervalDecisionInput>
        {
            new() { IntervalId = "gap-1", Decision = "UnauthorizedUnpaid", HrNotes = "Personal errand 14:00-16:00" }
        };

        // 3. Preview without DB persistence
        var previewRes = await _sut.PreviewTimelineAsync(daily.Id, new TimelinePreviewRequest
        {
            TimelinePunches = reconstructedPunches,
            IntervalDecisions = decisions,
            ApproveOvertime = true
        });
        previewRes.Success.Should().BeTrue();
        previewRes.Data!.WorkedMinutes.Should().Be(450); // 300 + 30 + 120
        previewRes.Data.PaidBreakMinutes.Should().Be(30);
        previewRes.Data.UnauthorizedAbsenceMinutes.Should().Be(120);
        previewRes.Data.PayableMinutes.Should().Be(480);
        previewRes.Data.HasException.Should().BeFalse();

        // DB record untouched before confirm
        var stillPending = await _context.DailyAttendances.AsNoTracking().FirstAsync(d => d.Id == daily.Id);
        stillPending.IsResolved.Should().BeFalse();

        // 4. Confirm timeline reconstruction
        var resolveRes = await _sut.ResolveExceptionAsync(daily.Id, new ResolveAttendanceExceptionRequest
        {
            TimelinePunches = reconstructedPunches,
            IntervalDecisions = decisions,
            ApproveOvertime = false,
            ResolutionNotes = "Inserted missed 14:00 OUT and marked 2h unpaid absence"
        }, "hr.admin");
        resolveRes.Success.Should().BeTrue();
        resolveRes.Data!.HasManualTimelineOverride.Should().BeTrue();
        resolveRes.Data.HasException.Should().BeFalse();
        resolveRes.Data.UnauthorizedAbsenceMinutes.Should().Be(120);
        resolveRes.Data.PayableMinutes.Should().Be(480);

        // Verify original RawPunchLogs remain untouched (all 6 rows with original timestamps!)
        var rawLogs = await _context.RawPunchLogs.AsNoTracking().Where(r => r.EmployeeId == emp.Id).OrderBy(r => r.PunchTimestamp).ToListAsync();
        rawLogs.Select(r => r.PunchTimestamp).Should().Equal(rawTimestamps);

        var summary = await _context.AttendanceSummaries.FirstAsync(s => s.EmployeeId == emp.Id && s.MonthYear == "2026-08");
        summary.UnauthorizedAbsenceMinutes.Should().Be(120);
        summary.TotalPayableMinutes.Should().Be(480);

        var audits = await _context.AttendanceSummaryAudits.Where(a => a.SummaryId == summary.Id && a.Action == "TIMELINE_RECONSTRUCTED").ToListAsync();
        audits.Should().HaveCount(1);

        // 5. Subsequent recalculate must NOT overwrite HR's reconstructed timeline
        await _sut.RecalculateAttendanceAsync("2026-08", emp.Id, "tester");
        var afterRecalc = await _context.DailyAttendances.AsNoTracking().FirstAsync(d => d.Id == daily.Id);
        afterRecalc.HasManualTimelineOverride.Should().BeTrue();
        afterRecalc.UnauthorizedAbsenceMinutes.Should().Be(120);
        afterRecalc.HasException.Should().BeFalse();
    }

    [Fact]
    public async Task LivePollMonthFilter_DropsHistoricalMonths_PreservesLookbackWindowForOvernightShifts()
    {
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-POLL",
            FullName = "Live Poll Worker",
            Category = "Staff",
            Status = "Active",
            BiometricDeviceId = "88"
        };
        var rule = new CompanyAttendanceRule
        {
            Id = Guid.NewGuid(),
            LivePollCurrentMonthOnly = true,
            LivePollLookbackDays = 3
        };
        _context.Employees.Add(emp);
        _context.CompanyAttendanceRules.Add(rule);
        await _context.SaveChangesAsync();

        var ingestion = new ZkRealtimeIngestionService(
            _context,
            _pairingEngine,
            new AttendanceRulesProvider(_context),
            new StubLiveNotifier(),
            NullLogger<ZkRealtimeIngestionService>.Instance);

        var monthStart = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
        var punches = new List<ParsedPunchDto>
        {
            new("88", monthStart.AddMonths(-2).AddHours(8), 0, 0, 0),            // Too old -> filtered out
            new("88", monthStart.AddDays(-1).AddHours(20), 0, 0, 0),             // Within 3d lookback -> kept
            new("88", monthStart.AddHours(6), 0, 1, 0)                           // Current month -> kept
        };

        var inserted = await ingestion.IngestPunchesAsync(punches, "Gate K40");
        inserted.Should().Be(2);

        var storedLogs = await _context.RawPunchLogs.OrderBy(r => r.PunchTimestamp).ToListAsync();
        storedLogs.Should().HaveCount(2);
        storedLogs.All(r => r.PunchTimestamp >= monthStart.AddDays(-3)).Should().BeTrue();
    }

    [Fact]
    public async Task ApprovedPayrollRun_BlocksResolveAndRecalculate_ForLockedCategory()
    {
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-LOCK",
            FullName = "Locked Worker",
            Category = "Factory",
            Status = "Active"
        };
        var daily = new DailyAttendance
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 8, 10),
            FirstPunchIn = new TimeOnly(8, 0),
            HasException = true,
            IsSinglePunchMissing = true,
            ExceptionType = "MISSING_CHECKOUT",
            CreatedBy = "test"
        };
        var run = new PayrollRun
        {
            Id = Guid.NewGuid(),
            MonthYear = "2026-08",
            DepartmentCategory = "Factory",
            Status = PayrollRunStatus.Approved,
            CreatedBy = "admin"
        };
        _context.Employees.Add(emp);
        _context.DailyAttendances.Add(daily);
        _context.PayrollRuns.Add(run);
        await _context.SaveChangesAsync();

        var resolveRes = await _sut.ResolveExceptionAsync(daily.Id, new ResolveAttendanceExceptionRequest
        {
            CorrectedPunchOut = new TimeOnly(17, 0),
            ResolutionNotes = "Try resolve while locked"
        }, "hr.admin");
        resolveRes.Success.Should().BeFalse();

        var recalcRes = await _sut.RecalculateAttendanceAsync("2026-08", emp.Id, "hr.admin");
        recalcRes.Success.Should().BeFalse();
    }

    [Fact]
    public async Task TimelinePreviewAndResolve_CapsUnapprovedPayableAtShiftDuration_UnlessOvertimeApproved()
    {
        var officeShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Day Shift (9.0h - Office)",
            ShiftStart = new TimeOnly(9, 0),
            ShiftEnd = new TimeOnly(18, 0),
            ShiftDurationMinutes = 540,
            IsActive = true
        };
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-CAP-01",
            FullName = "Yasir Khan",
            Category = "Office Staff",
            Status = "Active",
            ShiftDefinition = officeShift
        };
        var daily = new DailyAttendance
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 8, 10),
            HasException = true,
            ExceptionType = "ODD_PUNCH_SEQUENCE",
            CreatedBy = "test"
        };
        var timeline = new List<PunchTimelineItemDto>
        {
            new() { EventId = "p1", Timestamp = new DateTime(2026, 8, 10, 9, 8, 0), Direction = "IN", Source = "Biometric" },
            new() { EventId = "p2", Timestamp = new DateTime(2026, 8, 10, 19, 18, 0), Direction = "OUT", Source = "Biometric" },
            new() { EventId = "p3", Timestamp = new DateTime(2026, 8, 10, 19, 21, 0), Direction = "IN", Source = "Biometric", IsIgnored = true }
        };
        daily.PunchTimelineJson = AttendanceTimelineEvaluator.SerializeTimeline(timeline);

        _context.ShiftDefinitions.Add(officeShift);
        _context.Employees.Add(emp);
        _context.DailyAttendances.Add(daily);
        await _context.SaveChangesAsync();

        // When ApproveOvertime = false: Worked stays 610m (10h 10m), Payable caps at 540m (9h 00m), OT = 0m
        var unapprovedPreview = await _sut.PreviewTimelineAsync(daily.Id, new TimelinePreviewRequest
        {
            TimelinePunches = timeline,
            ApproveOvertime = false
        });
        unapprovedPreview.Success.Should().BeTrue();
        unapprovedPreview.Data!.WorkedMinutes.Should().Be(610);
        unapprovedPreview.Data.PayableMinutes.Should().Be(540);
        unapprovedPreview.Data.OvertimeMinutes.Should().Be(0);

        // When ApproveOvertime = true: Payable includes approved +70m OT = 610m (10h 10m)
        var approvedPreview = await _sut.PreviewTimelineAsync(daily.Id, new TimelinePreviewRequest
        {
            TimelinePunches = timeline,
            ApproveOvertime = true
        });
        approvedPreview.Success.Should().BeTrue();
        approvedPreview.Data!.WorkedMinutes.Should().Be(610);
        approvedPreview.Data.PayableMinutes.Should().Be(610);
        approvedPreview.Data.OvertimeMinutes.Should().Be(70);
    }

    [Fact]
    public async Task PreviewTimeline_EarlyArrivalWithEarlyLeave_PayableExcludesPreShiftMinutes()
    {
        var officeShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Day Shift (9.0h - Office)",
            ShiftStart = new TimeOnly(9, 0),
            ShiftEnd = new TimeOnly(18, 0),
            ShiftDurationMinutes = 540,
            IsActive = true
        };
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-OFF-EARLY",
            FullName = "Early Arrival Worker",
            Category = "Office Staff",
            Status = "Active",
            ShiftDefinition = officeShift
        };
        var daily = new DailyAttendance
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 8, 12),
            HasException = true,
            ExceptionType = "EARLY_LEAVE_REVIEW",
            CreatedBy = "test"
        };
        var timeline = new List<PunchTimelineItemDto>
        {
            new() { EventId = "p1", Timestamp = new DateTime(2026, 8, 12, 8, 22, 58), Direction = "IN", Source = "Biometric" },
            new() { EventId = "p2", Timestamp = new DateTime(2026, 8, 12, 16, 7, 44), Direction = "OUT", Source = "Biometric" }
        };
        daily.PunchTimelineJson = AttendanceTimelineEvaluator.SerializeTimeline(timeline);

        _context.ShiftDefinitions.Add(officeShift);
        _context.Employees.Add(emp);
        _context.DailyAttendances.Add(daily);
        await _context.SaveChangesAsync();

        var preview = await _sut.PreviewTimelineAsync(daily.Id, new TimelinePreviewRequest
        {
            TimelinePunches = timeline
        });
        preview.Success.Should().BeTrue();
        preview.Data!.WorkedMinutes.Should().Be(464);     // 7h 44m raw physical time
        preview.Data.PayableMinutes.Should().Be(427);     // 7h 07m counted from 09:00 shift start
        preview.Data.EarlyLeaveMinutes.Should().Be(112);  // 16:07:44 -> 18:00:00
        preview.Data.OvertimeMinutes.Should().Be(0);
    }

    [Fact]
    public async Task ResolveException_DayShiftAbsentWithNightShift_KeepsBothIndependentInSummary()
    {
        var dayShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Day Shift (10h)",
            ShiftStart = new TimeOnly(8, 0),
            ShiftEnd = new TimeOnly(18, 0),
            ShiftDurationMinutes = 600,
            IsActive = true
        };
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-DN-01",
            FullName = "Night Cover Worker",
            Category = "Factory",
            Status = "Active",
            ShiftDefinition = dayShift
        };
        var daily = new DailyAttendance
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 8, 10),
            HasException = true,
            ExceptionType = "UNSCHEDULED_NIGHT_SHIFT",
            CreatedBy = "test"
        };
        var nightPunches = new List<PunchTimelineItemDto>
        {
            new() { EventId = "n1", Timestamp = new DateTime(2026, 8, 10, 18, 0, 0), Direction = "IN", Source = "Biometric" },
            new() { EventId = "n2", Timestamp = new DateTime(2026, 8, 11, 8, 0, 0), Direction = "OUT", Source = "Biometric" }
        };
        daily.PunchTimelineJson = AttendanceTimelineEvaluator.SerializeTimeline(nightPunches);

        _context.ShiftDefinitions.Add(dayShift);
        _context.Employees.Add(emp);
        _context.DailyAttendances.Add(daily);
        await _context.SaveChangesAsync();

        var resolveRes = await _sut.ResolveExceptionAsync(daily.Id, new ResolveAttendanceExceptionRequest
        {
            TimelinePunches = nightPunches,
            MarkDayAbsent = true,
            ApproveAsNightShift = true,
            ApprovedMultiplier = 1.5m,
            ApproveOvertime = false,
            ResolutionNotes = "Skipped day shift; completed 14h night shift"
        }, "hr.admin");

        resolveRes.Success.Should().BeTrue();
        resolveRes.Data!.IsAbsent.Should().BeTrue();
        resolveRes.Data.IsNightShift.Should().BeTrue();
        resolveRes.Data.WorkedMinutes.Should().Be(840);
        resolveRes.Data.PayableMinutes.Should().Be(0);
        resolveRes.Data.IsResolved.Should().BeTrue();
        resolveRes.Data.HasException.Should().BeFalse();

        var summary = await _context.AttendanceSummaries.FirstAsync(s => s.EmployeeId == emp.Id && s.MonthYear == "2026-08");
        summary.AbsentDays.Should().BeGreaterThanOrEqualTo(1);
        summary.NightShiftsCount.Should().Be(1);
        summary.NightShiftMinutes.Should().Be(840);
    }

    [Fact]
    public async Task PreviewTimeline_ScenarioA_PurePostMidnightNightShift_CountsAllHoursWithNoFalseEarlyLeave()
    {
        var officeShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Day Shift (9.0h - Office)",
            ShiftStart = new TimeOnly(9, 0),
            ShiftEnd = new TimeOnly(18, 0),
            ShiftDurationMinutes = 540,
            IsActive = true
        };
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-NIGHT-ONLY",
            FullName = "Post Midnight Night Worker",
            Category = "Factory",
            Status = "Active",
            ShiftDefinition = officeShift
        };
        var daily = new DailyAttendance
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 8, 12),
            HasException = true,
            ExceptionType = "UNSCHEDULED_NIGHT_SHIFT",
            CreatedBy = "test"
        };
        var nightOnlyPunches = new List<PunchTimelineItemDto>
        {
            new() { EventId = "p1", Timestamp = new DateTime(2026, 8, 12, 0, 30, 0), Direction = "IN", Source = "Biometric" },
            new() { EventId = "p2", Timestamp = new DateTime(2026, 8, 12, 6, 0, 0), Direction = "OUT", Source = "Biometric" }
        };
        daily.PunchTimelineJson = AttendanceTimelineEvaluator.SerializeTimeline(nightOnlyPunches);

        _context.ShiftDefinitions.Add(officeShift);
        _context.Employees.Add(emp);
        _context.DailyAttendances.Add(daily);
        await _context.SaveChangesAsync();

        var preview = await _sut.PreviewTimelineAsync(daily.Id, new TimelinePreviewRequest
        {
            TimelinePunches = nightOnlyPunches,
            ApproveAsNightShift = true,
            ApprovedMultiplier = 1.5m
        });
        preview.Success.Should().BeTrue();
        preview.Data!.WorkedMinutes.Should().Be(330);
        preview.Data.PayableMinutes.Should().Be(330);
        preview.Data.EarlyLeaveMinutes.Should().Be(0);
        preview.Data.HasException.Should().BeFalse();
        preview.Data.IsNightShift.Should().BeTrue();
    }

    [Fact]
    public async Task PreviewTimeline_ScenarioB_ContinuousDayPlusNightWithEarlyArrival_KeepsPreShift38mExcluded()
    {
        var officeShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Day Shift (9.0h - Office)",
            ShiftStart = new TimeOnly(9, 0),
            ShiftEnd = new TimeOnly(18, 0),
            ShiftDurationMinutes = 540,
            IsActive = true
        };
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-DN-CONT",
            FullName = "Day Plus Night Worker",
            Category = "Factory",
            Status = "Active",
            ShiftDefinition = officeShift
        };
        var daily = new DailyAttendance
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 8, 12),
            HasException = true,
            ExceptionType = "UNSCHEDULED_NIGHT_SHIFT",
            CreatedBy = "test"
        };
        var punches = new List<PunchTimelineItemDto>
        {
            new() { EventId = "p1", Timestamp = new DateTime(2026, 8, 12, 8, 22, 0), Direction = "IN", Source = "Biometric" },
            new() { EventId = "p2", Timestamp = new DateTime(2026, 8, 12, 19, 18, 0), Direction = "OUT", Source = "Biometric" },
            new() { EventId = "p3", Timestamp = new DateTime(2026, 8, 12, 19, 21, 0), Direction = "IN", Source = "Biometric" },
            new() { EventId = "p4", Timestamp = new DateTime(2026, 8, 13, 8, 30, 0), Direction = "OUT", Source = "Biometric" }
        };
        daily.PunchTimelineJson = AttendanceTimelineEvaluator.SerializeTimeline(punches);

        _context.ShiftDefinitions.Add(officeShift);
        _context.Employees.Add(emp);
        _context.DailyAttendances.Add(daily);
        await _context.SaveChangesAsync();

        var preview = await _sut.PreviewTimelineAsync(daily.Id, new TimelinePreviewRequest
        {
            TimelinePunches = punches,
            ApproveAsNightShift = true,
            ApprovedMultiplier = 1.5m,
            ApproveOvertime = true
        });
        preview.Success.Should().BeTrue();
        preview.Data!.WorkedMinutes.Should().Be(1445);  // 24h 05m raw scans
        preview.Data.PayableMinutes.Should().Be(1407);  // 23h 27m (38m before 09:00 excluded)
        preview.Data.OvertimeMinutes.Should().Be(867);  // 14h 27m OT (1407 - 540)
        preview.Data.IsNightShift.Should().BeTrue();
    }
}
