using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.IntegrationTests.Controllers;

public sealed class AttendanceTimelineIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string TestJwtSecret = "THIS_IS_A_TEST_ONLY_SECRET_KEY_AT_LEAST_32_BYTES_0123456789";
    private readonly WebApplicationFactory<Program> _factory;

    public AttendanceTimelineIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("environment", "Testing");
            builder.UseSetting("UseInMemoryDatabase", "true");
            builder.UseSetting("Jwt:Secret", TestJwtSecret);
        });
    }

    [Fact]
    public async Task TimelineEndpoints_RequireAuthenticationAndPermission()
    {
        var unauthClient = _factory.CreateClient();
        var unauthGet = await unauthClient.GetAsync($"/api/v1/attendance/biometric/daily/{Guid.NewGuid()}/timeline");
        unauthGet.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var viewOnlyClient = _factory.CreateClient();
        viewOnlyClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken(["Payroll.View"]));

        var forbiddenPreview = await viewOnlyClient.PostAsJsonAsync(
            $"/api/v1/attendance/biometric/daily/{Guid.NewGuid()}/timeline/preview",
            new TimelinePreviewRequest());
        forbiddenPreview.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task TimelineWorkflow_GetPreviewAndResolve_UpdatesAttendanceAndPreservesRawLogs()
    {
        Guid dailyId;
        Guid empId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var shift = new ShiftDefinition
            {
                Id = Guid.NewGuid(),
                Name = "Factory Day",
                ShiftStart = new TimeOnly(8, 0),
                ShiftEnd = new TimeOnly(17, 0),
                ShiftDurationMinutes = 540,
                IsActive = true
            };
            var emp = new Employee
            {
                Id = Guid.NewGuid(),
                Code = $"EMP-INT-{Guid.NewGuid().ToString("N")[..4]}",
                FullName = "Integration Test Worker",
                Category = "Factory",
                Status = "Active",
                ShiftDefinitionId = shift.Id,
                BiometricDeviceId = "901"
            };
            empId = emp.Id;

            db.ShiftDefinitions.Add(shift);
            db.Employees.Add(emp);
            db.EmployeeContracts.Add(new EmployeeContract
            {
                Id = Guid.NewGuid(),
                EmployeeId = emp.Id,
                PayType = PayType.Monthly,
                BasicRate = 27900m,
                DailyShiftHours = 9m,
                EffectiveFrom = new DateTime(2026, 1, 1),
                IsActive = true
            });

            if (!await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AnyAsync(db.CompanyAttendanceRules))
            {
                db.CompanyAttendanceRules.Add(new CompanyAttendanceRule
                {
                    Id = Guid.NewGuid(),
                    DefaultBreakStart = new TimeOnly(13, 0),
                    DefaultBreakEnd = new TimeOnly(13, 30),
                    DefaultIsBreakPaid = true,
                    MidShiftAbsencePolicy = AbsenceHandlingMode.RequireHrReview
                });
            }

            var rawIn = new RawPunchLog
            {
                Id = Guid.NewGuid(),
                BiometricDeviceId = "901",
                EmployeeId = emp.Id,
                PunchTimestamp = new DateTime(2026, 8, 12, 8, 0, 0),
                ImportBatchId = "INT-BATCH",
                CreatedAt = DateTime.UtcNow
            };
            var rawBreakOut = new RawPunchLog
            {
                Id = Guid.NewGuid(),
                BiometricDeviceId = "901",
                EmployeeId = emp.Id,
                PunchTimestamp = new DateTime(2026, 8, 12, 13, 0, 0),
                ImportBatchId = "INT-BATCH",
                CreatedAt = DateTime.UtcNow
            };
            var rawBreakIn = new RawPunchLog
            {
                Id = Guid.NewGuid(),
                BiometricDeviceId = "901",
                EmployeeId = emp.Id,
                PunchTimestamp = new DateTime(2026, 8, 12, 13, 45, 0),
                ImportBatchId = "INT-BATCH",
                CreatedAt = DateTime.UtcNow
            };
            var rawOut = new RawPunchLog
            {
                Id = Guid.NewGuid(),
                BiometricDeviceId = "901",
                EmployeeId = emp.Id,
                PunchTimestamp = new DateTime(2026, 8, 12, 17, 0, 0),
                ImportBatchId = "INT-BATCH",
                CreatedAt = DateTime.UtcNow
            };
            db.RawPunchLogs.AddRange(rawIn, rawBreakOut, rawBreakIn, rawOut);

            var daily = new DailyAttendance
            {
                Id = Guid.NewGuid(),
                EmployeeId = emp.Id,
                Date = new DateOnly(2026, 8, 12),
                FirstPunchIn = new TimeOnly(8, 0),
                LastPunchOut = new TimeOnly(17, 0),
                TotalPunches = 4,
                WorkedMinutes = 495,
                PaidBreakMinutes = 30,
                PayableMinutes = 525,
                HasException = true,
                ExceptionType = "MID_SHIFT_EXIT_REVIEW",
                IsBaseWageApproved = true,
                PunchTimelineJson = "[{\"eventId\":\"raw-1\",\"rawPunchLogId\":\"" + rawIn.Id + "\",\"timestamp\":\"2026-08-12T08:00:00\",\"direction\":\"IN\",\"source\":\"Biometric\"}," +
                                    "{\"eventId\":\"raw-2\",\"rawPunchLogId\":\"" + rawBreakOut.Id + "\",\"timestamp\":\"2026-08-12T13:00:00\",\"direction\":\"OUT\",\"source\":\"Biometric\"}," +
                                    "{\"eventId\":\"raw-3\",\"rawPunchLogId\":\"" + rawBreakIn.Id + "\",\"timestamp\":\"2026-08-12T13:45:00\",\"direction\":\"IN\",\"source\":\"Biometric\"}," +
                                    "{\"eventId\":\"raw-4\",\"rawPunchLogId\":\"" + rawOut.Id + "\",\"timestamp\":\"2026-08-12T17:00:00\",\"direction\":\"OUT\",\"source\":\"Biometric\"}]",
                MidShiftIntervalsJson = "[{\"intervalId\":\"gap-0\",\"kind\":\"MidShiftExit\",\"exitTime\":\"2026-08-12T13:00:00\",\"returnTime\":\"2026-08-12T13:45:00\",\"totalMinutes\":45,\"scheduledBreakMinutes\":30,\"excessMinutes\":15,\"paidMinutes\":30,\"unpaidMinutes\":0,\"status\":\"PendingReview\"}]",
                CreatedBy = "test"
            };
            dailyId = daily.Id;
            db.DailyAttendances.Add(daily);
            await db.SaveChangesAsync();
        }

        var hrClient = _factory.CreateClient();
        hrClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken(["Payroll.View", "Attendance.Override"]));

        // 1. GET timeline detail
        var getResp = await hrClient.GetAsync($"/api/v1/attendance/biometric/daily/{dailyId}/timeline");
        getResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var detail = await getResp.Content.ReadFromJsonAsync<ApiResponse<DailyTimelineDetailDto>>();
        detail!.Success.Should().BeTrue();
        detail.Data!.RawPunches.Should().HaveCount(4);
        detail.Data.MidShiftIntervals.Should().ContainSingle(i => i.ExcessMinutes == 15);

        // 2. POST live preview marking 15m excess as UnauthorizedUnpaid
        var previewReq = new TimelinePreviewRequest
        {
            TimelinePunches = detail.Data.TimelinePunches,
            IntervalDecisions =
            [
                new IntervalDecisionInput
                {
                    IntervalId = detail.Data.MidShiftIntervals[0].IntervalId,
                    Decision = "UnauthorizedUnpaid",
                    HrNotes = "15m late return from lunch"
                }
            ]
        };
        var previewResp = await hrClient.PostAsJsonAsync($"/api/v1/attendance/biometric/daily/{dailyId}/timeline/preview", previewReq);
        previewResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var previewData = await previewResp.Content.ReadFromJsonAsync<ApiResponse<TimelinePreviewResponse>>();
        previewData!.Data!.UnauthorizedAbsenceMinutes.Should().Be(15);
        previewData.Data.PaidBreakMinutes.Should().Be(30);
        previewData.Data.PayableMinutes.Should().Be(525);
        previewData.Data.EstimatedUnauthorizedDeduction.Should().BeGreaterThan(0);

        // 3. POST resolve timeline
        var resolveReq = new ResolveAttendanceExceptionRequest
        {
            TimelinePunches = detail.Data.TimelinePunches,
            IntervalDecisions = previewReq.IntervalDecisions,
            ResolutionNotes = "Confirmed 15m break overrun as unpaid"
        };
        var resolveResp = await hrClient.PostAsJsonAsync($"/api/v1/attendance/biometric/exceptions/{dailyId}/resolve", resolveReq);
        resolveResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var resolved = await resolveResp.Content.ReadFromJsonAsync<ApiResponse<DailyAttendanceResponse>>();
        resolved!.Success.Should().BeTrue();
        resolved.Data!.HasException.Should().BeFalse();
        resolved.Data.IsResolved.Should().BeTrue();
        resolved.Data.UnauthorizedAbsenceMinutes.Should().Be(15);
        resolved.Data.HasManualTimelineOverride.Should().BeTrue();

        // Confirm raw logs untouched in DB
        using (var verifyScope = _factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var count = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(
                db.RawPunchLogs, r => r.EmployeeId == empId);
            count.Should().Be(4);
        }
    }

    private static string GenerateToken(string[] permissions)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtSecret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Email, "hr-timeline-test@example.com"),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        foreach (var perm in permissions)
            claims.Add(new Claim("permission", perm));

        var token = new JwtSecurityToken(
            issuer: "NextGenBytes.ERP",
            audience: "NextGenBytes.ERP",
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

