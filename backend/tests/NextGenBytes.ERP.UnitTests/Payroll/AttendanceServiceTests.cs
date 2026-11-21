using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;
using NextGenBytes.ERP.Infrastructure.Payroll.Services;
using NextGenBytes.ERP.Infrastructure.Persistence;
using Xunit;

namespace NextGenBytes.ERP.UnitTests.Payroll;

public sealed class AttendanceServiceTests
{
    private readonly AppDbContext _context;
    private readonly AttendanceService _sut;

    public AttendanceServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new AppDbContext(options);
        _sut = new AttendanceService(_context);
    }

    [Fact]
    public async Task GetMonthAttendanceAsync_ReturnsAllActiveEmployees_WithDefaultOrExistingSummaries()
    {
        var emp1 = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Emp 1", Category = "Salaries Labor", Status = "Active" };
        var emp2 = new Employee { Id = Guid.NewGuid(), Code = "EMP-02", FullName = "Emp 2", Category = "Salaries Labor", Status = "Active" };
        _context.Employees.AddRange(emp1, emp2);

        // emp1 has an existing attendance record for 2026-01
        _context.AttendanceSummaries.Add(new AttendanceSummary
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp1.Id,
            MonthYear = "2026-01",
            AbsentDays = 2,
            LateMinutes = 60,
            NightShiftsCount = 3,
            NightShiftMinutes = 2520,
            OvertimeMinutes = 180,
            OvertimeHours = 3m
        });
        await _context.SaveChangesAsync();

        var result = await _sut.GetMonthAttendanceAsync("2026-01");

        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(2);

        var item1 = result.Data!.First(x => x.EmployeeId == emp1.Id);
        item1.AbsentDays.Should().Be(2);
        item1.LateMinutes.Should().Be(60);
        item1.NightShiftsCount.Should().Be(3);

        var item2 = result.Data!.First(x => x.EmployeeId == emp2.Id);
        item2.AbsentDays.Should().Be(0);
        item2.LateMinutes.Should().Be(0);
    }

    [Fact]
    public async Task UpsertAsync_CreatesNewAttendanceSummary_WithCalculatedNightMinutes()
    {
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-LAB", FullName = "Abdul Rasheed", Category = "Salaries Labor", Status = "Active" };
        emp.Contracts.Add(new EmployeeContract
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            NightShiftMinutes = 840,
            IsActive = true
        });
        _context.Employees.Add(emp);
        await _context.SaveChangesAsync();

        var req = new UpsertAttendanceRequest
        {
            MonthYear = "2026-01",
            Item = new UpsertAttendanceItem
            {
                EmployeeId = emp.Id,
                AbsentDays = 2,
                LateMinutes = 0,
                NightShiftsCount = 7, // 7 nights * 840 = 5880 mins
                OvertimeHours = 24m   // 24 hours = 1440 mins
            }
        };

        var result = await _sut.UpsertAsync(req, "tester");

        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.NightShiftMinutes.Should().Be(5880);
        result.Data.OvertimeMinutes.Should().Be(1440);
        result.Data.AbsentDays.Should().Be(2);

        var inDb = await _context.AttendanceSummaries.FirstOrDefaultAsync(x => x.EmployeeId == emp.Id && x.MonthYear == "2026-01");
        inDb.Should().NotBeNull();
        inDb!.NightShiftMinutes.Should().Be(5880);
        inDb.OvertimeMinutes.Should().Be(1440);
    }

    [Fact]
    public async Task BulkUpsertAsync_SavesMultipleEmployeeRecords()
    {
        var emp1 = new Employee { Id = Guid.NewGuid(), Code = "EMP-01", FullName = "Worker 1", Status = "Active" };
        var emp2 = new Employee { Id = Guid.NewGuid(), Code = "EMP-02", FullName = "Worker 2", Status = "Active" };
        _context.Employees.AddRange(emp1, emp2);
        await _context.SaveChangesAsync();

        var req = new BulkUpsertAttendanceRequest
        {
            MonthYear = "2026-01",
            Items =
            [
                new UpsertAttendanceItem { EmployeeId = emp1.Id, DaysPresent = 25, LateMinutes = 45 },
                new UpsertAttendanceItem { EmployeeId = emp2.Id, DaysPresent = 27, LateMinutes = 0 }
            ]
        };

        var result = await _sut.BulkUpsertAsync(req, "admin");

        result.Success.Should().BeTrue();
        result.Data.Should().Be(2);

        var records = await _context.AttendanceSummaries.Where(x => x.MonthYear == "2026-01").ToListAsync();
        records.Should().HaveCount(2);
    }

    [Fact]
    public async Task CreateHolidayAsync_SavesHoliday_AndReturnsDto()
    {
        var req = new CreateCompanyCalendarHolidayRequest
        {
            Date = new DateOnly(2026, 8, 14),
            Title = "Independence Day",
            IsRecurringYearly = true
        };

        var result = await _sut.CreateHolidayAsync(req, "hr-admin");

        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.Title.Should().Be("Independence Day");
        result.Data.Date.Should().Be(new DateOnly(2026, 8, 14));
        result.Data.IsRecurringYearly.Should().BeTrue();

        var inDb = await _context.CompanyCalendarHolidays.FirstOrDefaultAsync(h => h.Title == "Independence Day");
        inDb.Should().NotBeNull();
        inDb!.Date.Should().Be(new DateOnly(2026, 8, 14));
        inDb.CreatedBy.Should().Be("hr-admin");
    }

    [Fact]
    public async Task GetHolidaysAsync_FiltersByMonthYear_AndMatchesRecurringYearly()
    {
        // 1. One-off holiday in Aug 2026
        _context.CompanyCalendarHolidays.Add(new CompanyCalendarHoliday
        {
            Id = Guid.NewGuid(),
            Title = "Special Day Aug 2026",
            Date = new DateOnly(2026, 8, 20),
            IsRecurringYearly = false
        });

        // 2. Yearly recurring holiday defined in 2024
        _context.CompanyCalendarHolidays.Add(new CompanyCalendarHoliday
        {
            Id = Guid.NewGuid(),
            Title = "Independence Day (Recurring)",
            Date = new DateOnly(2024, 8, 14),
            IsRecurringYearly = true
        });

        // 3. Holiday in September 2026 (should NOT match Aug 2026)
        _context.CompanyCalendarHolidays.Add(new CompanyCalendarHoliday
        {
            Id = Guid.NewGuid(),
            Title = "Defence Day",
            Date = new DateOnly(2026, 9, 6),
            IsRecurringYearly = false
        });

        await _context.SaveChangesAsync();

        var result = await _sut.GetHolidaysAsync("2026-08");

        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(2);
        result.Data!.Select(h => h.Title).Should().Contain("Special Day Aug 2026");
        result.Data!.Select(h => h.Title).Should().Contain("Independence Day (Recurring)");
        result.Data!.Select(h => h.Title).Should().NotContain("Defence Day");
    }

    [Fact]
    public async Task DeleteHolidayAsync_RemovesHoliday_WhenExists()
    {
        var holiday = new CompanyCalendarHoliday
        {
            Id = Guid.NewGuid(),
            Title = "To Be Deleted",
            Date = new DateOnly(2026, 5, 1)
        };
        _context.CompanyCalendarHolidays.Add(holiday);
        await _context.SaveChangesAsync();

        var result = await _sut.DeleteHolidayAsync(holiday.Id, "admin");

        result.Success.Should().BeTrue();
        result.Data.Should().BeTrue();

        var inDb = await _context.CompanyCalendarHolidays.FindAsync(holiday.Id);
        inDb.Should().BeNull();
    }

    [Fact]
    public async Task DeleteHolidayAsync_ReturnsFail_WhenNotFound()
    {
        var result = await _sut.DeleteHolidayAsync(Guid.NewGuid(), "admin");

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("not found");
    }

    [Fact]
    public async Task ReconcileCalendarAsync_PopulatesWorkingDays_SkippingSundaysAndHolidays()
    {
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-REC",
            FullName = "Reconcile Employee",
            Category = "Salaries Labor",
            Status = "Active"
        };
        _context.Employees.Add(emp);

        // Summary has 20 days present
        var summary = new AttendanceSummary
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            MonthYear = "2026-11",
            DaysPresent = 20,
            AbsentDays = 10,
            IsManualOverride = true
        };
        _context.AttendanceSummaries.Add(summary);

        // Add a gazetted holiday on Nov 9, 2026
        _context.CompanyCalendarHolidays.Add(new CompanyCalendarHoliday
        {
            Id = Guid.NewGuid(),
            Title = "Iqbal Day",
            Date = new DateOnly(2026, 11, 9)
        });

        await _context.SaveChangesAsync();

        var request = new ReconcileCalendarRequest
        {
            EmployeeId = emp.Id,
            MonthYear = "2026-11",
            Notes = "Test reconcile"
        };

        var result = await _sut.ReconcileCalendarAsync(request, "admin");

        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.PopulatedDaysCount.Should().Be(20);

        // Check that 20 daily records were created
        var dailies = await _context.DailyAttendances
            .Where(d => d.EmployeeId == emp.Id && d.Date >= new DateOnly(2026, 11, 1) && d.Date <= new DateOnly(2026, 11, 30))
            .ToListAsync();

        dailies.Should().HaveCount(20);
        dailies.All(d => !d.IsAbsent).Should().BeTrue();
        dailies.All(d => d.Source == "MANUAL").Should().BeTrue();

        // Ensure Sunday (Nov 1, 8, 15, 22, 29) was NOT populated
        dailies.Any(d => d.Date.DayOfWeek == DayOfWeek.Sunday).Should().BeFalse();

        // Ensure Nov 9 holiday was NOT populated
        dailies.Any(d => d.Date == new DateOnly(2026, 11, 9)).Should().BeFalse();

        // Audit log created
        var audit = await _context.AttendanceSummaryAudits
            .FirstOrDefaultAsync(a => a.SummaryId == summary.Id && a.Action == "CALENDAR_RECONCILED");
        audit.Should().NotBeNull();
        audit!.Reason.Should().Be("Test reconcile");
    }

    [Fact]
    public async Task ReconcileCalendarAsync_PreservesGenuineBiometricPunches()
    {
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-BIO",
            FullName = "Biometric Employee",
            Category = "Salaries Labor",
            Status = "Active"
        };
        _context.Employees.Add(emp);

        var summary = new AttendanceSummary
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            MonthYear = "2026-11",
            DaysPresent = 5,
            AbsentDays = 25,
            IsManualOverride = true
        };
        _context.AttendanceSummaries.Add(summary);

        // Add 2 genuine biometric punches (Nov 2, Nov 3)
        var bio1 = new DailyAttendance
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 11, 2),
            FirstPunchIn = new TimeOnly(8, 5),
            LastPunchOut = new TimeOnly(18, 12),
            TotalPunches = 2,
            WorkedMinutes = 607,
            IsAbsent = false,
            Source = "BIOMETRIC",
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "system"
        };
        var bio2 = new DailyAttendance
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 11, 3),
            FirstPunchIn = new TimeOnly(8, 2),
            LastPunchOut = new TimeOnly(18, 1),
            TotalPunches = 2,
            WorkedMinutes = 599,
            IsAbsent = false,
            Source = "BIOMETRIC",
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "system"
        };
        _context.DailyAttendances.AddRange(bio1, bio2);
        await _context.SaveChangesAsync();

        var request = new ReconcileCalendarRequest
        {
            EmployeeId = emp.Id,
            MonthYear = "2026-11"
        };

        var result = await _sut.ReconcileCalendarAsync(request, "admin");

        result.Success.Should().BeTrue();
        // Since 2 were already present, should populate only 3 more (total 5)
        result.Data!.PopulatedDaysCount.Should().Be(3);

        // Verify the 2 biometric punches remain intact
        var bio1After = await _context.DailyAttendances.FindAsync(bio1.Id);
        bio1After!.Source.Should().Be("BIOMETRIC");
        bio1After.FirstPunchIn.Should().Be(new TimeOnly(8, 5));
        bio1After.LastPunchOut.Should().Be(new TimeOnly(18, 12));
    }
}
