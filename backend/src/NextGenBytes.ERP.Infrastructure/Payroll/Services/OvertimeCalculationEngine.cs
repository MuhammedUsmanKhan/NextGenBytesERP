using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services;

public sealed class OvertimeCalculationEngine : IOvertimeCalculationEngine
{
    private readonly AppDbContext _context;
    private readonly IOvertimePolicyService _policyService;

    public OvertimeCalculationEngine(AppDbContext context, IOvertimePolicyService policyService)
    {
        _context = context;
        _policyService = policyService;
    }

    public async Task ProcessDailyAttendanceOvertimeAsync(
        DailyAttendance dailyAttendance,
        Employee employee,
        EmployeeContract contract,
        ShiftDefinition? shift,
        CancellationToken ct = default)
    {
        // 1. Resolve effective policy using precedence hierarchy
        var policyResult = await _policyService.ResolvePolicyAsync(employee.Id, dailyAttendance.Date, ct);
        dailyAttendance.AppliedOvertimePolicyId = policyResult.PolicyId;

        // 2. Base shift duration
        int shiftDurationMinutes = shift?.ShiftDurationMinutes ?? (int)((contract.DailyShiftHours > 0 ? contract.DailyShiftHours : 10m) * 60m);

        // 3. Determine raw overtime minutes (physical attendance + paid break credit)
        int rawOvertime = 0;
        int effectiveWorkedMinutes = dailyAttendance.WorkedMinutes + dailyAttendance.PaidBreakMinutes;
        if (dailyAttendance.IsHoliday || dailyAttendance.IsWeekend)
        {
            // Work on off-day is considered overtime
            rawOvertime = dailyAttendance.WorkedMinutes;
        }
        else if (effectiveWorkedMinutes > shiftDurationMinutes)
        {
            rawOvertime = effectiveWorkedMinutes - shiftDurationMinutes;
        }

        dailyAttendance.OvertimeWorkedMinutes = rawOvertime;

        // 4. Check eligibility & mode
        if (!policyResult.IsOvertimeEligible || policyResult.OvertimeMode == OvertimeMode.None || rawOvertime <= 0)
        {
            dailyAttendance.OvertimeExcludedMinutes = rawOvertime;
            dailyAttendance.OvertimeApprovedMinutes = 0;
            dailyAttendance.PendingOvertimeMinutes = 0;
            dailyAttendance.OvertimeMinutes = 0;
            dailyAttendance.IsOvertimeApproved = false;
            dailyAttendance.OvertimeCalculatedAmount = 0m;
            return;
        }

        // 5. Threshold & Minimum Check
        if (rawOvertime < policyResult.DailyOvertimeThresholdMinutes || rawOvertime < policyResult.MinimumOvertimeMinutes)
        {
            dailyAttendance.OvertimeExcludedMinutes = rawOvertime;
            dailyAttendance.OvertimeApprovedMinutes = 0;
            dailyAttendance.PendingOvertimeMinutes = 0;
            dailyAttendance.OvertimeMinutes = 0;
            dailyAttendance.IsOvertimeApproved = false;
            dailyAttendance.OvertimeCalculatedAmount = 0m;
            return;
        }

        // 6. Daily Cap Check
        int eligibleMinutes = rawOvertime;
        int excludedDueToCap = 0;
        if (policyResult.DailyOvertimeCapMinutes.HasValue && eligibleMinutes > policyResult.DailyOvertimeCapMinutes.Value)
        {
            excludedDueToCap = eligibleMinutes - policyResult.DailyOvertimeCapMinutes.Value;
            eligibleMinutes = policyResult.DailyOvertimeCapMinutes.Value;
        }

        // 7. Rounding
        int roundedMinutes = ApplyRounding(eligibleMinutes, policyResult.RoundingMethod, policyResult.RoundingIntervalMinutes);

        // 8. Determine Rate Type & Multiplier
        string rateType;
        decimal multiplier;
        if (dailyAttendance.IsHoliday)
        {
            rateType = "PublicHoliday";
            multiplier = policyResult.HolidayMultiplier > 0 ? policyResult.HolidayMultiplier : 2.0m;
        }
        else if (dailyAttendance.IsWeekend)
        {
            rateType = "WeeklyOff";
            multiplier = policyResult.WeekendMultiplier > 0 ? policyResult.WeekendMultiplier : 1.5m;
        }
        else
        {
            rateType = "Normal";
            multiplier = policyResult.NormalMultiplier > 0 ? policyResult.NormalMultiplier : 1.5m;
        }

        dailyAttendance.OvertimeRateType = rateType;
        dailyAttendance.OvertimeMultiplierSnapshot = multiplier;

        // 9. Hourly Rate Snapshot calculation
        decimal calculationBaseRate = policyResult.CalculationBase == OvertimeCalculationBase.GrossSalary
            ? (contract.BasicRate + contract.AttendanceAllowance + contract.OtherAllowances)
            : contract.BasicRate;

        decimal divisorDays = contract.MonthlyDivisorDays > 0 ? contract.MonthlyDivisorDays : 30m;
        decimal shiftHours = contract.DailyShiftHours > 0 ? contract.DailyShiftHours : 10m;
        decimal monthlyHours = contract.PayType == PayType.DailyWage ? shiftHours : divisorDays * shiftHours;
        decimal hourlyRate = monthlyHours > 0 ? calculationBaseRate / monthlyHours : 0m;
        decimal minuteRate = hourlyRate / 60m;

        dailyAttendance.OvertimeHourlyRateSnapshot = Math.Round(hourlyRate, 4);

        // 10. Process by OvertimeMode
        switch (policyResult.OvertimeMode)
        {
            case OvertimeMode.Auto:
                dailyAttendance.OvertimeApprovedMinutes = roundedMinutes;
                dailyAttendance.PendingOvertimeMinutes = 0;
                dailyAttendance.OvertimeExcludedMinutes = excludedDueToCap;
                dailyAttendance.OvertimeMinutes = roundedMinutes;
                dailyAttendance.IsOvertimeApproved = true;
                dailyAttendance.OvertimeCalculatedAmount = Math.Round(roundedMinutes * minuteRate * multiplier, 2);
                break;

            case OvertimeMode.PostApproval:
                dailyAttendance.OvertimeApprovedMinutes = 0;
                dailyAttendance.PendingOvertimeMinutes = roundedMinutes;
                dailyAttendance.OvertimeExcludedMinutes = excludedDueToCap;
                dailyAttendance.OvertimeMinutes = 0;
                dailyAttendance.IsOvertimeApproved = false;
                dailyAttendance.OvertimeCalculatedAmount = Math.Round(roundedMinutes * minuteRate * multiplier, 2);

                // Create or sync pending OvertimeRequest
                await SyncPendingPostApprovalRequestAsync(dailyAttendance, employee, roundedMinutes, rateType, multiplier, ct);
                break;

            case OvertimeMode.PreApprovalOnly:
                // Look for an existing approved pre-approval request for this employee and date
                var preApproval = await _context.OvertimeRequests
                    .FirstOrDefaultAsync(r => r.EmployeeId == employee.Id &&
                                              r.WorkDate == dailyAttendance.Date &&
                                              r.Status == OvertimeRequestStatus.Approved, ct);

                if (preApproval != null && preApproval.AuthorizedMinutes > 0)
                {
                    int payableMinutes = Math.Min(roundedMinutes, preApproval.AuthorizedMinutes);
                    int unapprovedExcess = roundedMinutes - payableMinutes;

                    dailyAttendance.OvertimeApprovedMinutes = payableMinutes;
                    dailyAttendance.PendingOvertimeMinutes = 0;
                    dailyAttendance.OvertimeExcludedMinutes = excludedDueToCap + unapprovedExcess;
                    dailyAttendance.OvertimeMinutes = payableMinutes;
                    dailyAttendance.IsOvertimeApproved = true;
                    dailyAttendance.OvertimeCalculatedAmount = Math.Round(payableMinutes * minuteRate * multiplier, 2);

                    preApproval.ActualWorkedMinutes = rawOvertime;
                    preApproval.ApprovedMinutes = payableMinutes;
                    preApproval.DailyAttendanceId = dailyAttendance.Id;
                }
                else
                {
                    // No pre-approval: worked minutes are excluded from payment
                    dailyAttendance.OvertimeApprovedMinutes = 0;
                    dailyAttendance.PendingOvertimeMinutes = 0;
                    dailyAttendance.OvertimeExcludedMinutes = rawOvertime;
                    dailyAttendance.OvertimeMinutes = 0;
                    dailyAttendance.IsOvertimeApproved = false;
                    dailyAttendance.OvertimeCalculatedAmount = 0m;
                }
                break;

            default:
                dailyAttendance.OvertimeApprovedMinutes = 0;
                dailyAttendance.PendingOvertimeMinutes = 0;
                dailyAttendance.OvertimeExcludedMinutes = rawOvertime;
                dailyAttendance.OvertimeMinutes = 0;
                dailyAttendance.IsOvertimeApproved = false;
                dailyAttendance.OvertimeCalculatedAmount = 0m;
                break;
        }
    }

