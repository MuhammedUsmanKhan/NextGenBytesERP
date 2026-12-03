using FluentAssertions;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;
using NextGenBytes.ERP.Infrastructure.Payroll.Services;
using NextGenBytes.ERP.UnitTests.Payroll.Fixtures;
using Xunit;

namespace NextGenBytes.ERP.UnitTests.Payroll;

public sealed class ShiftPairingEngineTests
{
    private readonly ShiftPairingEngine _sut = new();

    private readonly Employee _dayEmployee = new()
    {
        Id = Guid.NewGuid(),
        Code = "EMP-001",
        FullName = "Navaid Shaikh",
        BiometricDeviceId = "2",
        Status = "Active"
    };

    private readonly ShiftDefinition _standardDayShift = new()
    {
        Id = Guid.NewGuid(),
        Name = "Standard Day Shift (10h)",
        ShiftStart = new TimeOnly(8, 0),
        ShiftEnd = new TimeOnly(18, 0),
        ShiftDurationMinutes = 600,
        GraceLateMinutes = 10,
        GraceMode = GraceDeductionMode.DeductAllFromStart,
        IsOvernightShift = false,
        NightShiftStart = new TimeOnly(18, 0),
        NightShiftEnd = new TimeOnly(6, 0),
        IsActive = true
    };

    // ==========================================
    // DAY SHIFT SCENARIOS (1 to 10)
    // ==========================================

