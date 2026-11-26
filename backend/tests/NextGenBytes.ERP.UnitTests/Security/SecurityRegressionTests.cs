using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Moq;
using NextGenBytes.ERP.Application.Common.Interfaces;
using NextGenBytes.ERP.Application.Inventory.DTOs;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Services;
using NextGenBytes.ERP.Application.Payroll.Strategies;
using NextGenBytes.ERP.Application.SalesOrders.DTOs;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;
using NextGenBytes.ERP.Infrastructure.Inventory.Services;
using NextGenBytes.ERP.Infrastructure.Payroll.Services;
using NextGenBytes.ERP.Infrastructure.Persistence;
using NextGenBytes.ERP.Infrastructure.SalesOrders.Services;
using System.Security.Claims;

namespace NextGenBytes.ERP.UnitTests.Security;

public sealed class SecurityRegressionTests
{
    private static AppDbContext CreateInMemoryContext(string? actorName = "hr-admin")
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        if (actorName == null)
        {
            return new AppDbContext(options);
        }

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Name, actorName),
                new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())
            ], "Test"))
        };
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.Setup(x => x.HttpContext).Returns(httpContext);
        return new AppDbContext(options, accessor.Object);
    }

    private static PayrollRunService CreatePayrollService(AppDbContext context)
    {
        var strategies = new IAbsenceDeductionStrategy[]
        {
            new FirstDayFreeDeductionStrategy(),
            new ThresholdGraceDeductionStrategy(),
            new StandardFullDeductionStrategy()
        };
        var engine = new PayrollCalculationEngine(new AbsenceStrategyFactory(strategies));
        return new PayrollRunService(context, engine);
    }

    [Fact]
    public async Task PayrollRun_PaidStatus_BlocksRecalculateApproveAndDelete()
    {
        await using var context = CreateInMemoryContext();
        var paidRun = new PayrollRun
        {
            Id = Guid.NewGuid(),
            MonthYear = "2026-04",
            Status = PayrollRunStatus.Paid,
            ApprovedBy = "finance-lead",
            ApprovedAt = DateTime.UtcNow,
            CreatedBy = "payroll-officer"
        };
        context.PayrollRuns.Add(paidRun);
        await context.SaveChangesAsync();

        var service = CreatePayrollService(context);

        var recalcRes = await service.CreateOrRecalculateRunAsync(
            new CreatePayrollRunRequest { MonthYear = "2026-04" }, "attacker");
        var approveRes = await service.ApproveRunAsync(paidRun.Id, "attacker", allowOverride: true);
        var deleteRes = await service.DeleteRunAsync(paidRun.Id, "attacker");

        recalcRes.Success.Should().BeFalse();
        approveRes.Success.Should().BeFalse();
        deleteRes.Success.Should().BeFalse();
        (await context.PayrollRuns.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task OvertimeApproval_BlocksSelfApproval_AndLockedPayrollMonth()
    {
        await using var context = CreateInMemoryContext();
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-SEC1", FullName = "Ali", Category = "Office Staff", Status = "Active" };
        context.Employees.Add(emp);

        var openReq = new OvertimeRequest
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            WorkDate = new DateOnly(2026, 5, 10),
            AuthorizedMinutes = 120,
            ActualWorkedMinutes = 120,
            Status = OvertimeRequestStatus.Pending,
            RequestedBy = "supervisor1"
        };
        var lockedReq = new OvertimeRequest
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            WorkDate = new DateOnly(2026, 4, 10),
            AuthorizedMinutes = 90,
            ActualWorkedMinutes = 90,
            Status = OvertimeRequestStatus.Pending,
            RequestedBy = "supervisor1"
        };
        var paidRun = new PayrollRun
        {
            Id = Guid.NewGuid(),
            MonthYear = "2026-04",
            Status = PayrollRunStatus.Paid,
            CreatedBy = "admin"
        };

        context.OvertimeRequests.AddRange(openReq, lockedReq);
        context.PayrollRuns.Add(paidRun);
        await context.SaveChangesAsync();

        var otService = new OvertimeApprovalService(context);

        var selfApprove = await otService.ApproveRequestAsync(openReq.Id, 120, "supervisor1", "self");
        var lockedMonthApprove = await otService.ApproveRequestAsync(lockedReq.Id, 90, "manager2", "late");

        selfApprove.Success.Should().BeFalse();
        lockedMonthApprove.Success.Should().BeFalse();
    }

    [Fact]
    public async Task OvertimeAdjustment_RejectsNegativeRates_SelfApproval_AndPaidMonth()
    {
        await using var context = CreateInMemoryContext();
        var emp = new Employee { Id = Guid.NewGuid(), Code = "EMP-SEC2", FullName = "Zain", Category = "Office Staff", Status = "Active" };
        context.Employees.Add(emp);
        context.EmployeeContracts.Add(new EmployeeContract
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            PayType = PayType.Monthly,
            BasicRate = 60000m,
            DailyShiftHours = 8m,
            MonthlyDivisorDays = 30,
            IsActive = true
        });
        context.PayrollRuns.Add(new PayrollRun
        {
            Id = Guid.NewGuid(),
            MonthYear = "2026-03",
            Status = PayrollRunStatus.Paid,
            CreatedBy = "admin"
        });
        await context.SaveChangesAsync();

        var adjService = new MonthlyOvertimeAdjustmentService(context);

        var negRate = await adjService.CreateAdjustmentAsync(new CreateOvertimeAdjustmentRequest
        {
            EmployeeId = emp.Id,
            MonthYear = "2026-05",
            AdjustmentMinutes = 60,
            CustomHourlyRate = -50m,
            Multiplier = 1.5m,
            Reason = "Negative rate exploit"
        }, "hr1");

        var excessiveMultiplier = await adjService.CreateAdjustmentAsync(new CreateOvertimeAdjustmentRequest
        {
            EmployeeId = emp.Id,
            MonthYear = "2026-05",
            AdjustmentMinutes = 60,
            Multiplier = 25m,
            Reason = "Extreme multiplier"
        }, "hr1");

        var lockedMonth = await adjService.CreateAdjustmentAsync(new CreateOvertimeAdjustmentRequest
        {
            EmployeeId = emp.Id,
            MonthYear = "2026-03",
            AdjustmentMinutes = 60,
            Multiplier = 1.5m,
            Reason = "Backdated to Paid payroll"
        }, "hr1");

        negRate.Success.Should().BeFalse();
        excessiveMultiplier.Success.Should().BeFalse();
        lockedMonth.Success.Should().BeFalse();
    }

    [Fact]
    public async Task InventoryAndSalesOrder_RejectNegativeFinancialInputs()
    {
        await using var context = CreateInMemoryContext();
        var invService = new InventoryService(context);
        var seqMock = new Mock<ISequenceService>();
        var soService = new SalesOrderService(context, seqMock.Object);

        var negStock = await invService.CreateOpeningStockAsync(
            new OpeningStockRequest(Guid.NewGuid(), Guid.NewGuid(), -5m, 100m, DateTime.UtcNow, null),
            "user");

        var negCost = await invService.CreateOpeningStockAsync(
            new OpeningStockRequest(Guid.NewGuid(), Guid.NewGuid(), 5m, -10m, DateTime.UtcNow, null),
            "user");

        var negDiscount = await soService.CreateAsync(new CreateSalesOrderRequest(
            DateTime.UtcNow,
            Guid.NewGuid(),
            null,
            null,
            null,
            null,
            null,
            null,
            DiscountAmount: -10m,
            TaxAmount: 0m,
            Items: [new CreateSalesOrderItemRequest(Guid.NewGuid(), null, 1m, 100m)]),
            "user");

        negStock.Success.Should().BeFalse();
        negCost.Success.Should().BeFalse();
        negDiscount.Success.Should().BeFalse();
    }

    [Fact]
    public async Task AuditLog_RedactsSensitiveProperties_OnCreateAndUpdate()
    {
        await using var context = CreateInMemoryContext("auditor1");
        var device = new BiometricDevice
        {
            Id = Guid.NewGuid(),
            Name = "Main Gate",
            IpAddress = "192.168.10.101",
            Port = 4370,
            CommKey = 987654,
            CreatedBy = "auditor1"
        };

        context.BiometricDevices.Add(device);
        await context.SaveChangesAsync();

        var logs = await context.AuditLogs.ToListAsync();
        logs.Should().ContainSingle();
        logs[0].NewValues.Should().NotContain("987654");
        logs[0].NewValues.Should().Contain("[REDACTED]");
    }

    [Theory]
    [InlineData("169.254.169.254", 4370, true, false)]
    [InlineData("::ffff:169.254.169.254", 4370, true, false)]
    [InlineData("224.0.0.1", 4370, true, false)]
    [InlineData("zkteco.local", 4370, true, false)]
    [InlineData("127.0.0.1", 4370, false, false)]
    [InlineData("127.0.0.1", 4370, true, true)]
    [InlineData("192.168.10.101", 1433, true, false)]
    [InlineData("192.168.10.101", 80, true, false)]
    [InlineData("192.168.10.101", 4370, false, true)]
    public void BiometricNetworkGuard_EnforcesSsrfAndPortRules(
        string ip,
        int port,
        bool allowLoopback,
        bool expectedAllowed)
    {
        var result = BiometricNetworkGuard.TryValidateEndpoint(ip, port, allowLoopback, out _, out _);
        result.Should().Be(expectedAllowed);
    }
}
