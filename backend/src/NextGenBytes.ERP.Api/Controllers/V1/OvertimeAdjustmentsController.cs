using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NextGenBytes.ERP.Api.Authorization;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;

namespace NextGenBytes.ERP.Api.Controllers.V1;

[ApiController]
[Route("api/v1/overtime-adjustments")]
[Authorize]
[ModuleGate("Payroll")]
public sealed class OvertimeAdjustmentsController : ControllerBase
{
    private readonly IMonthlyOvertimeAdjustmentService _adjustmentService;

    public OvertimeAdjustmentsController(IMonthlyOvertimeAdjustmentService adjustmentService)
    {
        _adjustmentService = adjustmentService;
    }

    private string CurrentUser => User.Identity?.Name ?? "system";

    [HttpGet]
    [RequirePermission("Payroll.View")]
    [EndpointSummary("Get monthly manual overtime adjustments")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAdjustments([FromQuery] string monthYear, [FromQuery] Guid? employeeId)
    {
        var result = await _adjustmentService.GetAdjustmentsAsync(monthYear, employeeId);
        return Ok(result);
    }

    [HttpPost]
    [RequirePermission("OvertimeAdjustment.Manage")]
    [EndpointSummary("Create monthly manual overtime adjustment")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateOvertimeAdjustmentRequest request)
    {
        var result = await _adjustmentService.CreateAdjustmentAsync(request, CurrentUser);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpPost("{id:guid}/approve")]
    [RequirePermission("OvertimeAdjustment.Manage")]
    [EndpointSummary("Approve monthly overtime adjustment")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Approve(Guid id)
    {
        var result = await _adjustmentService.ApproveAdjustmentAsync(id, CurrentUser);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpPost("{id:guid}/reject")]
    [RequirePermission("OvertimeAdjustment.Manage")]
    [EndpointSummary("Reject monthly overtime adjustment")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Reject(Guid id, [FromBody] string rejectionReason)
    {
        var result = await _adjustmentService.RejectAdjustmentAsync(id, rejectionReason, CurrentUser);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }
}