    private async Task SyncPendingPostApprovalRequestAsync(
        DailyAttendance daily,
        Employee employee,
        int requestedMinutes,
        string rateType,
        decimal multiplier,
        CancellationToken ct)
    {
        var existingRequest = await _context.OvertimeRequests
            .FirstOrDefaultAsync(r => r.EmployeeId == employee.Id && r.WorkDate == daily.Date, ct);

        if (existingRequest == null)
        {
            var request = new OvertimeRequest
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                DailyAttendanceId = daily.Id,
                WorkDate = daily.Date,
                AuthorizedMinutes = requestedMinutes,
                ActualWorkedMinutes = requestedMinutes,
                ApprovedMinutes = 0,
                OvertimeRateType = rateType,
                AppliedMultiplier = multiplier,
                RequestReason = $"Automatic post-approval queue for worked overtime ({daily.Date:yyyy-MM-dd}).",
                RequestedBy = "System",
                Status = OvertimeRequestStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };
            _context.OvertimeRequests.Add(request);
        }
        else if (existingRequest.Status == OvertimeRequestStatus.Pending)
        {
            existingRequest.AuthorizedMinutes = requestedMinutes;
            existingRequest.ActualWorkedMinutes = requestedMinutes;
            existingRequest.OvertimeRateType = rateType;
            existingRequest.AppliedMultiplier = multiplier;
            existingRequest.DailyAttendanceId = daily.Id;
            existingRequest.UpdatedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync(ct);
    }

    private static int ApplyRounding(int minutes, OvertimeRoundingMethod method, int interval)
    {
        if (minutes <= 0 || interval <= 0) return minutes;

        var step = interval > 0 ? (double)interval : 15.0;
        return method switch
        {
            OvertimeRoundingMethod.None => minutes,
            OvertimeRoundingMethod.Nearest => (int)Math.Round((double)minutes / step) * (int)step,
            OvertimeRoundingMethod.RoundUp => (int)Math.Ceiling((double)minutes / step) * (int)step,
            OvertimeRoundingMethod.RoundDown => (int)Math.Floor((double)minutes / step) * (int)step,
            _ => (int)Math.Round((double)minutes / step) * (int)step
        };
    }
}
