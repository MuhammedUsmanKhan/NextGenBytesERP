using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;
using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services;

public sealed class AttendanceRulesProvider : IAttendanceRulesProvider
{
    private readonly AppDbContext _context;

    public AttendanceRulesProvider(AppDbContext context)
    {
        _context = context;
    }

    public async Task<AttendanceRulesDto> GetRulesAsync(CancellationToken ct = default)
    {
        var entity = await _context.CompanyAttendanceRules
            .AsNoTracking()
            .FirstOrDefaultAsync(ct);

        if (entity == null)
        {
            return new AttendanceRulesDto();
        }

        return MapToDto(entity);
    }

    public async Task<ApiResponse<AttendanceRulesDto>> UpdateRulesAsync(
        UpdateAttendanceRulesRequest request,
        string userId,
        CancellationToken ct = default)
    {
        // Validation guards
        if (request.GraceLateMinutes < 0 || request.GraceLateMinutes > 120)
        {
            return ApiResponse<AttendanceRulesDto>.Fail("Grace late minutes must be between 0 and 120.");
        }
        if (request.DuplicateScanWindowSeconds < 5 || request.DuplicateScanWindowSeconds > 300)
        {
            return ApiResponse<AttendanceRulesDto>.Fail("Duplicate scan window must be between 5 and 300 seconds.");
        }
        if (request.MaxShiftHours < 6 || request.MaxShiftHours > 24)
        {
            return ApiResponse<AttendanceRulesDto>.Fail("Max shift hours must be between 6 and 24 hours.");
        }
        if (request.OvertimeThresholdMinutes < 0 || request.OvertimeThresholdMinutes > 120)
        {
            return ApiResponse<AttendanceRulesDto>.Fail("Overtime threshold must be between 0 and 120 minutes.");
        }
        if (request.DeviceGapThresholdPercentage < 10m || request.DeviceGapThresholdPercentage > 100m)
        {
            return ApiResponse<AttendanceRulesDto>.Fail("Device gap threshold must be between 10% and 100%.");
        }
        if (request.DefaultBreakStart.HasValue != request.DefaultBreakEnd.HasValue)
        {
            return ApiResponse<AttendanceRulesDto>.Fail("Both default break start and break end times must be provided, or both left empty.");
        }
        if (request.DefaultBreakStart.HasValue && request.DefaultBreakStart == request.DefaultBreakEnd)
        {
            return ApiResponse<AttendanceRulesDto>.Fail("Default break start and break end times cannot be identical.");
        }
        if (!DayBreakScheduleHelper.ValidateAndSerialize(request.DefaultBreakByDay, out var defaultBreakByDayJson, out var breakDayError))
        {
            return ApiResponse<AttendanceRulesDto>.Fail(breakDayError ?? "Invalid day-of-week break schedule.");
        }

        var entity = await _context.CompanyAttendanceRules.FirstOrDefaultAsync(ct);

        if (entity == null)
        {
            entity = new CompanyAttendanceRule
            {
                Id = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };
            _context.CompanyAttendanceRules.Add(entity);
        }

        entity.GraceLateMinutes = request.GraceLateMinutes;
        entity.GraceMode = request.GraceMode;
        entity.DuplicateScanWindowSeconds = request.DuplicateScanWindowSeconds;
        entity.MaxShiftHours = request.MaxShiftHours;
        entity.OvertimeThresholdMinutes = request.OvertimeThresholdMinutes;
        entity.MorningCutoffTime = request.MorningCutoffTime;
        entity.EveningCutoffTime = request.EveningCutoffTime;
        entity.DefaultEarlyArrivalMarginMinutes = request.DefaultEarlyArrivalMarginMinutes > 0 ? request.DefaultEarlyArrivalMarginMinutes : 120;
        entity.DefaultLateArrivalMarginMinutes = request.DefaultLateArrivalMarginMinutes > 0 ? request.DefaultLateArrivalMarginMinutes : 120;
        entity.DefaultEarlyDepartureMarginMinutes = request.DefaultEarlyDepartureMarginMinutes > 0 ? request.DefaultEarlyDepartureMarginMinutes : 120;
        entity.DefaultMaxOvertimeMarginMinutes = request.DefaultMaxOvertimeMarginMinutes > 0 ? request.DefaultMaxOvertimeMarginMinutes : 360;
        entity.DeviceGapThresholdPercentage = request.DeviceGapThresholdPercentage;
        entity.DefaultBreakStart = request.DefaultBreakStart;
        entity.DefaultBreakEnd = request.DefaultBreakEnd;
        entity.DefaultIsBreakPaid = request.DefaultIsBreakPaid;
        entity.DefaultBreakByDayJson = defaultBreakByDayJson;
        entity.MidShiftAbsencePolicy = request.MidShiftAbsencePolicy;
        entity.EarlyLeavePolicy = request.EarlyLeavePolicy;
        entity.MinWorkSessionMinutes = request.MinWorkSessionMinutes > 0 ? request.MinWorkSessionMinutes : 10;
        entity.LivePollCurrentMonthOnly = request.LivePollCurrentMonthOnly;
        entity.LivePollLookbackDays = Math.Clamp(request.LivePollLookbackDays, 0, 31);
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UpdatedBy = userId;

        await _context.SaveChangesAsync(ct);

        return ApiResponse<AttendanceRulesDto>.Ok(MapToDto(entity), "Attendance rules saved successfully.");
    }

    private static AttendanceRulesDto MapToDto(CompanyAttendanceRule entity) =>
        new()
        {
            Id = entity.Id,
            GraceLateMinutes = entity.GraceLateMinutes,
            GraceMode = entity.GraceMode,
            DuplicateScanWindowSeconds = entity.DuplicateScanWindowSeconds,
            MaxShiftHours = entity.MaxShiftHours,
            OvertimeThresholdMinutes = entity.OvertimeThresholdMinutes,
            MorningCutoffTime = entity.MorningCutoffTime,
            EveningCutoffTime = entity.EveningCutoffTime,
            DefaultEarlyArrivalMarginMinutes = entity.DefaultEarlyArrivalMarginMinutes,
            DefaultLateArrivalMarginMinutes = entity.DefaultLateArrivalMarginMinutes,
            DefaultEarlyDepartureMarginMinutes = entity.DefaultEarlyDepartureMarginMinutes,
            DefaultMaxOvertimeMarginMinutes = entity.DefaultMaxOvertimeMarginMinutes,
            DeviceGapThresholdPercentage = entity.DeviceGapThresholdPercentage,
            DefaultBreakStart = entity.DefaultBreakStart,
            DefaultBreakEnd = entity.DefaultBreakEnd,
            DefaultIsBreakPaid = entity.DefaultIsBreakPaid,
            DefaultBreakByDay = DayBreakScheduleHelper.Deserialize(entity.DefaultBreakByDayJson),
            MidShiftAbsencePolicy = entity.MidShiftAbsencePolicy,
            EarlyLeavePolicy = entity.EarlyLeavePolicy,
            MinWorkSessionMinutes = entity.MinWorkSessionMinutes,
            LivePollCurrentMonthOnly = entity.LivePollCurrentMonthOnly,
            LivePollLookbackDays = entity.LivePollLookbackDays,
            UpdatedAt = entity.UpdatedAt,
            UpdatedBy = entity.UpdatedBy
        };
}