    [Fact]
    public void Scenario01_ThreeConsecutiveDays_ProducesThreeCleanRecords_NoNightShiftLeakage()
    {
        // Mon Aug 3, Tue Aug 4, Wed Aug 5 (or Aug 10, 11, 12)
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 5, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 18, 6, 0) },

            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 11, 8, 4, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 11, 18, 7, 0) },

            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 12, 8, 3, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 12, 18, 5, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-01",
            "tester");

        daily.Should().HaveCount(3);
        foreach (var rec in daily)
        {
            rec.IsNightShift.Should().BeFalse();
            rec.HasException.Should().BeFalse();
            rec.IsSinglePunchMissing.Should().BeFalse();
            rec.LateMinutes.Should().Be(0);
            rec.WorkedMinutes.Should().BeInRange(590, 615);
        }
    }

    [Fact]
    public void Scenario02_SixDayRunMonSat_WithSundayGap_ThenNextWeek_AllClean()
    {
        var punches = new List<RawPunchLog>();
        // Week 1: Mon Aug 3 to Sat Aug 8
        for (int day = 3; day <= 8; day++)
        {
            punches.Add(new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, day, 8, 2, 0) });
            punches.Add(new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, day, 18, 3, 0) });
        }
        // Sunday Aug 9: Gap (no punches)
        // Week 2: Mon Aug 10 to Sat Aug 15
        for (int day = 10; day <= 15; day++)
        {
            punches.Add(new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, day, 8, 1, 0) });
            punches.Add(new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, day, 18, 4, 0) });
        }

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-02",
            "tester");

        daily.Should().HaveCount(12);
        daily.Should().OnlyContain(d => !d.IsNightShift && !d.HasException && d.WorkedMinutes >= 600);
    }

    [Fact]
    public void Scenario03_LoneMorningPunch_FlagsMissingCheckout_NextMorningRemainsOnOwnDate()
    {
        var punches = new List<RawPunchLog>
        {
            // Aug 27: Morning punch only (forgot checkout or device missed)
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 27, 8, 12, 0) },
            // Aug 28: Clean day
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 28, 8, 5, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 28, 18, 5, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-03",
            "tester");

        daily.Should().HaveCount(2);

        var aug27 = daily.First(d => d.Date == new DateOnly(2026, 8, 27));
        aug27.HasException.Should().BeTrue();
        aug27.IsSinglePunchMissing.Should().BeTrue();
        aug27.ExceptionType.Should().Be("MISSING_CHECKOUT");
        aug27.FirstPunchIn.Should().Be(new TimeOnly(8, 12));
        aug27.LastPunchOut.Should().BeNull();
        aug27.LateMinutes.Should().Be(12); // Late computed from morning punch (> 10m grace)

        var aug28 = daily.First(d => d.Date == new DateOnly(2026, 8, 28));
        aug28.HasException.Should().BeFalse();
        aug28.FirstPunchIn.Should().Be(new TimeOnly(8, 5));
        aug28.LastPunchOut.Should().Be(new TimeOnly(18, 5));
    }

    [Fact]
    public void Scenario04_LoneEveningPunch_FlagsMissingCheckin_LateMinutesZero_DoesNotClaimNextDay()
    {
        var punches = new List<RawPunchLog>
        {
            // Aug 3: Evening punch only (device missed morning)
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 3, 18, 16, 0) },
            // Aug 4: Regular morning punch
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 4, 8, 5, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 4, 18, 5, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-04",
            "tester");

        daily.Should().HaveCount(2);

        var aug3 = daily.First(d => d.Date == new DateOnly(2026, 8, 3));
        aug3.HasException.Should().BeTrue();
        aug3.IsSinglePunchMissing.Should().BeTrue();
        aug3.ExceptionType.Should().Be("MISSING_CHECKIN");
        aug3.FirstPunchIn.Should().BeNull();
        aug3.LastPunchOut.Should().Be(new TimeOnly(18, 16));
        aug3.LateMinutes.Should().Be(0); // MUST NEVER PRODUCE ~600 late minutes!
        aug3.IsAbsent.Should().BeFalse();

        var aug4 = daily.First(d => d.Date == new DateOnly(2026, 8, 4));
        aug4.HasException.Should().BeFalse();
        aug4.FirstPunchIn.Should().Be(new TimeOnly(8, 5));
    }

    [Fact]
    public void Scenario05_DuplicatePunchesWithinWindow_FiltersDuplicate_DayStaysClean()
    {
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 11, 8, 5, 59) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 11, 18, 6, 51) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 11, 18, 6, 51) } // Identical duplicate
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-05",
            "tester");

        daily.Should().HaveCount(1);
        daily[0].HasException.Should().BeFalse();
        daily[0].WorkedMinutes.Should().Be(600);
        daily[0].FirstPunchIn.Should().Be(new TimeOnly(8, 5, 59));
        daily[0].LastPunchOut.Should().Be(new TimeOnly(18, 6, 51));
    }

    [Fact]
    public void Scenario06_DeviceStatusFlagIgnored_MorningPunchTreatedAsMorning()
    {
        // Biometric device says in/out status type is unreliable (e.g. marked as Out PunchState = 1)
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 31, 7, 51, 44), PunchState = 1 }
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-06",
            "tester");

        daily.Should().HaveCount(1);
        daily[0].Date.Should().Be(new DateOnly(2026, 8, 31));
        daily[0].FirstPunchIn.Should().Be(new TimeOnly(7, 51, 44));
        daily[0].ExceptionType.Should().Be("MISSING_CHECKOUT");
    }

    [Fact]
    public void Scenario07_StaysLateUntil1905_CalculatesOvertime_LeavesEarly_CalculatesEarlyLeave()
    {
        // Aug 8: Stays late until 19:05 (65 mins OT over 600m shift)
        var punchesLate = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 8, 8, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 8, 19, 5, 0) }
        };

        var daily1 = _sut.PairAndComputeDailyAttendance(punchesLate, [_dayEmployee], [_standardDayShift], [], "BATCH-07A", "tester");
        daily1[0].IsNightShift.Should().BeFalse();
        daily1[0].WorkedMinutes.Should().Be(665);
        daily1[0].OvertimeMinutes.Should().Be(65);

        // Aug 10: Leaves early at 17:30 (30 mins early leave)
        var punchesEarly = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 17, 30, 0) }
        };

        var daily2 = _sut.PairAndComputeDailyAttendance(punchesEarly, [_dayEmployee], [_standardDayShift], [], "BATCH-07B", "tester");
        daily2[0].EarlyLeaveMinutes.Should().Be(30);
    }

    [Fact]
    public void Scenario08_WorksOnSundayOrHoliday_EntireWorkedTimeCountsAsOvertime()
    {
        // Aug 2, 2026 is Sunday
        var punchesSunday = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 2, 9, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 2, 17, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punchesSunday,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-08",
            "tester");

        daily.Should().HaveCount(1);
        daily[0].IsWeekend.Should().BeTrue();
        daily[0].WorkedMinutes.Should().Be(480);
        daily[0].OvertimeMinutes.Should().Be(480);
    }

    [Fact]
    public void Scenario09_EveningPunchFollowedByMorningPunchBeyondMaxShiftHours_NotPairedAsSingleShift()
    {
        // Worker punches at 18:00, then next punch is 16 hours later at 10:00 (> 14h MaxShiftHours)
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 18, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 11, 10, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-09",
            "tester");

        // Should NOT pair across days since 16h > MaxShiftHours 14h!
        daily.Should().HaveCount(2);
        var aug10 = daily.First(d => d.Date == new DateOnly(2026, 8, 10));
        var aug11 = daily.First(d => d.Date == new DateOnly(2026, 8, 11));

        aug10.IsSinglePunchMissing.Should().BeTrue();
        aug11.IsSinglePunchMissing.Should().BeTrue();
    }

    [Fact]
    public void Scenario10_NoPunchesOnWorkingDay_NoRecordCreated_NoFalsePostNightRestExcuse()
    {
        // No punches for this employee
        var punches = new List<RawPunchLog>();

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-10",
            "tester");

        daily.Should().BeEmpty();
    }

    // ==========================================
    // NIGHT SHIFT SCENARIOS (11 to 16)
    // ==========================================

    [Fact]
    public void Scenario11_RosterNightShift_InEvening_OutMorning_CreatesOneRecordOnStartDate()
    {
        var rosterAssignment = new ShiftRosterAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = _dayEmployee.Id,
            Date = new DateOnly(2026, 8, 10),
            ShiftName = "Scheduled Night Shift (10h)",
            ShiftStart = new TimeOnly(20, 0),
            ShiftEnd = new TimeOnly(6, 0),
            ShiftDurationMinutes = 600,
            IsOvernightShift = true,
            PayMultiplier = 1.5m,
            ExcuseOverlappingDayShift = true,
            CreatedBy = "supervisor"
        };

        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 20, 5, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 11, 6, 10, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-11",
            "tester",
            [rosterAssignment]);

        // Shift record on Aug 10
        var nightRecord = daily.First(d => d.Date == new DateOnly(2026, 8, 10));
        nightRecord.IsNightShift.Should().BeTrue();
        nightRecord.WorkedMinutes.Should().Be(605);
        nightRecord.ShiftPayMultiplier.Should().Be(1.5m);
        nightRecord.HasException.Should().BeFalse();

        // Roster-controlled rest: engine does NOT inject synthetic record on Aug 11
        daily.Any(d => d.Date == new DateOnly(2026, 8, 11)).Should().BeFalse();
    }

    [Fact]
    public void Scenario12_DefaultOvernightEmployee_WorkingFiveConsecutiveNights_FiveCleanRecordsNoLeakage()
    {
        var overnightShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Overnight Factory Shift (10h)",
            ShiftStart = new TimeOnly(20, 0),
            ShiftEnd = new TimeOnly(6, 0),
            ShiftDurationMinutes = 600,
            GraceLateMinutes = 10,
            GraceMode = GraceDeductionMode.DeductAllFromStart,
            IsOvernightShift = true,
            IsActive = true
        };

        var nightEmp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-NIGHT",
            FullName = "Tariq Mahmood",
            Status = "Active",
            ShiftDefinition = overnightShift
        };

        var punches = new List<RawPunchLog>();
        // 5 consecutive nights: Aug 10, 11, 12, 13, 14
        for (int day = 10; day <= 14; day++)
        {
            punches.Add(new() { EmployeeId = nightEmp.Id, PunchTimestamp = new DateTime(2026, 8, day, 20, 5, 0) });
            punches.Add(new() { EmployeeId = nightEmp.Id, PunchTimestamp = new DateTime(2026, 8, day + 1, 6, 5, 0) });
        }

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [nightEmp],
            [overnightShift],
            [],
            "BATCH-12",
            "tester");

        var nightRecords = daily.Where(d => d.WorkedMinutes > 0).ToList();
        nightRecords.Should().HaveCount(5);
        nightRecords.Should().OnlyContain(d => d.IsNightShift && !d.HasException && d.WorkedMinutes == 600);
    }

    [Fact]
    public void Scenario13_NightScheduledEmployee_PunchesOnlyInDaytime_FlagsShiftMismatch()
    {
        var overnightShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Night Shift",
            ShiftStart = new TimeOnly(20, 0),
            ShiftEnd = new TimeOnly(6, 0),
            ShiftDurationMinutes = 600,
            IsOvernightShift = true,
            IsActive = true
        };

        var nightEmp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-NIGHT",
            FullName = "Tariq Mahmood",
            ShiftDefinition = overnightShift
        };

        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = nightEmp.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 0, 0) },
            new() { EmployeeId = nightEmp.Id, PunchTimestamp = new DateTime(2026, 8, 10, 18, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [nightEmp],
            [overnightShift],
            [],
            "BATCH-13",
            "tester");

        daily.Should().HaveCount(1);
        daily[0].HasException.Should().BeTrue();
        daily[0].ExceptionType.Should().Be("SHIFT_MISMATCH");
    }

    [Fact]
    public void Scenario14_DayScheduledEmployee_UnscheduledFirstPunchAtNight_FlagsUnscheduledNightShift()
    {
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 21, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 11, 7, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-14",
            "tester");

        var record = daily.First(d => d.Date == new DateOnly(2026, 8, 10));
        record.IsNightShift.Should().BeTrue();
        record.HasException.Should().BeTrue();
        record.ExceptionType.Should().Be("UNSCHEDULED_NIGHT_SHIFT");
        record.PendingPayMultiplier.Should().Be(1.5m);
    }

    [Fact]
    public void Scenario15_RotatingRoster_DayThenNightThenRest_BindsCorrectlyByDate()
    {
        var rosterNight = new ShiftRosterAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = _dayEmployee.Id,
            Date = new DateOnly(2026, 8, 11),
            ShiftName = "Night Shift",
            ShiftStart = new TimeOnly(20, 0),
            ShiftEnd = new TimeOnly(6, 0),
            ShiftDurationMinutes = 600,
            IsOvernightShift = true,
            PayMultiplier = 1.5m,
            ExcuseOverlappingDayShift = true
        };

        var punches = new List<RawPunchLog>
        {
            // Aug 10: Day Shift
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 18, 0, 0) },
            // Aug 11: Night Shift
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 11, 20, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 12, 6, 0, 0) }
            // Aug 12: Rest day
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-15",
            "tester",
            [rosterNight]);

        var aug10 = daily.First(d => d.Date == new DateOnly(2026, 8, 10));
        aug10.IsNightShift.Should().BeFalse();

        var aug11 = daily.First(d => d.Date == new DateOnly(2026, 8, 11));
        aug11.IsNightShift.Should().BeTrue();

        // Roster-controlled: Aug 12 has no punches, so no synthetic phantom record is injected
        daily.Any(d => d.Date == new DateOnly(2026, 8, 12)).Should().BeFalse();
    }

    [Fact]
    public void Scenario16_NightShiftFollowedByDayShiftSameEvening_NoPunchAssignedTwice()
    {
        var rosterNight = new ShiftRosterAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = _dayEmployee.Id,
            Date = new DateOnly(2026, 8, 10),
            ShiftName = "Night Shift",
            ShiftStart = new TimeOnly(20, 0),
            ShiftEnd = new TimeOnly(6, 0),
            ShiftDurationMinutes = 600,
            IsOvernightShift = true,
            PayMultiplier = 1.5m
        };

        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 20, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 11, 6, 0, 0) },
            // Evening of Aug 11 starts another shift
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 11, 20, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 12, 6, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-16",
            "tester",
            [rosterNight]);

        var aug10 = daily.First(d => d.Date == new DateOnly(2026, 8, 10));
        aug10.WorkedMinutes.Should().Be(600);

        var aug11 = daily.First(d => d.Date == new DateOnly(2026, 8, 11));
        aug11.WorkedMinutes.Should().Be(600);
    }

    // ==========================================
    // GRACE AND SETTINGS SCENARIOS (17 to 22)
    // ==========================================

    [Fact]
    public void Scenario17_Grace10_DeductAllFromStart_CalculatesLateMinutesCorrectly()
    {
        // 08:10:06 is within 10 min grace -> Late = 0
        var p1 = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 10, 6) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 18, 0, 0) }
        };
        var d1 = _sut.PairAndComputeDailyAttendance(p1, [_dayEmployee], [_standardDayShift], [], "B17A", "tester");
        d1[0].LateMinutes.Should().Be(0);

        // 08:11:03 breaches 10 min grace -> Late = 11
        var p2 = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 11, 8, 11, 3) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 11, 18, 0, 0) }
        };
        var d2 = _sut.PairAndComputeDailyAttendance(p2, [_dayEmployee], [_standardDayShift], [], "B17B", "tester");
        d2[0].LateMinutes.Should().Be(11);

        // 08:13:01 breaches 10 min grace -> Late = 13
        var p3 = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 12, 8, 13, 1) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 12, 18, 0, 0) }
        };
        var d3 = _sut.PairAndComputeDailyAttendance(p3, [_dayEmployee], [_standardDayShift], [], "B17C", "tester");
        d3[0].LateMinutes.Should().Be(13);
    }

    [Fact]
    public void Scenario18_Grace10_DeductExcessOnly_CalculatesExcessLateMinutes()
    {
        var shiftExcess = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Excess Mode Shift",
            ShiftStart = new TimeOnly(8, 0),
            ShiftEnd = new TimeOnly(18, 0),
            ShiftDurationMinutes = 600,
            GraceLateMinutes = 10,
            GraceMode = GraceDeductionMode.DeductExcessPastGrace,
            IsActive = true
        };

        // 08:13 -> 13 - 10 = 3 mins late
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 13, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 18, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [_dayEmployee], [shiftExcess], [], "B18", "tester");
        daily[0].LateMinutes.Should().Be(3);
    }

    [Fact]
    public void Scenario19_Grace0_EveryMinutePunchedLateIsDeducted()
    {
        var shiftNoGrace = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Strict Zero Grace Shift",
            ShiftStart = new TimeOnly(8, 0),
            ShiftEnd = new TimeOnly(18, 0),
            ShiftDurationMinutes = 600,
            GraceLateMinutes = 0,
            GraceMode = GraceDeductionMode.DeductAllFromStart,
            IsActive = true
        };

        // 08:01 -> Late = 1 min
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 1, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 18, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [_dayEmployee], [shiftNoGrace], [], "B19", "tester");
        daily[0].LateMinutes.Should().Be(1);
    }

    [Fact]
    public void Scenario20_ShiftGraceZeroOrNull_FallsBackToCompanyAttendanceRules()
    {
        var shiftWithZeroGrace = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Shift Without Custom Grace",
            ShiftStart = new TimeOnly(8, 0),
            ShiftEnd = new TimeOnly(18, 0),
            ShiftDurationMinutes = 600,
            GraceLateMinutes = null, // Should fallback to company rules
            IsActive = true
        };

        var customRules = new AttendanceRulesDto
        {
            GraceLateMinutes = 15, // Company wide 15 min grace
            GraceMode = GraceDeductionMode.DeductAllFromStart
        };

        // 08:14 is within company 15 min grace -> Late = 0
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 14, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 18, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [shiftWithZeroGrace],
            [],
            "B20",
            "tester",
            rules: customRules);

        daily[0].LateMinutes.Should().Be(0);
    }

    [Fact]
    public void Scenario21_RosterShiftUsesOwnGrace_NotHardcoded15()
    {
        var rosterCustomGrace = new ShiftRosterAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = _dayEmployee.Id,
            Date = new DateOnly(2026, 8, 10),
            ShiftName = "Custom Roster Shift",
            ShiftStart = new TimeOnly(8, 0),
            ShiftEnd = new TimeOnly(18, 0),
            ShiftDurationMinutes = 600,
            GraceLateMinutes = 5, // Strict 5 minute grace for this special assignment
            GraceMode = GraceDeductionMode.DeductAllFromStart
        };

        // 08:08 exceeds 5 min grace -> Late = 8
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 8, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 18, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "B21",
            "tester",
            [rosterCustomGrace]);

        daily[0].LateMinutes.Should().Be(8);
    }

    [Fact]
    public void Scenario22_RulesValidation_RejectsInvalidValues_PreservesDefaults()
    {
        var rules = new AttendanceRulesDto();

        rules.GraceLateMinutes.Should().Be(10);
        rules.GraceMode.Should().Be(GraceDeductionMode.DeductAllFromStart);
        rules.DuplicateScanWindowSeconds.Should().Be(60);
        rules.MaxShiftHours.Should().Be(14);
        rules.OvertimeThresholdMinutes.Should().Be(15);
        rules.MorningCutoffTime.Should().Be(new TimeOnly(12, 0));
        rules.EveningCutoffTime.Should().Be(new TimeOnly(16, 0));
        rules.DeviceGapThresholdPercentage.Should().Be(50.0m);
    }

    // ==========================================
    // INVARIANT AND RESOLUTION ORDER (23)
    // ==========================================

    [Fact]
    public void Scenario23_ResolveShiftHierarchy_RosterOverEmpShiftOverDeptShiftOverSystemDefault()
    {
        var deptId = Guid.NewGuid();
        var deptShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            DepartmentId = deptId,
            Name = "Department Shift",
            ShiftStart = new TimeOnly(9, 0),
            ShiftEnd = new TimeOnly(17, 0),
            ShiftDurationMinutes = 480,
            IsActive = true
        };

        var empWithDept = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-DEPT",
            DepartmentId = deptId
        };

        var rules = new AttendanceRulesDto();
        var resolved = ShiftPairingEngine.ResolveShift(empWithDept, new DateOnly(2026, 8, 10), [], [deptShift], rules);

        resolved.Name.Should().Be("Department Shift");
        resolved.ShiftStart.Should().Be(new TimeOnly(9, 0));
    }

    // ==========================================
    // REAL WORLD DATA REGRESSION TESTS (24 & 25)
    // ==========================================

    [Fact]
    public void Scenario24_RealWorldAttlogRegression_NavaidShaikh_16Clean_4SinglePunches_0NightShifts()
    {
        var punches = AttlogAugust2026Fixtures.GetNavaidShaikhPunches(_dayEmployee.Id);

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-NAVAID-AUG2026",
            "tester");

        // Verify total attendance days recorded: exactly 20 distinct days punched
        daily.Should().HaveCount(20);

        // Verify 0 false night shifts! (Bug regression)
        daily.Should().OnlyContain(d => !d.IsNightShift);

        // Verify 4 single-punch days: Aug 3, 4, 27, 31
        var singlePunchDays = daily.Where(d => d.IsSinglePunchMissing).ToList();
        singlePunchDays.Should().HaveCount(4);

        var aug3 = singlePunchDays.First(d => d.Date == new DateOnly(2026, 8, 3));
        aug3.ExceptionType.Should().Be("MISSING_CHECKIN");
        aug3.LateMinutes.Should().Be(0);

        var aug4 = singlePunchDays.First(d => d.Date == new DateOnly(2026, 8, 4));
        aug4.ExceptionType.Should().Be("MISSING_CHECKIN");
        aug4.LateMinutes.Should().Be(0);

        var aug27 = singlePunchDays.First(d => d.Date == new DateOnly(2026, 8, 27));
        aug27.ExceptionType.Should().Be("MISSING_CHECKOUT");

        var aug31 = singlePunchDays.First(d => d.Date == new DateOnly(2026, 8, 31));
        aug31.ExceptionType.Should().Be("MISSING_CHECKOUT");

        // Verify 16 clean days
        var cleanDays = daily.Where(d => !d.HasException).ToList();
        cleanDays.Should().HaveCount(16);

        // Verify total late minutes is exactly 13 minutes (Aug 15 punch at 08:13:17)
        daily.Sum(d => d.LateMinutes).Should().Be(13);
    }

    [Fact]
    public void Scenario25_RealWorldAttlogRegression_AbdulRasheed_16Clean_5SinglePunches_0NightShifts()
    {
        var rasheed = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-025",
            FullName = "Abdul Rasheed",
            BiometricDeviceId = "25",
            Status = "Active"
        };

        var punches = AttlogAugust2026Fixtures.GetAbdulRasheedPunches(rasheed.Id);

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [rasheed],
            [_standardDayShift],
            [],
            "BATCH-RASHEED-AUG2026",
            "tester");

        // Verify total attendance days: exactly 21 days
        daily.Should().HaveCount(21);

        // Verify 0 false night shifts! (Bug regression)
        daily.Should().OnlyContain(d => !d.IsNightShift);

        // Verify 5 single-punch days: Aug 3, 4, 5, 27, 31
        var singlePunchDays = daily.Where(d => d.IsSinglePunchMissing).ToList();
        singlePunchDays.Should().HaveCount(5);

        var aug3 = singlePunchDays.First(d => d.Date == new DateOnly(2026, 8, 3));
        aug3.ExceptionType.Should().Be("MISSING_CHECKIN");
        aug3.LateMinutes.Should().Be(0);

        var aug4 = singlePunchDays.First(d => d.Date == new DateOnly(2026, 8, 4));
        aug4.ExceptionType.Should().Be("MISSING_CHECKIN");
        aug4.LateMinutes.Should().Be(0);

        var aug5 = singlePunchDays.First(d => d.Date == new DateOnly(2026, 8, 5));
        aug5.ExceptionType.Should().Be("MISSING_CHECKIN");
        aug5.LateMinutes.Should().Be(0);

        var aug27 = singlePunchDays.First(d => d.Date == new DateOnly(2026, 8, 27));
        aug27.ExceptionType.Should().Be("MISSING_CHECKOUT");

        var aug31 = singlePunchDays.First(d => d.Date == new DateOnly(2026, 8, 31));
        aug31.ExceptionType.Should().Be("MISSING_CHECKOUT");

        // Verify 16 clean days
        var cleanDays = daily.Where(d => !d.HasException).ToList();
        cleanDays.Should().HaveCount(16);

        // Verify total late minutes is exactly 24 minutes (Aug 12: 13 mins + Aug 19: 11 mins)
        daily.Sum(d => d.LateMinutes).Should().Be(24);
    }

    [Fact]
    public void Continuous24HourCycle_NightShiftAndDay2Gate_ProcessedCleanlyWithoutSyntheticCollision()
    {
        var rosterNight = new ShiftRosterAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = _dayEmployee.Id,
            Date = new DateOnly(2026, 11, 10),
            ShiftName = "Night Extra Duty",
            ShiftStart = new TimeOnly(18, 0),
            ShiftEnd = new TimeOnly(8, 0),
            ShiftDurationMinutes = 840,
            IsOvernightShift = true,
            PayMultiplier = 1.5m,
            ExcuseOverlappingDayShift = false
        };

        var punches = new List<RawPunchLog>
        {
            // Night shift punches: In at 18:00 Nov 10, Out at 08:00 Nov 11
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 11, 10, 18, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 11, 11, 8, 0, 0) },
            // Day 2 Attendance Gate: In at 08:05 Nov 11, Out at 12:00 Nov 11 (4 hours)
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 11, 11, 8, 5, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 11, 11, 12, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-24H",
            "tester",
            [rosterNight]);

        // Nov 10 night shift: paired cleanly across midnight
        var nov10 = daily.First(d => d.Date == new DateOnly(2026, 11, 10));
        nov10.IsNightShift.Should().BeTrue();
        nov10.WorkedMinutes.Should().Be(840);
        nov10.ShiftPayMultiplier.Should().Be(1.5m);

        // Nov 11 Day 2 Attendance Gate: 4 hours worked, marks employee as Present (no phantom collision!)
        var nov11 = daily.First(d => d.Date == new DateOnly(2026, 11, 11));
        nov11.WorkedMinutes.Should().Be(235); // 08:05 to 12:00
        nov11.IsAbsent.Should().BeFalse();
        nov11.IsBaseWageApproved.Should().BeTrue();
        nov11.IsExcusedPostNightRest.Should().BeFalse();
    }

    [Fact]
    public void Continuous24HourCycle_FullSixPunchSequence_CalculatesBasePlusNightOvertimeWithoutStranding()
    {
        // Full continuous 24h+ cycle:
        // Day 1 (Nov 10): 08:00 In, 18:00 Out (10h standard day shift)
        // Night 1 (Nov 10): 18:05 In, 08:00 Nov 11 Out (13h 55m night overtime)
        // Day 2 (Nov 11): 08:05 In, 12:00 Out (4h gate, marks Present)
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 11, 10, 8, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 11, 10, 18, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 11, 10, 18, 5, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 11, 11, 8, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 11, 11, 8, 5, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 11, 11, 12, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-24H-FULL",
            "tester");

        daily.Should().HaveCount(2);

        var nov10 = daily.First(d => d.Date == new DateOnly(2026, 11, 10));
        nov10.TotalPunches.Should().Be(4);
        nov10.FirstPunchIn.Should().Be(new TimeOnly(8, 0));
        nov10.LastPunchOut.Should().Be(new TimeOnly(8, 0));
        nov10.WorkedMinutes.Should().Be(1435); // 600m day + 835m night session
        nov10.OvertimeMinutes.Should().Be(835); // 13h 55m extra night overtime
        nov10.IsNightShift.Should().BeTrue();
        nov10.LateMinutes.Should().Be(0);
        nov10.EarlyLeaveMinutes.Should().Be(0); // Next morning 08:00 punch must NOT cause 600 early leave mins

        var nov11 = daily.First(d => d.Date == new DateOnly(2026, 11, 11));
        nov11.TotalPunches.Should().Be(2);
        nov11.FirstPunchIn.Should().Be(new TimeOnly(8, 5));
        nov11.LastPunchOut.Should().Be(new TimeOnly(12, 0));
        nov11.WorkedMinutes.Should().Be(235);
        nov11.IsAbsent.Should().BeFalse();
        nov11.IsBaseWageApproved.Should().BeTrue();
        nov11.IsExcusedPostNightRest.Should().BeFalse();
    }

    [Fact]
    public void ThreeShiftRotationalFactory_MorningAfternoonNight_PairedAccuratelyWithoutCrossShiftLeakage()
    {
        var morningEmp = new Employee { Id = Guid.NewGuid(), Code = "EMP-M", FullName = "Morning Worker" };
        var afternoonEmp = new Employee { Id = Guid.NewGuid(), Code = "EMP-A", FullName = "Afternoon Worker" };
        var nightEmp = new Employee { Id = Guid.NewGuid(), Code = "EMP-N", FullName = "Night Worker" };

        var morningShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Morning Shift (6-14)",
            ShiftStart = new TimeOnly(6, 0),
            ShiftEnd = new TimeOnly(14, 0),
            ShiftDurationMinutes = 480,
            GraceLateMinutes = 10,
            EarlyArrivalMarginMinutes = 120,
            MaxOvertimeMarginMinutes = 360,
            IsActive = true
        };

        var afternoonShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Afternoon Shift (14-22)",
            ShiftStart = new TimeOnly(14, 0),
            ShiftEnd = new TimeOnly(22, 0),
            ShiftDurationMinutes = 480,
            GraceLateMinutes = 10,
            EarlyArrivalMarginMinutes = 120,
            MaxOvertimeMarginMinutes = 360,
            IsActive = true
        };

        var nightShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Night Shift (22-6)",
            ShiftStart = new TimeOnly(22, 0),
            ShiftEnd = new TimeOnly(6, 0),
            ShiftDurationMinutes = 480,
            GraceLateMinutes = 10,
            IsOvernightShift = true,
            EarlyArrivalMarginMinutes = 120,
            MaxOvertimeMarginMinutes = 360,
            IsActive = true
        };

        morningEmp.ShiftDefinition = morningShift;
        afternoonEmp.ShiftDefinition = afternoonShift;
        nightEmp.ShiftDefinition = nightShift;

        var punches = new List<RawPunchLog>
        {
            // Morning: In 05:55, Out 14:05 (10m overtime)
            new() { EmployeeId = morningEmp.Id, PunchTimestamp = new DateTime(2026, 11, 10, 5, 55, 0) },
            new() { EmployeeId = morningEmp.Id, PunchTimestamp = new DateTime(2026, 11, 10, 14, 5, 0) },

            // Afternoon: In 13:58, Out 22:02
            new() { EmployeeId = afternoonEmp.Id, PunchTimestamp = new DateTime(2026, 11, 10, 13, 58, 0) },
            new() { EmployeeId = afternoonEmp.Id, PunchTimestamp = new DateTime(2026, 11, 10, 22, 2, 0) },

            // Night: In 21:55 Nov 10, Out 06:10 Nov 11 (15m overtime)
            new() { EmployeeId = nightEmp.Id, PunchTimestamp = new DateTime(2026, 11, 10, 21, 55, 0) },
            new() { EmployeeId = nightEmp.Id, PunchTimestamp = new DateTime(2026, 11, 11, 6, 10, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [morningEmp, afternoonEmp, nightEmp],
            [morningShift, afternoonShift, nightShift],
            [],
            "BATCH-3SHIFT",
            "tester");

        daily.Should().HaveCount(3);

        var mRecord = daily.First(d => d.EmployeeId == morningEmp.Id);
        mRecord.Date.Should().Be(new DateOnly(2026, 11, 10));
        mRecord.WorkedMinutes.Should().Be(490);
        mRecord.LateMinutes.Should().Be(0);
        mRecord.IsNightShift.Should().BeFalse();

        var aRecord = daily.First(d => d.EmployeeId == afternoonEmp.Id);
        aRecord.Date.Should().Be(new DateOnly(2026, 11, 10));
        aRecord.WorkedMinutes.Should().Be(484);
        aRecord.LateMinutes.Should().Be(0);
        aRecord.IsNightShift.Should().BeFalse();

        var nRecord = daily.First(d => d.EmployeeId == nightEmp.Id);
        nRecord.Date.Should().Be(new DateOnly(2026, 11, 10)); // Bound to shift start date
        nRecord.WorkedMinutes.Should().Be(495);
        nRecord.LateMinutes.Should().Be(0);
        nRecord.IsNightShift.Should().BeTrue();
    }

    [Fact]
    public void EarlyArrivalWithinConfiguredMargin_TaggedAsCheckinWithoutFalseLateOrStranding()
    {
        // Shift 08:00 - 18:00. Employee punches in at 06:30 (90 mins early, within 120m margin)
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 11, 10, 6, 30, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 11, 10, 18, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(
            punches,
            [_dayEmployee],
            [_standardDayShift],
            [],
            "BATCH-EARLY",
            "tester");

        daily.Should().HaveCount(1);
        var rec = daily[0];
        rec.Date.Should().Be(new DateOnly(2026, 11, 10));
        rec.FirstPunchIn.Should().Be(new TimeOnly(6, 30));
        rec.LastPunchOut.Should().Be(new TimeOnly(18, 0));
        rec.LateMinutes.Should().Be(0); // Arriving early must NEVER produce late minutes!
        rec.WorkedMinutes.Should().Be(690);
        rec.PayableMinutes.Should().Be(600); // Payable starts from 08:00 shift start
        rec.OvertimeMinutes.Should().Be(0);  // Pre-shift arrival before 08:00 does NOT count as overtime
    }

    [Fact]
    public void Scenario38_EarlyArrivalWithEarlyLeave_PayableStartsFromShiftStartWhileWorkedStaysPhysical()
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
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-OFF-005", FullName = "Yasir Khan", Status = "Active", ShiftDefinition = officeShift };

        // Punched in 37m early (08:22:58) and left early at 16:07:44 (112m before 18:00)
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 8, 12, 8, 22, 58) },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 8, 12, 16, 7, 44) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [emp], [officeShift], [], "B38", "tester");
        daily.Should().HaveCount(1);
        var rec = daily[0];
        rec.WorkedMinutes.Should().Be(464);     // Raw elapsed 08:22:58 -> 16:07:44 = 7h 44m
        rec.PayableMinutes.Should().Be(427);    // Scheduled 09:00:00 -> 16:07:44 = 7h 07m
        rec.EarlyLeaveMinutes.Should().Be(112); // 16:07:44 -> 18:00:00 = 112m
        rec.OvertimeMinutes.Should().Be(0);
    }

    [Fact]
    public void Scenario39_EarlyArrivalAndPostShiftStay_OnlyPostShiftCountsAsOvertime()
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
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-OFF-006", FullName = "Early Late Worker", Status = "Active", ShiftDefinition = officeShift };

        // Punched 38m early (08:22) and stayed 65m past shift end (19:05)
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 8, 12, 8, 22, 0) },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 8, 12, 19, 5, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [emp], [officeShift], [], "B39", "tester");
        daily.Should().HaveCount(1);
        var rec = daily[0];
        rec.WorkedMinutes.Should().Be(643);   // Raw elapsed 10h 43m
        rec.OvertimeMinutes.Should().Be(65);  // Only 18:00 -> 19:05 qualifies; 08:22 -> 09:00 ignored
        rec.PayableMinutes.Should().Be(605);  // 540m shift + 65m post-shift OT
    }

    // =========================================================================
    // PAYABLE-TIME, FIXED SCHEDULED BREAK & ANOMALY EDGE CASES
    // =========================================================================

    [Fact]
    public void Scenario26_ExitInsideFixedPaidBreak_RestoresPayableMinutes_ZeroUnpaid_NoFalseNightShift()
    {
        var dayShift9h = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Day 9h",
            ShiftStart = new TimeOnly(8, 0),
            ShiftEnd = new TimeOnly(17, 0),
            ShiftDurationMinutes = 540,
            IsActive = true
        };
        var rules = new AttendanceRulesDto
        {
            DefaultBreakStart = new TimeOnly(13, 0),
            DefaultBreakEnd = new TimeOnly(13, 30),
            DefaultIsBreakPaid = true,
            EveningCutoffTime = new TimeOnly(16, 0)
        };

        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 13, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 13, 30, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 17, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [_dayEmployee], [dayShift9h], [], "B26", "tester", rules: rules);

        daily.Should().HaveCount(1);
        var rec = daily[0];
        rec.IsNightShift.Should().BeFalse();
        rec.HasException.Should().BeFalse();
        rec.WorkedMinutes.Should().Be(510);
        rec.PaidBreakMinutes.Should().Be(30);
        rec.PayableMinutes.Should().Be(540);
        rec.UnauthorizedAbsenceMinutes.Should().Be(0);
        rec.OvertimeMinutes.Should().Be(0);
    }

    [Fact]
    public void Scenario27_EarlyShiftedBreakNotAllowed_FixedWindowFlagsOrAutoDeductsFull30m()
    {
        var dayShift9h = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Day 9h",
            ShiftStart = new TimeOnly(8, 0),
            ShiftEnd = new TimeOnly(17, 0),
            ShiftDurationMinutes = 540,
            IsActive = true
        };
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 12, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 12, 30, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 17, 0, 0) }
        };

        var hrReviewRules = new AttendanceRulesDto
        {
            DefaultBreakStart = new TimeOnly(13, 0),
            DefaultBreakEnd = new TimeOnly(13, 30),
            DefaultIsBreakPaid = true,
            MidShiftAbsencePolicy = AbsenceHandlingMode.RequireHrReview
        };

        var reviewRes = _sut.PairAndComputeDailyAttendance(punches, [_dayEmployee], [dayShift9h], [], "B27A", "tester", rules: hrReviewRules);
        reviewRes[0].HasException.Should().BeTrue();
        reviewRes[0].ExceptionType.Should().Be("MID_SHIFT_EXIT_REVIEW");
        reviewRes[0].PaidBreakMinutes.Should().Be(0);
        reviewRes[0].UnauthorizedAbsenceMinutes.Should().Be(0);

        var autoRules = new AttendanceRulesDto
        {
            DefaultBreakStart = new TimeOnly(13, 0),
            DefaultBreakEnd = new TimeOnly(13, 30),
            DefaultIsBreakPaid = true,
            MidShiftAbsencePolicy = AbsenceHandlingMode.AutoDeduct
        };
        var autoRes = _sut.PairAndComputeDailyAttendance(punches, [_dayEmployee], [dayShift9h], [], "B27B", "tester", rules: autoRules);
        autoRes[0].HasException.Should().BeFalse();
        autoRes[0].PaidBreakMinutes.Should().Be(0);
        autoRes[0].UnauthorizedAbsenceMinutes.Should().Be(30);
    }

    [Fact]
    public void Scenario28_BreakOverrun_OnlyExcessMinutesFlaggedOrAutoDeducted()
    {
        var dayShift9h = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Day 9h",
            ShiftStart = new TimeOnly(8, 0),
            ShiftEnd = new TimeOnly(17, 0),
            ShiftDurationMinutes = 540,
            IsActive = true
        };
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 13, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 13, 45, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 17, 0, 0) }
        };
        var autoRules = new AttendanceRulesDto
        {
            DefaultBreakStart = new TimeOnly(13, 0),
            DefaultBreakEnd = new TimeOnly(13, 30),
            DefaultIsBreakPaid = true,
            MidShiftAbsencePolicy = AbsenceHandlingMode.AutoDeduct
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [_dayEmployee], [dayShift9h], [], "B28", "tester", rules: autoRules);
        daily[0].WorkedMinutes.Should().Be(495);
        daily[0].PaidBreakMinutes.Should().Be(30);
        daily[0].UnauthorizedAbsenceMinutes.Should().Be(15);
        daily[0].PayableMinutes.Should().Be(525);
        daily[0].HasException.Should().BeFalse();
    }

    [Fact]
    public void Scenario29_BreakPunchWithEveningOvertime_CreditsPaidBreakAndFull60mOvertime()
    {
        var dayShift9h = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Day 9h",
            ShiftStart = new TimeOnly(8, 0),
            ShiftEnd = new TimeOnly(17, 0),
            ShiftDurationMinutes = 540,
            IsActive = true
        };
        var rules = new AttendanceRulesDto
        {
            DefaultBreakStart = new TimeOnly(13, 0),
            DefaultBreakEnd = new TimeOnly(13, 30),
            DefaultIsBreakPaid = true
        };
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 13, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 13, 30, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 18, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [_dayEmployee], [dayShift9h], [], "B29", "tester", rules: rules);
        daily[0].WorkedMinutes.Should().Be(570);
        daily[0].PaidBreakMinutes.Should().Be(30);
        daily[0].PayableMinutes.Should().Be(600);
        daily[0].OvertimeMinutes.Should().Be(60);
    }

    [Fact]
    public void Scenario30_MultipleMidShiftGaps_SeparatesBreakCreditAndUnauthorizedAbsence()
    {
        var dayShift9h = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Day 9h",
            ShiftStart = new TimeOnly(8, 0),
            ShiftEnd = new TimeOnly(17, 0),
            ShiftDurationMinutes = 540,
            IsActive = true
        };
        var autoRules = new AttendanceRulesDto
        {
            DefaultBreakStart = new TimeOnly(13, 0),
            DefaultBreakEnd = new TimeOnly(13, 30),
            DefaultIsBreakPaid = true,
            MidShiftAbsencePolicy = AbsenceHandlingMode.AutoDeduct
        };
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 13, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 13, 30, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 15, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 15, 25, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 17, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [_dayEmployee], [dayShift9h], [], "B30", "tester", rules: autoRules);
        daily[0].PaidBreakMinutes.Should().Be(30);
        daily[0].UnauthorizedAbsenceMinutes.Should().Be(25);
        daily[0].WorkedMinutes.Should().Be(485);
        daily[0].PayableMinutes.Should().Be(515);
    }

    [Fact]
    public void Scenario31_SingleK40ParitySlip_MiniSessionUnderMinThreshold_FlagsAmbiguousSequence()
    {
        var dayShift9h = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Day 9h",
            ShiftStart = new TimeOnly(8, 0),
            ShiftEnd = new TimeOnly(17, 0),
            ShiftDurationMinutes = 540,
            IsActive = true
        };
        var rules = new AttendanceRulesDto
        {
            DuplicateScanWindowSeconds = 60,
            MinWorkSessionMinutes = 10,
            DefaultBreakStart = new TimeOnly(13, 0),
            DefaultBreakEnd = new TimeOnly(13, 30),
            DefaultIsBreakPaid = true
        };
        // Missed 14:00 OUT causes 16:00, 18:00, 18:02 to invert parity -> 18:00..18:02 is 2m!
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 13, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 13, 30, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 16, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 18, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 18, 2, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [_dayEmployee], [dayShift9h], [], "B31", "tester", rules: rules);
        daily[0].HasException.Should().BeTrue();
        daily[0].ExceptionType.Should().Be("AMBIGUOUS_PUNCH_SEQUENCE");
        daily[0].IsBaseWageApproved.Should().BeFalse();
        daily[0].UnauthorizedAbsenceMinutes.Should().Be(0);
    }

    [Fact]
    public void Scenario32_OddThreePunches_FlagsOddPunchSequenceAndHoldsBaseWage()
    {
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 13, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 13, 30, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [_dayEmployee], [_standardDayShift], [], "B32", "tester");
        daily[0].HasException.Should().BeTrue();
        daily[0].ExceptionType.Should().Be("ODD_PUNCH_SEQUENCE");
        daily[0].IsSinglePunchMissing.Should().BeTrue();
        daily[0].IsBaseWageApproved.Should().BeFalse();
        daily[0].UnauthorizedAbsenceMinutes.Should().Be(0);
    }

    [Fact]
    public void Scenario33_NightShiftIgnoresCompanyDayBreak_AndMidnightBreakBindsAcrossMidnight()
    {
        var nightEmp = new Employee { Id = Guid.NewGuid(), Code = "N-BRK", FullName = "Night Worker", Status = "Active" };
        var nightShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Night Shift 10h",
            ShiftStart = new TimeOnly(20, 0),
            ShiftEnd = new TimeOnly(6, 0),
            ShiftDurationMinutes = 600,
            IsOvernightShift = true,
            IsActive = true
        };
        nightEmp.ShiftDefinition = nightShift;
        var rules = new AttendanceRulesDto
        {
            DefaultBreakStart = new TimeOnly(13, 0),
            DefaultBreakEnd = new TimeOnly(13, 30),
            DefaultIsBreakPaid = true,
            MidShiftAbsencePolicy = AbsenceHandlingMode.AutoDeduct
        };
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = nightEmp.Id, PunchTimestamp = new DateTime(2026, 8, 10, 20, 0, 0) },
            new() { EmployeeId = nightEmp.Id, PunchTimestamp = new DateTime(2026, 8, 10, 23, 45, 0) },
            new() { EmployeeId = nightEmp.Id, PunchTimestamp = new DateTime(2026, 8, 11, 0, 15, 0) },
            new() { EmployeeId = nightEmp.Id, PunchTimestamp = new DateTime(2026, 8, 11, 6, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [nightEmp], [nightShift], [], "B33", "tester", rules: rules);
        daily.Should().HaveCount(1);
        daily[0].Date.Should().Be(new DateOnly(2026, 8, 10));
        daily[0].IsNightShift.Should().BeTrue();
        daily[0].PaidBreakMinutes.Should().Be(0); // Night shifts have NO break
        daily[0].UnauthorizedAbsenceMinutes.Should().Be(30); // 23:45..00:15 unexcused
        daily[0].WorkedMinutes.Should().Be(570);
    }

    [Fact]
    public void Scenario34_LeftAtScheduledBreakWithoutReturning_AlwaysFlagsEarlyLeaveReview()
    {
        var dayShift9h = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Day 9h",
            ShiftStart = new TimeOnly(8, 0),
            ShiftEnd = new TimeOnly(17, 0),
            ShiftDurationMinutes = 540,
            IsActive = true
        };
        var autoRules = new AttendanceRulesDto
        {
            DefaultBreakStart = new TimeOnly(13, 0),
            DefaultBreakEnd = new TimeOnly(13, 30),
            DefaultIsBreakPaid = true,
            EarlyLeavePolicy = AbsenceHandlingMode.AutoDeduct
        };
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 8, 0, 0) },
            new() { EmployeeId = _dayEmployee.Id, PunchTimestamp = new DateTime(2026, 8, 10, 13, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [_dayEmployee], [dayShift9h], [], "B34", "tester", rules: autoRules);
        daily[0].HasException.Should().BeTrue();
        daily[0].ExceptionType.Should().Be("EARLY_LEAVE_REVIEW");
        daily[0].UnauthorizedAbsenceMinutes.Should().Be(0);
    }

    [Fact]
    public void Scenario35_AfternoonShiftSinglePunch1405_ClassifiedAsMissingCheckoutUsingShiftWindow()
    {
        var afternoonEmp = new Employee { Id = Guid.NewGuid(), Code = "EMP-AFT", FullName = "Afternoon Worker", Status = "Active" };
        var afternoonShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Afternoon Shift",
            ShiftStart = new TimeOnly(14, 0),
            ShiftEnd = new TimeOnly(22, 0),
            ShiftDurationMinutes = 480,
            EarlyArrivalMarginMinutes = 120,
            LateArrivalMarginMinutes = 120,
            EarlyDepartureMarginMinutes = 120,
            MaxOvertimeMarginMinutes = 240,
            IsActive = true
        };
        afternoonEmp.ShiftDefinition = afternoonShift;

        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = afternoonEmp.Id, PunchTimestamp = new DateTime(2026, 8, 10, 14, 5, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [afternoonEmp], [afternoonShift], [], "B35", "tester");
        daily[0].ExceptionType.Should().Be("MISSING_CHECKOUT");
        daily[0].FirstPunchIn.Should().Be(new TimeOnly(14, 5));
        daily[0].LastPunchOut.Should().BeNull();
    }

    [Fact]
    public void Scenario36_EveningDoubleCheckOutOnPrevDay_DoesNotStealNextDayEarlyMorningCheckIn()
    {
        var officeShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Day Shift (9.0h - Office)",
            ShiftStart = new TimeOnly(9, 0),
            ShiftEnd = new TimeOnly(18, 0),
            ShiftDurationMinutes = 540,
            EarlyArrivalMarginMinutes = 120,
            LateArrivalMarginMinutes = 120,
            EarlyDepartureMarginMinutes = 120,
            MaxOvertimeMarginMinutes = 360,
            IsActive = true
        };
        var officeEmp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-OFF-005",
            FullName = "Yasir Khan",
            Status = "Active",
            ShiftDefinition = officeShift
        };

        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = officeEmp.Id, PunchTimestamp = new DateTime(2026, 8, 10, 9, 8, 55), PunchState = 0 },
            new() { EmployeeId = officeEmp.Id, PunchTimestamp = new DateTime(2026, 8, 10, 19, 18, 58), PunchState = 1 },
            new() { EmployeeId = officeEmp.Id, PunchTimestamp = new DateTime(2026, 8, 10, 19, 21, 25), PunchState = 1 },
            new() { EmployeeId = officeEmp.Id, PunchTimestamp = new DateTime(2026, 8, 11, 8, 30, 46), PunchState = 0, IsDuplicateFiltered = true },
            new() { EmployeeId = officeEmp.Id, PunchTimestamp = new DateTime(2026, 8, 11, 18, 48, 16), PunchState = 1 }
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [officeEmp], [officeShift], [], "B36", "tester");

        var aug10 = daily.Single(d => d.Date == new DateOnly(2026, 8, 10));
        var aug11 = daily.Single(d => d.Date == new DateOnly(2026, 8, 11));

        // Aug 10 keeps its 3 punches and flags ODD_PUNCH_SEQUENCE instead of stealing Aug 11 08:30
        aug10.HasException.Should().BeTrue();
        aug10.ExceptionType.Should().Be("ODD_PUNCH_SEQUENCE");
        aug10.TotalPunches.Should().Be(3);

        // Aug 11 pairs cleanly as an early check-in (08:30 -> 18:48), and stale IsDuplicateFiltered recovers
        punches[3].IsDuplicateFiltered.Should().BeFalse();
        aug11.HasException.Should().BeFalse();
        aug11.ExceptionType.Should().BeNull();
        aug11.IsBaseWageApproved.Should().BeTrue();
        aug11.FirstPunchIn.Should().Be(new TimeOnly(8, 30, 46));
        aug11.LastPunchOut.Should().Be(new TimeOnly(18, 48, 16));
        aug11.LateMinutes.Should().Be(0);
    }

    [Fact]
    public void Scenario37_DayOfWeekBreakSchedule_AppliesFridayAndNoBreakOverridesPerWeekday()
    {
        DayBreakScheduleHelper.ValidateAndSerialize(
            [
                new DayBreakScheduleItemDto { DayOfWeek = DayOfWeek.Friday, BreakStart = new TimeOnly(13, 0), BreakEnd = new TimeOnly(14, 30), IsBreakPaid = true },
                new DayBreakScheduleItemDto { DayOfWeek = DayOfWeek.Saturday, NoBreak = true }
            ],
            out var breakJson,
            out var error).Should().BeTrue(error);

        var officeShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Day Shift With Friday Break",
            ShiftStart = new TimeOnly(9, 0),
            ShiftEnd = new TimeOnly(18, 0),
            ShiftDurationMinutes = 540,
            BreakStart = new TimeOnly(13, 0),
            BreakEnd = new TimeOnly(13, 30),
            IsBreakPaid = true,
            BreakByDayJson = breakJson,
            IsActive = true
        };
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-FRI-01",
            FullName = "Weekday Break Worker",
            Status = "Active",
            ShiftDefinition = officeShift
        };

        var rules = new AttendanceRulesDto
        {
            MidShiftAbsencePolicy = AbsenceHandlingMode.RequireHrReview,
            DefaultBreakStart = new TimeOnly(13, 0),
            DefaultBreakEnd = new TimeOnly(13, 30),
            DefaultIsBreakPaid = true
        };

        // Thu 2026-08-13: uses default 13:00-13:30 (30m)
        // Fri 2026-08-14: uses Friday override 13:00-14:30 (90m paid)
        // Sat 2026-08-15: NoBreak override (13:00-13:30 counts as mid-shift absence!)
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 8, 13, 9, 0, 0) },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 8, 13, 13, 0, 0) },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 8, 13, 13, 30, 0) },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 8, 13, 18, 0, 0) },

            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 8, 14, 9, 0, 0) },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 8, 14, 13, 0, 0) },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 8, 14, 14, 30, 0) },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 8, 14, 18, 0, 0) },

            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 8, 15, 9, 0, 0) },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 8, 15, 13, 0, 0) },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 8, 15, 13, 30, 0) },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 8, 15, 18, 0, 0) }
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [emp], [officeShift], [], "B37", "tester", rules: rules);

        var thu = daily.Single(d => d.Date == new DateOnly(2026, 8, 13));
        var fri = daily.Single(d => d.Date == new DateOnly(2026, 8, 14));
        var sat = daily.Single(d => d.Date == new DateOnly(2026, 8, 15));

        thu.HasException.Should().BeFalse();
        thu.PaidBreakMinutes.Should().Be(30);
        thu.PayableMinutes.Should().Be(540);

        fri.HasException.Should().BeFalse();
        fri.PaidBreakMinutes.Should().Be(90);
        fri.PayableMinutes.Should().Be(540);

        sat.HasException.Should().BeTrue();
        sat.ExceptionType.Should().Be("MID_SHIFT_EXIT_REVIEW");
        sat.PaidBreakMinutes.Should().Be(0);
    }

    [Fact]
    public void Scenario40_LaborDoubleDuty_MessyK40PunchStates_Day8To6_Night6To8_Gate8To12_Plus6hOvertime()
    {
        var laborShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Factory Labor (10h)",
            ShiftStart = new TimeOnly(8, 0),
            ShiftEnd = new TimeOnly(18, 0),
            ShiftDurationMinutes = 600,
            EarlyArrivalMarginMinutes = 120,
            LateArrivalMarginMinutes = 120,
            EarlyDepartureMarginMinutes = 120,
            MaxOvertimeMarginMinutes = 360,
            IsActive = true
        };
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-LAB-40",
            FullName = "Factory Double Duty Worker",
            Status = "Active",
            ShiftDefinition = laborShift
        };

        // Day 1: 08:00-18:00 day + 18:05-08:00+1 (14h night) with noisy K40 PunchState = 1 on both handover punches
        // Day 2: 08:05-12:00 gate + 12:00-18:00 (6h OT)
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 11, 10, 8, 0, 0), PunchState = 1 },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 11, 10, 18, 0, 0), PunchState = 1 },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 11, 10, 18, 5, 0), PunchState = 1 },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 11, 11, 8, 0, 0), PunchState = 1 },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 11, 11, 8, 5, 0), PunchState = 0 },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 11, 11, 18, 0, 0), PunchState = 1 }
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [emp], [laborShift], [], "B40", "tester");
        daily.Should().HaveCount(2);

        var day1 = daily.Single(d => d.Date == new DateOnly(2026, 11, 10));
        day1.TotalPunches.Should().Be(4);
        day1.IsNightShift.Should().BeTrue();
        day1.WorkedMinutes.Should().Be(1435);
        day1.OvertimeMinutes.Should().Be(835);
        day1.EarlyLeaveMinutes.Should().Be(0);

        var day2 = daily.Single(d => d.Date == new DateOnly(2026, 11, 11));
        day2.TotalPunches.Should().Be(2);
        day2.WorkedMinutes.Should().Be(595);
        day2.OvertimeMinutes.Should().Be(355); // Excess over 240m (4h) attendance gate
        day2.PayableMinutes.Should().Be(955);  // 600m base + 355m OT
        day2.EarlyLeaveMinutes.Should().Be(0);
    }

    [Fact]
    public void Scenario41_AccidentalDoubleCheckOutThenSameEveningNightCheckIn_FlagsAmbiguousForHr()
    {
        var dayShift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Factory Day (10h)",
            ShiftStart = new TimeOnly(8, 0),
            ShiftEnd = new TimeOnly(18, 0),
            ShiftDurationMinutes = 600,
            IsActive = true
        };
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-LAB-41",
            FullName = "Double Tap Handover Worker",
            Status = "Active",
            ShiftDefinition = dayShift
        };
        var autoRules = new AttendanceRulesDto
        {
            MidShiftAbsencePolicy = AbsenceHandlingMode.AutoDeduct
        };

        // 08:00 IN -> 18:00 OUT -> 18:05 accidental second OUT -> 18:30 night IN -> next morning 08:00 OUT
        var punches = new List<RawPunchLog>
        {
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 11, 10, 8, 0, 0), PunchState = 0 },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 11, 10, 18, 0, 0), PunchState = 1 },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 11, 10, 18, 5, 0), PunchState = 1 },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 11, 10, 18, 30, 0), PunchState = 0 },
            new() { EmployeeId = emp.Id, PunchTimestamp = new DateTime(2026, 11, 11, 8, 0, 0), PunchState = 1 }
        };

        var daily = _sut.PairAndComputeDailyAttendance(punches, [emp], [dayShift], [], "B41", "tester", rules: autoRules);
        daily.Should().HaveCount(2);

        var day1 = daily.Single(d => d.Date == new DateOnly(2026, 11, 10));
        day1.HasException.Should().BeTrue();
        day1.ExceptionType.Should().Be("AMBIGUOUS_PUNCH_SEQUENCE");
        day1.PayableMinutes.Should().Be(0);
        day1.IsBaseWageApproved.Should().BeFalse();

        var day2 = daily.Single(d => d.Date == new DateOnly(2026, 11, 11));
        day2.HasException.Should().BeTrue();
        day2.ExceptionType.Should().Be("MISSING_CHECKOUT");
    }
}
