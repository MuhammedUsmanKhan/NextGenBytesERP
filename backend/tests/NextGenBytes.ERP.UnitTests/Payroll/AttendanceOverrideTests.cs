using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;
using NextGenBytes.ERP.Infrastructure.Payroll.Services;
using NextGenBytes.ERP.Infrastructure.Persistence;
using Xunit;

namespace NextGenBytes.ERP.UnitTests.Payroll;

public sealed class AttendanceOverrideTests
{
    private readonly AppDbContext _context;
    private readonly Mock<IBiometricAttendanceService> _biometricServiceMock;
    private readonly Mock<IDatFileParser> _datParserMock;
    private readonly Mock<IShiftPairingEngine> _pairingEngineMock;
    private readonly Mock<IAttendanceRulesProvider> _rulesProviderMock;
    private readonly AttendanceService _sut;

    public AttendanceOverrideTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new AppDbContext(options);
        _biometricServiceMock = new Mock<IBiometricAttendanceService>();
        _datParserMock = new Mock<IDatFileParser>();
        _pairingEngineMock = new Mock<IShiftPairingEngine>();
        _rulesProviderMock = new Mock<IAttendanceRulesProvider>();

        _sut = new AttendanceService(_context, _biometricServiceMock.Object);
    }

    [Fact]
    public void AttendanceSummary_SetAndGetOverriddenFields_HandlesJsonSerializationProperly()
    {
        var summary = new AttendanceSummary();
        summary.SetOverriddenFieldsSet(new HashSet<string> { "DaysPresent", "LateMinutes", "OvertimeHours" });

        var set = summary.GetOverriddenFieldsSet();
        set.Should().Contain("DaysPresent");
        set.Should().Contain("LateMinutes");
        set.Should().Contain("OvertimeHours");
        set.Should().NotContain("AbsentDays");
    }

    [Fact]
    public async Task BulkUpsertAsync_CreatesAuditRecords_ForEachOverriddenField()
    {
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active" };
        _context.Employees.Add(emp);

        var summary = new AttendanceSummary
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            MonthYear = "2026-08",
            DaysPresent = 20,
            AbsentDays = 5,
            LateMinutes = 30,
            OvertimeHours = 2m,
            OvertimeMinutes = 120
        };
        _context.AttendanceSummaries.Add(summary);
        await _context.SaveChangesAsync();

        var req = new BulkUpsertAttendanceRequest
        {
            MonthYear = "2026-08",
            OverrideReason = "Supervisor approved medical adjustment",
            Items =
            [
                new UpsertAttendanceItem
                {
                    EmployeeId = emp.Id,
                    DaysPresent = 22,
                    AbsentDays = 3,
                    LateMinutes = 0,
                    OvertimeHours = 2m,
                    OvertimeMinutes = 120
                }
            ]
        };

        var result = await _sut.BulkUpsertAsync(req, "hr_officer");

        result.Success.Should().BeTrue();

        var audits = await _context.AttendanceSummaryAudits.Where(a => a.SummaryId == summary.Id).ToListAsync();
        audits.Should().HaveCount(3); // DaysPresent, AbsentDays, LateMinutes
        audits.Should().Contain(a => a.Field == "DaysPresent" && a.OldValue == "20" && a.NewValue == "22");
        audits.Should().Contain(a => a.Field == "AbsentDays" && a.OldValue == "5" && a.NewValue == "3");
        audits.Should().Contain(a => a.Field == "LateMinutes" && a.OldValue == "30" && a.NewValue == "0");
        audits.All(a => a.Reason == "Supervisor approved medical adjustment").Should().BeTrue();

        var updatedSummary = await _context.AttendanceSummaries.FindAsync(summary.Id);
        updatedSummary!.IsManualOverride.Should().BeTrue();
        updatedSummary.OverrideReason.Should().Be("Supervisor approved medical adjustment");
        updatedSummary.OverriddenBy.Should().Be("hr_officer");
    }

    [Fact]
    public async Task BulkUpsertAsync_SnapshotsOriginalBiometricValues_OnFirstOverride()
    {
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active" };
        _context.Employees.Add(emp);

        var summary = new AttendanceSummary
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            MonthYear = "2026-08",
            DaysPresent = 18,
            AbsentDays = 7,
            LateMinutes = 40,
            OriginalBiometricValues = null
        };
        _context.AttendanceSummaries.Add(summary);
        await _context.SaveChangesAsync();

        var req = new BulkUpsertAttendanceRequest
        {
            MonthYear = "2026-08",
            OverrideReason = "First manual override",
            Items =
            [
                new UpsertAttendanceItem
                {
                    EmployeeId = emp.Id,
                    DaysPresent = 20,
                    AbsentDays = 5,
                    LateMinutes = 0
                }
            ]
        };

        await _sut.BulkUpsertAsync(req, "hr");

        var updated = await _context.AttendanceSummaries.FindAsync(summary.Id);
        updated!.OriginalBiometricValues.Should().NotBeNullOrEmpty();

        using var doc = JsonDocument.Parse(updated.OriginalBiometricValues!);
        doc.RootElement.GetProperty("DaysPresent").GetDecimal().Should().Be(18m);
        doc.RootElement.GetProperty("AbsentDays").GetDecimal().Should().Be(7m);
    }

    [Fact]
    public async Task BulkUpsertAsync_IsAtomic_RollsBackAllRowsIfOneRowFails()
    {
        var emp1 = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active" };
        var emp2 = new Employee { Id = Guid.NewGuid(), Code = "EMP-02", FullName = "Worker 2", Status = "Active" };
        _context.Employees.AddRange(emp1, emp2);

        var s1 = new AttendanceSummary { Id = Guid.NewGuid(), EmployeeId = emp1.Id, MonthYear = "2026-08", DaysPresent = 20, AbsentDays = 5 };
        var s2 = new AttendanceSummary { Id = Guid.NewGuid(), EmployeeId = emp2.Id, MonthYear = "2026-08", DaysPresent = 20, AbsentDays = 5 };
        _context.AttendanceSummaries.AddRange(s1, s2);
        await _context.SaveChangesAsync();

        var req = new BulkUpsertAttendanceRequest
        {
            MonthYear = "2026-08",
            OverrideReason = "Batch update",
            Items =
            [
                new UpsertAttendanceItem { EmployeeId = emp1.Id, DaysPresent = 22, AbsentDays = 3 },
                // emp2 has invalid attendance: DaysPresent 25 + AbsentDays 10 = 35 > 31 (days in August)
                new UpsertAttendanceItem { EmployeeId = emp2.Id, DaysPresent = 25, AbsentDays = 10 }
            ]
        };

        var result = await _sut.BulkUpsertAsync(req, "hr");

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Worker 2");
        result.Message.Should().Contain("exceeds total days in month");

        // Verify emp1 was NOT modified (atomic rollback)
        var freshS1 = await _context.AttendanceSummaries.FindAsync(s1.Id);
        freshS1!.DaysPresent.Should().Be(20);
    }

    [Fact]
    public async Task BulkUpsertAsync_RejectsNegativeValues()
    {
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active" };
        _context.Employees.Add(emp);
        await _context.SaveChangesAsync();

        var req = new BulkUpsertAttendanceRequest
        {
            MonthYear = "2026-08",
            Items = [new UpsertAttendanceItem { EmployeeId = emp.Id, DaysPresent = -5 }]
        };

        var result = await _sut.BulkUpsertAsync(req, "hr");
        result.Success.Should().BeFalse();
        result.Message.Should().Contain("cannot be negative");
    }

    [Fact]
    public async Task BulkUpsertAsync_ChecksRowVersion_RejectsWithConflictMessageIfChanged()
    {
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active" };
        _context.Employees.Add(emp);

        var summary = new AttendanceSummary
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            MonthYear = "2026-08",
            DaysPresent = 20,
            RowVersion = [1, 2, 3, 4]
        };
        _context.AttendanceSummaries.Add(summary);
        await _context.SaveChangesAsync();

        var req = new BulkUpsertAttendanceRequest
        {
            MonthYear = "2026-08",
            OverrideReason = "Test",
            Items =
            [
                new UpsertAttendanceItem
                {
                    EmployeeId = emp.Id,
                    DaysPresent = 22,
                    RowVersion = Convert.ToBase64String([9, 9, 9, 9]) // Stale rowversion
                }
            ]
        };

        var result = await _sut.BulkUpsertAsync(req, "hr");

        result.Success.Should().BeFalse();
        result.Message.Should().Be("This row was changed by someone else. Please refresh and try again.");
    }

    [Theory]
    [InlineData(PayrollRunStatus.Approved)]
    [InlineData(PayrollRunStatus.Paid)]
    public async Task BulkUpsertAsync_Fails_WhenPayrollIsLocked(PayrollRunStatus status)
    {
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active" };
        _context.Employees.Add(emp);

        _context.PayrollRuns.Add(new PayrollRun
        {
            Id = Guid.NewGuid(),
            MonthYear = "2026-08",
            Status = status,
            RunDate = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        var req = new BulkUpsertAttendanceRequest
        {
            MonthYear = "2026-08",
            Items = [new UpsertAttendanceItem { EmployeeId = emp.Id, DaysPresent = 20 }]
        };

        var result = await _sut.BulkUpsertAsync(req, "hr");

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("locked because payroll is approved or paid");
    }

    [Fact]
    public async Task SyncToMonthlySummary_ProtectsOverriddenFields_WhileUpdatingNonOverriddenFields()
    {
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active" };
        _context.Employees.Add(emp);

        var summary = new AttendanceSummary
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            MonthYear = "2026-08",
            DaysPresent = 25, // HR manually set to 25
            AbsentDays = 2,
            LateMinutes = 10,
            IsManualOverride = true,
            OverrideReason = "HR manual adjustment"
        };
        summary.SetOverriddenFieldsSet(new HashSet<string> { "DaysPresent" });
        _context.AttendanceSummaries.Add(summary);

        // Daily attendances for August: 20 present days, 50 late minutes
        for (int day = 1; day <= 20; day++)
        {
            _context.DailyAttendances.Add(new DailyAttendance
            {
                Id = Guid.NewGuid(),
                EmployeeId = emp.Id,
                Date = new DateOnly(2026, 8, day),
                WorkedMinutes = 540,
                LateMinutes = (day == 1) ? 50 : 0
            });
        }
        await _context.SaveChangesAsync();

        var biometricService = new BiometricAttendanceService(
            _context, _datParserMock.Object, _pairingEngineMock.Object, _rulesProviderMock.Object);

        var syncResult = await biometricService.SyncToMonthlySummaryAsync("2026-08", "system");

        syncResult.Success.Should().BeTrue();

        var fresh = await _context.AttendanceSummaries.FindAsync(summary.Id);
        fresh!.DaysPresent.Should().Be(25, "DaysPresent is overridden and must be protected from punch recalculation");
        fresh.LateMinutes.Should().Be(50, "LateMinutes is not overridden and must update to 50");
        fresh.LatestBiometricValues.Should().NotBeNullOrEmpty();

        using var doc = JsonDocument.Parse(fresh.LatestBiometricValues!);
        doc.RootElement.GetProperty("DaysPresent").GetDecimal().Should().Be(20m, "LatestBiometricValues tracks the biometric calculated value");
    }

    [Fact]
    public async Task SyncToMonthlySummary_OverridingOvertimeHours_AlsoProtectsOvertimeMinutes()
    {
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active" };
        _context.Employees.Add(emp);

        var summary = new AttendanceSummary
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            MonthYear = "2026-08",
            OvertimeHours = 5m,
            OvertimeMinutes = 300,
            IsManualOverride = true
        };
        summary.SetOverriddenFieldsSet(new HashSet<string> { "OvertimeHours" });
        _context.AttendanceSummaries.Add(summary);

        _context.DailyAttendances.Add(new DailyAttendance
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 8, 1),
            WorkedMinutes = 600,
            OvertimeMinutes = 120 // 2 hours
        });
        await _context.SaveChangesAsync();

        var biometricService = new BiometricAttendanceService(
            _context, _datParserMock.Object, _pairingEngineMock.Object, _rulesProviderMock.Object);

        await biometricService.SyncToMonthlySummaryAsync("2026-08", "system");

        var fresh = await _context.AttendanceSummaries.FindAsync(summary.Id);
        fresh!.OvertimeHours.Should().Be(5m);
        fresh.OvertimeMinutes.Should().Be(300, "OvertimeMinutes must be protected alongside OvertimeHours");
    }

    [Fact]
    public async Task SyncToMonthlySummary_SkipsExecution_WhenPayrollIsLocked()
    {
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active" };
        _context.Employees.Add(emp);

        _context.PayrollRuns.Add(new PayrollRun
        {
            Id = Guid.NewGuid(),
            MonthYear = "2026-08",
            Status = PayrollRunStatus.Approved,
            RunDate = DateTime.UtcNow
        });

        var summary = new AttendanceSummary
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            MonthYear = "2026-08",
            DaysPresent = 15
        };
        _context.AttendanceSummaries.Add(summary);
        await _context.SaveChangesAsync();

        var biometricService = new BiometricAttendanceService(
            _context, _datParserMock.Object, _pairingEngineMock.Object, _rulesProviderMock.Object);

        var result = await biometricService.SyncToMonthlySummaryAsync("2026-08", "system");

        result.Success.Should().BeTrue();
        result.Message.Should().Contain("skipped");

        var fresh = await _context.AttendanceSummaries.FindAsync(summary.Id);
        fresh!.DaysPresent.Should().Be(15);
    }

    [Fact]
    public async Task RevertBiometricAsync_RestoresSingleField_FromBiometricSnapshot()
    {
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active" };
        _context.Employees.Add(emp);

        var biometricJson = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["DaysPresent"] = 20m,
            ["AbsentDays"] = 5m,
            ["LateMinutes"] = 30
        });

        var summary = new AttendanceSummary
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            MonthYear = "2026-08",
            DaysPresent = 24, // overridden
            AbsentDays = 1,  // overridden
            LateMinutes = 30,
            LatestBiometricValues = biometricJson,
            IsManualOverride = true,
            OverrideReason = "Manual test"
        };
        summary.SetOverriddenFieldsSet(new HashSet<string> { "DaysPresent", "AbsentDays" });
        _context.AttendanceSummaries.Add(summary);
        await _context.SaveChangesAsync();

        // Revert only DaysPresent
        var req = new RevertBiometricRequest { Fields = ["DaysPresent"] };
        var result = await _sut.RevertBiometricAsync(summary.Id, req, "hr_manager");

        result.Success.Should().BeTrue();

        var fresh = await _context.AttendanceSummaries.FindAsync(summary.Id);
        fresh!.DaysPresent.Should().Be(20m, "DaysPresent should be reverted to biometric value");
        fresh.AbsentDays.Should().Be(1m, "AbsentDays was not in revert list and remains overridden");
        fresh.IsManualOverride.Should().BeTrue("AbsentDays is still overridden");
        fresh.GetOverriddenFieldsSet().Should().NotContain("DaysPresent");
        fresh.GetOverriddenFieldsSet().Should().Contain("AbsentDays");

        var audit = await _context.AttendanceSummaryAudits.FirstOrDefaultAsync(a => a.SummaryId == summary.Id && a.Action == "REVERT");
        audit.Should().NotBeNull();
        audit!.Field.Should().Be("DaysPresent");
        audit.OldValue.Should().Be("24");
        audit.NewValue.Should().Be("20");
    }

    [Fact]
    public async Task RevertBiometricAsync_ClearsOverrideMetadata_WhenAllFieldsReverted()
    {
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active" };
        _context.Employees.Add(emp);

        var biometricJson = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["DaysPresent"] = 20m,
            ["AbsentDays"] = 5m
        });

        var summary = new AttendanceSummary
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            MonthYear = "2026-08",
            DaysPresent = 24,
            AbsentDays = 1,
            LatestBiometricValues = biometricJson,
            IsManualOverride = true,
            OverrideReason = "Manual test",
            OverriddenBy = "hr",
            OverriddenAt = DateTime.UtcNow
        };
        summary.SetOverriddenFieldsSet(new HashSet<string> { "DaysPresent", "AbsentDays" });
        _context.AttendanceSummaries.Add(summary);
        await _context.SaveChangesAsync();

        // Revert all fields
        var req = new RevertBiometricRequest { Fields = [] }; // Empty = revert all
        var result = await _sut.RevertBiometricAsync(summary.Id, req, "hr_manager");

        result.Success.Should().BeTrue();

        var fresh = await _context.AttendanceSummaries.FindAsync(summary.Id);
        fresh!.DaysPresent.Should().Be(20m);
        fresh.AbsentDays.Should().Be(5m);
        fresh.IsManualOverride.Should().BeFalse();
        fresh.OverrideReason.Should().BeNull();
        fresh.OverriddenBy.Should().BeNull();
        fresh.OverriddenAt.Should().BeNull();
        fresh.GetOverriddenFieldsSet().Should().BeEmpty();
    }

    [Fact]
    public async Task ForceRecalculateAsync_Fails_IfConfirmationTextIsNotCONFIRM()
    {
        var req = new ForceRecalculateRequest
        {
            MonthYear = "2026-08",
            ConfirmationText = "YES",
            Reason = "Admin forced reset"
        };

        var result = await _sut.ForceRecalculateAsync(req, "admin");
        result.Success.Should().BeFalse();
        result.Message.Should().Contain("typing 'CONFIRM'");
    }

    [Fact]
    public async Task ForceRecalculateAsync_ResetsOverrides_WritesAudit_AndTriggersRecalculate()
    {
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active" };
        _context.Employees.Add(emp);

        var summary = new AttendanceSummary
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            MonthYear = "2026-08",
            DaysPresent = 25,
            IsManualOverride = true,
            OverrideReason = "Test override"
        };
        summary.SetOverriddenFieldsSet(new HashSet<string> { "DaysPresent" });
        _context.AttendanceSummaries.Add(summary);
        await _context.SaveChangesAsync();

        var req = new ForceRecalculateRequest
        {
            MonthYear = "2026-08",
            ConfirmationText = "CONFIRM",
            Reason = "Biometric device raw data re-imported"
        };

        var result = await _sut.ForceRecalculateAsync(req, "admin");

        result.Success.Should().BeTrue();

        var fresh = await _context.AttendanceSummaries.FindAsync(summary.Id);
        fresh!.IsManualOverride.Should().BeFalse();
        fresh.OverrideReason.Should().BeNull();
        fresh.GetOverriddenFieldsSet().Should().BeEmpty();

        var audit = await _context.AttendanceSummaryAudits.FirstOrDefaultAsync(a => a.SummaryId == summary.Id && a.Action == "FORCE_RECALCULATE");
        audit.Should().NotBeNull();
        audit!.Reason.Should().Be("Biometric device raw data re-imported");

        _biometricServiceMock.Verify(b => b.RecalculateAttendanceAsync("2026-08", null, "admin", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ManualDailyAttendance_CreatesRecord_WithSourceMANUAL_AndTriggersSync()
    {
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active" };
        _context.Employees.Add(emp);
        await _context.SaveChangesAsync();

        var req = new ManualDailyAttendanceRequest
        {
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 8, 10),
            FirstPunchIn = new TimeOnly(8, 0),
            LastPunchOut = new TimeOnly(17, 0),
            ResolutionNotes = "Employee forgot biometric card"
        };

        var result = await _sut.CreateOrUpdateManualDailyAttendanceAsync(req, "hr_officer");

        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.Source.Should().Be("MANUAL");
        result.Data.IsResolved.Should().BeTrue();
        result.Data.IsBaseWageApproved.Should().BeTrue();
        result.Data.WorkedMinutes.Should().Be(540); // 9 hours = 540 mins

        var daily = await _context.DailyAttendances.FirstOrDefaultAsync(d => d.EmployeeId == emp.Id && d.Date == req.Date);
        daily.Should().NotBeNull();
        daily!.Source.Should().Be("MANUAL");
        daily.IsResolved.Should().BeTrue();

        _biometricServiceMock.Verify(b => b.SyncToMonthlySummaryAsync("2026-08", "hr_officer"), Times.Once);
    }

    [Fact]
    public async Task BiometricUpload_NeverOverwrites_ManualDailyRecords()
    {
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active", BiometricDeviceId = "101" };
        _context.Employees.Add(emp);

        // Pre-existing manual record
        var manualDaily = new DailyAttendance
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 8, 5),
            FirstPunchIn = new TimeOnly(8, 0),
            LastPunchOut = new TimeOnly(17, 0),
            WorkedMinutes = 540,
            Source = "MANUAL",
            IsResolved = true
        };
        _context.DailyAttendances.Add(manualDaily);
        await _context.SaveChangesAsync();

        _datParserMock.Setup(p => p.ParseDatFileAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ParsedPunchDto("101", new DateTime(2026, 8, 5, 9, 30, 0), 1, 0, 0)]);

        _pairingEngineMock.Setup(e => e.PairAndComputeDailyAttendance(
                It.IsAny<List<RawPunchLog>>(),
                It.IsAny<List<Employee>>(),
                It.IsAny<List<ShiftDefinition>>(),
                It.IsAny<List<CompanyCalendarHoliday>>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<List<ShiftRosterAssignment>?>(),
                It.IsAny<AttendanceRulesDto?>()))
            .Returns([
                new DailyAttendance
                {
                    EmployeeId = emp.Id,
                    Date = new DateOnly(2026, 8, 5),
                    FirstPunchIn = new TimeOnly(9, 30),
                    WorkedMinutes = 0,
                    IsSinglePunchMissing = true
                }
            ]);

        _rulesProviderMock.Setup(r => r.GetRulesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AttendanceRulesDto());

        var biometricService = new BiometricAttendanceService(
            _context, _datParserMock.Object, _pairingEngineMock.Object, _rulesProviderMock.Object);

        using var ms = new MemoryStream();
        await biometricService.UploadAndProcessDatAsync(ms, "test.dat", "system");

        var fresh = await _context.DailyAttendances.FindAsync(manualDaily.Id);
        fresh!.Source.Should().Be("MANUAL");
        fresh.FirstPunchIn.Should().Be(new TimeOnly(8, 0), "Manual punch-in must never be overwritten by biometric file upload");
        fresh.WorkedMinutes.Should().Be(540);
    }

    [Fact]
    public async Task Sync_ReloadsFreshOverrideFlags_ImmediatelyBeforeSave_PreventingStaleFlagOverwrite()
    {
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active" };
        _context.Employees.Add(emp);

        var summary = new AttendanceSummary
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            MonthYear = "2026-08",
            DaysPresent = 15,
            IsManualOverride = false
        };
        _context.AttendanceSummaries.Add(summary);

        for (int day = 1; day <= 20; day++)
        {
            _context.DailyAttendances.Add(new DailyAttendance
            {
                Id = Guid.NewGuid(),
                EmployeeId = emp.Id,
                Date = new DateOnly(2026, 8, day),
                WorkedMinutes = 540
            });
        }
        await _context.SaveChangesAsync();

        // Simulate an HR user saving an override in between
        summary.DaysPresent = 28;
        summary.IsManualOverride = true;
        summary.SetOverriddenFieldsSet(new HashSet<string> { "DaysPresent" });
        await _context.SaveChangesAsync();

        var biometricService = new BiometricAttendanceService(
            _context, _datParserMock.Object, _pairingEngineMock.Object, _rulesProviderMock.Object);

        await biometricService.SyncToMonthlySummaryAsync("2026-08", "system");

        var fresh = await _context.AttendanceSummaries.FindAsync(summary.Id);
        fresh!.DaysPresent.Should().Be(28, "Fresh override flags read immediately before save must prevent overwrite");
    }

    [Fact]
    public async Task ManualDailyCorrection_TriggersSync_AndKeepsOverridesIntact()
    {
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active" };
        _context.Employees.Add(emp);

        var summary = new AttendanceSummary
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            MonthYear = "2026-08",
            DaysPresent = 26,
            IsManualOverride = true,
            OverrideReason = "Prior override"
        };
        summary.SetOverriddenFieldsSet(new HashSet<string> { "DaysPresent" });
        _context.AttendanceSummaries.Add(summary);
        await _context.SaveChangesAsync();

        var req = new ManualDailyAttendanceRequest
        {
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 8, 12),
            FirstPunchIn = new TimeOnly(8, 0),
            LastPunchOut = new TimeOnly(17, 0),
            ResolutionNotes = "Correction for missing day"
        };

        var result = await _sut.CreateOrUpdateManualDailyAttendanceAsync(req, "hr_manager");

        result.Success.Should().BeTrue();

        var fresh = await _context.AttendanceSummaries.FindAsync(summary.Id);
        fresh!.DaysPresent.Should().Be(26, "Active monthly override must stay intact after manual daily correction");
        _biometricServiceMock.Verify(b => b.SyncToMonthlySummaryAsync("2026-08", "hr_manager"), Times.Once);
    }
}
