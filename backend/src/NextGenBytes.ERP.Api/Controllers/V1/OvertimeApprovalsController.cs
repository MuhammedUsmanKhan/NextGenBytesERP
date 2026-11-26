using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NextGenBytes.ERP.Api.Authorization;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;

namespace NextGenBytes.ERP.Api.Controllers.V1;

[ApiController]
[Route("api/v1/overtime-approvals")]
[Authorize]
[ModuleGate("Payroll")]
public sealed class OvertimeApprovalsController : ControllerBase
{
    private readonly IOvertimeApprovalService _approvalService;

    public OvertimeApprovalsController(IOvertimeApprovalService approvalService)
    {
        _approvalService = approvalService;
    }

    private string CurrentUser => User.Identity?.Name ?? "system";

    [HttpGet]
    [RequirePermission("OvertimeRequest.View")]
    [EndpointSummary("Get overtime requests with optional filters")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRequests([FromQuery] OvertimeRequestFilter filter)
    {
        var result = await _approvalService.GetRequestsAsync(filter);
        return Ok(result);
    }

    [HttpPost("pre-approval")]
    [RequirePermission("OvertimeRequest.Approve")]
    [EndpointSummary("Create pre-approved overtime request authorization")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreatePreApproval([FromBody] CreatePreApprovalRequest request)
    {
        var result = await _approvalService.CreatePreApprovalRequestAsync(request, CurrentUser);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpPost("{id:guid}/approve")]
    [RequirePermission("OvertimeRequest.Approve")]
    [EndpointSummary("Approve single overtime request")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Approve(Guid id, [FromBody] ApproveOvertimeRequest request)
    {
        var result = await _approvalService.ApproveRequestAsync(id, request.ApprovedMinutes, CurrentUser, request.Notes);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpPost("{id:guid}/reject")]
    [RequirePermission("OvertimeRequest.Approve")]
    [EndpointSummary("Reject single overtime request")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Reject(Guid id, [FromBody] RejectOvertimeRequest request)
    {
        var result = await _approvalService.RejectRequestAsync(id, request.RejectionReason, CurrentUser);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpPost("bulk-approve")]
    [RequirePermission("OvertimeRequest.Approve")]
    [EndpointSummary("Bulk approve overtime requests")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> BulkApprove([FromBody] BulkApproveOvertimeRequest request)
    {
        var result = await _approvalService.BulkApproveRequestsAsync(request, CurrentUser);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpPost("bulk-reject")]
    [RequirePermission("OvertimeRequest.Approve")]
    [EndpointSummary("Bulk reject overtime requests")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> BulkReject([FromBody] BulkRejectOvertimeRequest request)
    {
        var result = await _approvalService.BulkRejectRequestsAsync(request, CurrentUser);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }
}
