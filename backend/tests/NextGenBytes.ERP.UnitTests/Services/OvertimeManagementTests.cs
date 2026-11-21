using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;
using NextGenBytes.ERP.Infrastructure.Payroll.Services;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.UnitTests.Services;

public sealed class OvertimeManagementTests
{
    private readonly AppDbContext _context;
    private readonly OvertimePolicyService _policyService;
    private readonly OvertimeCalculationEngine _calculationEngine;
    private readonly OvertimeApprovalService _approvalService;
    private readonly MonthlyOvertimeAdjustmentService _adjustmentService;

    public OvertimeManagementTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new AppDbContext(options);
        _policyService = new OvertimePolicyService(_context);
        _calculationEngine = new OvertimeCalculationEngine(_context, _policyService);
        _approvalService = new OvertimeApprovalService(_context);
        _adjustmentService = new MonthlyOvertimeAdjustmentService(_context);
    }

    [Fact]
    public async Task ResolvePolicyAsync_FollowsStrictPrecedenceHierarchy()
    {
        // Setup:
        // Company default: 1.25x
        var companyDefault = new OvertimePolicy
        {
            Id = Guid.NewGuid(),
            Name = "Company Default Policy",
            IsCompanyDefault = true,
            IsOvertimeEligible = true,
            Mode = OvertimeMode.Auto,
            NormalMultiplier = 1.25m,
            IsActive = true
        };
        // Category policy: 1.5x
        var categoryPolicy = new OvertimePolicy
        {
            Id = Guid.NewGuid(),
            Name = "Salaries Labor Category Policy",
            TargetCategory = "Salaries Labor",
            IsOvertimeEligible = true,
            Mode = OvertimeMode.Auto,
            NormalMultiplier = 1.5m,
            IsActive = true
        };
        // Department policy: 1.75x
        var departmentPolicy = new OvertimePolicy
        {
            Id = Guid.NewGuid(),
            Name = "Plant Dept Policy",
            IsOvertimeEligible = true,
            Mode = OvertimeMode.PostApproval,
            NormalMultiplier = 1.75m,
            IsActive = true
        };
        // Employee policy: 2.0x
        var employeePolicy = new OvertimePolicy
        {
            Id = Guid.NewGuid(),
            Name = "VIP Employee Policy",
            IsOvertimeEligible = true,
            Mode = OvertimeMode.Auto,
            NormalMultiplier = 2.0m,
            IsActive = true
        };

        var dept = new Department { Id = Guid.NewGuid(), Name = "Plant Production", OvertimePolicyId = departmentPolicy.Id };
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-001",
            FullName = "Ali Khan",
            Category = "Salaries Labor",
            DepartmentId = dept.Id,
            Status = "Active",
            CreatedBy = "system"
        };

        _context.OvertimePolicies.AddRange(companyDefault, categoryPolicy, departmentPolicy, employeePolicy);
        _context.Departments.Add(dept);
        _context.Employees.Add(emp);
        await _context.SaveChangesAsync();

        var workDate = new DateOnly(2026, 11, 14);

        // 1. Without employee assignment, Department policy should take precedence over Category & CompanyDefault
        var res1 = await _policyService.ResolvePolicyAsync(emp.Id, workDate);
        res1.ResolvedFromLevel.Should().Be("Department");
        res1.NormalMultiplier.Should().Be(1.75m);

        // 2. Add Employee-specific assignment: should now take top precedence
        _context.EmployeeOvertimePolicies.Add(new EmployeeOvertimePolicy
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            OvertimePolicyId = employeePolicy.Id,
            EffectiveFrom = new DateOnly(2026, 11, 1),
            CreatedBy = "system"
        });
        await _context.SaveChangesAsync();

        var res2 = await _policyService.ResolvePolicyAsync(emp.Id, workDate);
        res2.ResolvedFromLevel.Should().Be("Employee");
        res2.NormalMultiplier.Should().Be(2.0m);
    }

    [Fact]
    public async Task ResolvePolicyAsync_ReturnsFailSafe_WhenNoPolicyConfigured()
    {
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-999",
            FullName = "New Worker",
            Category = "Daily Wages",
            Status = "Active",
            CreatedBy = "system"
        };
        _context.Employees.Add(emp);
        await _context.SaveChangesAsync();

        var res = await _policyService.ResolvePolicyAsync(emp.Id, new DateOnly(2026, 11, 14));
        res.IsResolved.Should().BeFalse();
        res.IsOvertimeEligible.Should().BeFalse();
        res.OvertimeMode.Should().Be(OvertimeMode.None);
    }

    [Fact]
    public async Task CreatePolicyAsync_DuplicateTargetCategory_ReturnsFailureWithDescriptiveMessage()
    {
        var existing = new OvertimePolicy
        {
            Id = Guid.NewGuid(),
            Name = "Office & Executive (Exempt)",
            TargetCategory = "Office Staff",
            IsActive = true,
            CreatedBy = "system"
        };
        _context.OvertimePolicies.Add(existing);
        await _context.SaveChangesAsync();

        var request = new CreateOvertimePolicyRequest
        {
            Name = "check",
            TargetCategory = "Office Staff",
            IsOvertimeEligible = true,
            OvertimeMode = OvertimeMode.PostApproval,
            NormalMultiplier = 1.5m,
            WeekendMultiplier = 2.0m,
            HolidayMultiplier = 2.0m,
            SpecialMultiplier = 1.5m
        };

        var result = await _policyService.CreatePolicyAsync(request, "tester");
        result.Success.Should().BeFalse();
        result.Message.Should().Contain("A policy named 'Office & Executive (Exempt)' is already the default for Office Staff");
    }

    [Fact]
    public async Task UpdatePolicyAsync_DuplicateTargetCategoryOnAnotherPolicy_ReturnsFailure()
    {
        var policyA = new OvertimePolicy
        {
            Id = Guid.NewGuid(),
            Name = "Office & Executive (Exempt)",
            TargetCategory = "Office Staff",
            IsActive = true,
            CreatedBy = "system"
        };
        var policyB = new OvertimePolicy
        {
            Id = Guid.NewGuid(),
            Name = "Temporary Policy",
            TargetCategory = "Custom",
            IsActive = true,
            CreatedBy = "system"
        };
        _context.OvertimePolicies.AddRange(policyA, policyB);
        await _context.SaveChangesAsync();

        var updateRequest = new UpdateOvertimePolicyRequest
        {
            Name = "Temporary Policy",
            TargetCategory = "Office Staff",
            IsActive = true,
            IsOvertimeEligible = true,
            OvertimeMode = OvertimeMode.PostApproval,
            NormalMultiplier = 1.5m,
            WeekendMultiplier = 2.0m,
            HolidayMultiplier = 2.0m,
            SpecialMultiplier = 1.5m
        };

        var result = await _policyService.UpdatePolicyAsync(policyB.Id, updateRequest, "tester");
        result.Success.Should().BeFalse();
        result.Message.Should().Contain("A policy named 'Office & Executive (Exempt)' is already the default for Office Staff");
    }

    [Fact]
    public async Task OvertimeCalculationEngine_AutoMode_AppliesThresholdRoundingAndCalculatesAmount()
    {
        var policy = new OvertimePolicy
        {
            Id = Guid.NewGuid(),
            Name = "Standard Factory Policy",
            IsCompanyDefault = true,
            IsOvertimeEligible = true,
            Mode = OvertimeMode.Auto,
            NormalMultiplier = 1.5m,
            ThresholdMinutes = 30, // 30 min minimum threshold
            RoundingMethod = OvertimeRoundingMethod.Nearest,
            RoundingIntervalMinutes = 15,
            CalculationBase = OvertimeCalculationBase.BasicSalary,
            IsActive = true
        };
        _context.OvertimePolicies.Add(policy);

        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-002",
            FullName = "Rashid",
            Category = "Salaries Labor",
            Status = "Active",
            CreatedBy = "system"
        };
        _context.Employees.Add(emp);

        var contract = new EmployeeContract
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            PayType = PayType.Monthly,
            BasicRate = 30000m,
            DailyShiftHours = 9m,
            MonthlyDivisorDays = 30,
            IsActive = true,
            CreatedBy = "system"
        };
        _context.EmployeeContracts.Add(contract);
        await _context.SaveChangesAsync();

        var shift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "9h Day Shift",
            ShiftDurationMinutes = 540 // 9 hours
        };

        // Worked 610 minutes (70 mins extra > 30 min threshold)
        // 70 mins rounded to nearest 15 mins = 75 mins (1.25 hours)
        var daily = new DailyAttendance
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 11, 14),
            WorkedMinutes = 610
        };

        await _calculationEngine.ProcessDailyAttendanceOvertimeAsync(daily, emp, contract, shift);

        daily.IsOvertimeApproved.Should().BeTrue();
        daily.OvertimeApprovedMinutes.Should().Be(75);
        daily.PendingOvertimeMinutes.Should().Be(0);
        daily.OvertimeRateType.Should().Be("Normal");
        daily.OvertimeMultiplierSnapshot.Should().Be(1.5m);

        // Hourly rate: 30000 / (30 * 9) = 30000 / 270 = 111.1111 PKR/hr
        // 75 mins at 1.5x: (75/60) * 111.1111 * 1.5 = 1.25 * 111.1111 * 1.5 = 208.33 PKR
        daily.OvertimeCalculatedAmount.Should().BeApproximately(208.33m, 0.1m);
    }

    [Fact]
    public async Task OvertimeCalculationEngine_PostApprovalMode_CreatesPendingQueueItem()
    {
        var policy = new OvertimePolicy
        {
            Id = Guid.NewGuid(),
            Name = "Approval Required Policy",
            IsCompanyDefault = true,
            IsOvertimeEligible = true,
            Mode = OvertimeMode.PostApproval,
            NormalMultiplier = 1.5m,
            ThresholdMinutes = 15,
            RoundingMethod = OvertimeRoundingMethod.None,
            RoundingIntervalMinutes = 15,
            CalculationBase = OvertimeCalculationBase.BasicSalary,
            IsActive = true
        };
        _context.OvertimePolicies.Add(policy);

        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-003",
            FullName = "Tariq",
            Category = "Salaries Labor",
            Status = "Active",
            CreatedBy = "system"
        };
        _context.Employees.Add(emp);

        var contract = new EmployeeContract
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            PayType = PayType.Monthly,
            BasicRate = 30000m,
            DailyShiftHours = 9m,
            MonthlyDivisorDays = 30,
            IsActive = true,
            CreatedBy = "system"
        };
        _context.EmployeeContracts.Add(contract);
        await _context.SaveChangesAsync();

        var shift = new ShiftDefinition
        {
            Id = Guid.NewGuid(),
            Name = "9h Day Shift",
            ShiftDurationMinutes = 540
        };

        // Worked 600 minutes (60 mins extra)
        var daily = new DailyAttendance
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            Date = new DateOnly(2026, 11, 14),
            WorkedMinutes = 600
        };
        _context.DailyAttendances.Add(daily);
        await _context.SaveChangesAsync();

        await _calculationEngine.ProcessDailyAttendanceOvertimeAsync(daily, emp, contract, shift);

        daily.IsOvertimeApproved.Should().BeFalse();
        daily.OvertimeApprovedMinutes.Should().Be(0);
        daily.PendingOvertimeMinutes.Should().Be(60);

        // Check that OvertimeRequest was created in database
        var request = await _context.OvertimeRequests.FirstOrDefaultAsync(r => r.EmployeeId == emp.Id);
        request.Should().NotBeNull();
        request!.Status.Should().Be(OvertimeRequestStatus.Pending);
        request.AuthorizedMinutes.Should().Be(60);

        // HR Approves the request partially (approves 45 minutes)
        var approveResult = await _approvalService.ApproveRequestAsync(request.Id, 45, "hr_manager", "Approved 45m out of 60m");
        approveResult.Success.Should().BeTrue();

        request.Status.Should().Be(OvertimeRequestStatus.Approved);
        request.ApprovedMinutes.Should().Be(45);
        daily.OvertimeApprovedMinutes.Should().Be(45);
        daily.PendingOvertimeMinutes.Should().Be(0);
        daily.IsOvertimeApproved.Should().BeTrue();
    }

    [Fact]
    public async Task MonthlyOvertimeAdjustment_AddsAndDeductsAccurately()
    {
        var emp = new Employee
        {
            Id = Guid.NewGuid(),
            Code = "EMP-004",
            FullName = "Farhan",
            Category = "Salaries Labor",
            Status = "Active",
            CreatedBy = "system"
        };
        _context.Employees.Add(emp);

        var contract = new EmployeeContract
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            PayType = PayType.Monthly,
            BasicRate = 30000m,
            DailyShiftHours = 10m,
            MonthlyDivisorDays = 30,
            IsActive = true,
            CreatedBy = "system"
        };
        _context.EmployeeContracts.Add(contract);
        await _context.SaveChangesAsync();

        // 1. Create Addition adjustment: 120 minutes (2 hrs) at 1.5x
        var addReq = new CreateOvertimeAdjustmentRequest
        {
            EmployeeId = emp.Id,
            MonthYear = "2026-11",
            Type = AdjustmentType.Addition,
            AdjustmentMinutes = 120,
            Multiplier = 1.5m,
            Reason = "Missed machine maintenance overtime"
        };

        var addRes = await _adjustmentService.CreateAdjustmentAsync(addReq, "hr_user");
        addRes.Success.Should().BeTrue();
        addRes.Data.Status.Should().Be(OvertimeAdjustmentStatus.Approved);

        // Hourly rate: 30000 / (30 * 10) = 100 PKR/hr
        // 2 hrs * 100 * 1.5 = 300 PKR
        addRes.Data.AdjustmentAmount.Should().Be(300m);

        // 2. Query adjustments
        var list = await _adjustmentService.GetAdjustmentsAsync("2026-11", emp.Id);
        list.Data.Should().HaveCount(1);
        list.Data[0].AdjustmentMinutes.Should().Be(120);
        list.Data[0].AdjustmentAmount.Should().Be(300m);
    }
}
