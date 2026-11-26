using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NextGenBytes.ERP.Api.Authorization;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;

namespace NextGenBytes.ERP.Api.Controllers.V1;

[ApiController]
[Route("api/v1/attendance")]
[Authorize]
[ModuleGate("Payroll")]
public sealed class AttendanceController : ControllerBase
{
    private readonly IAttendanceService _attendanceService;
    private readonly IAttendanceRulesProvider _rulesProvider;

    public AttendanceController(
        IAttendanceService attendanceService,
        IAttendanceRulesProvider rulesProvider)
    {
        _attendanceService = attendanceService;
        _rulesProvider = rulesProvider;
    }

    private string CurrentUser => User.Identity?.Name ?? "system";

    [HttpGet]
    [RequirePermission("Payroll.View")]
    [EndpointSummary("Get attendance summary for a given month and category")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMonthAttendance(
        [FromQuery] string monthYear,
        [FromQuery] string? category = null,
        [FromQuery] Guid? departmentId = null,
        [FromQuery] string? search = null)
    {
        var result = await _attendanceService.GetMonthAttendanceAsync(monthYear, category, departmentId, search);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpPost("upsert")]
    [RequirePermission("Attendance.Override")]
    [EndpointSummary("Create or update a single employee's monthly attendance summary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpsertAttendance([FromBody] UpsertAttendanceRequest request)
    {
        var result = await _attendanceService.UpsertAsync(request, CurrentUser);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpPost("bulk-upsert")]
    [RequirePermission("Attendance.Override")]
    [EndpointSummary("Bulk update multiple employees' monthly attendance summaries")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> BulkUpsertAttendance([FromBody] BulkUpsertAttendanceRequest request)
    {
        var result = await _attendanceService.BulkUpsertAsync(request, CurrentUser);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpPost("{id:guid}/revert-biometric")]
    [RequirePermission("Attendance.Override")]
    [EndpointSummary("Revert an employee's monthly attendance fields to the latest biometric values")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RevertBiometric(
        Guid id,
        [FromBody] RevertBiometricRequest request,
        CancellationToken ct = default)
    {
        var result = await _attendanceService.RevertBiometricAsync(id, request, CurrentUser, ct);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpPost("force-recalculate")]
    [RequirePermission("Attendance.Override")]
    [EndpointSummary("Force recalculate attendance for a month, discarding all manual overrides")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ForceRecalculate(
        [FromBody] ForceRecalculateRequest request,
        CancellationToken ct = default)
    {
        var result = await _attendanceService.ForceRecalculateAsync(request, CurrentUser, ct);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpPost("daily/manual")]
    [RequirePermission("Attendance.Override")]
    [EndpointSummary("Mark or correct daily attendance manually from the calendar view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CreateOrUpdateManualDailyAttendance(
        [FromBody] ManualDailyAttendanceRequest request,
        CancellationToken ct = default)
    {
        var result = await _attendanceService.CreateOrUpdateManualDailyAttendanceAsync(request, CurrentUser, ct);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpPost("reconcile-calendar")]
    [RequirePermission("Attendance.Override")]
    [EndpointSummary("Reconcile calendar daily attendance to match overridden monthly summary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ReconcileCalendar(
        [FromBody] ReconcileCalendarRequest request,
        CancellationToken ct = default)
    {
        var result = await _attendanceService.ReconcileCalendarAsync(request, CurrentUser, ct);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpGet("{id:guid}/audit-history")]
    [RequirePermission("Payroll.View")]
    [EndpointSummary("Get the change audit history for a monthly attendance summary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetSummaryAuditHistory(
        Guid id,
        CancellationToken ct = default)
    {
        var result = await _attendanceService.GetSummaryAuditHistoryAsync(id, ct);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpGet("holidays")]
    [RequirePermission("Payroll.View")]
    [EndpointSummary("Get company calendar holidays optionally filtered by monthYear (YYYY-MM)")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetHolidays([FromQuery] string? monthYear = null, CancellationToken ct = default)
    {
        var result = await _attendanceService.GetHolidaysAsync(monthYear, ct);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpPost("holidays")]
    [RequirePermission("Biometric.Manage")]
    [EndpointSummary("Create a new company calendar holiday")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CreateHoliday([FromBody] CreateCompanyCalendarHolidayRequest request, CancellationToken ct = default)
    {
        var result = await _attendanceService.CreateHolidayAsync(request, CurrentUser, ct);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpDelete("holidays/{id:guid}")]
    [RequirePermission("Biometric.Manage")]
    [EndpointSummary("Delete a company calendar holiday")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> DeleteHoliday(Guid id, CancellationToken ct = default)
    {
        var result = await _attendanceService.DeleteHolidayAsync(id, CurrentUser, ct);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpGet("rules")]
    [RequirePermission("Payroll.View")]
    [EndpointSummary("Get active company-wide attendance and shift-pairing rules")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetRules(CancellationToken ct = default)
    {
        var rules = await _rulesProvider.GetRulesAsync(ct);
        return Ok(ApiResponse<AttendanceRulesDto>.Ok(rules));
    }

    [HttpPut("rules")]
    [RequirePermission("Biometric.Manage")]
    [EndpointSummary("Update company-wide attendance and shift-pairing rules")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateRules([FromBody] UpdateAttendanceRulesRequest request, CancellationToken ct = default)
    {
        var result = await _rulesProvider.UpdateRulesAsync(request, CurrentUser, ct);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }
}
