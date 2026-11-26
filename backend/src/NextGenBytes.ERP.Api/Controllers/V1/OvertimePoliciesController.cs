using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NextGenBytes.ERP.Api.Authorization;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;

namespace NextGenBytes.ERP.Api.Controllers.V1;

[ApiController]
[Route("api/v1/overtime-policies")]
[Authorize]
[ModuleGate("Payroll")]
public sealed class OvertimePoliciesController : ControllerBase
{
    private readonly IOvertimePolicyService _policyService;

    public OvertimePoliciesController(IOvertimePolicyService policyService)
    {
        _policyService = policyService;
    }

    private string CurrentUser => User.Identity?.Name ?? "system";

    [HttpGet]
    [RequirePermission("OvertimePolicy.View")]
    [EndpointSummary("Get all overtime policies")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll()
    {
        var result = await _policyService.GetAllPoliciesAsync();
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [RequirePermission("OvertimePolicy.View")]
    [EndpointSummary("Get overtime policy by ID")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id)
    {
        var result = await _policyService.GetPolicyByIdAsync(id);
        if (!result.Success)
            return NotFound(result);

        return Ok(result);
    }

    [HttpPost]
    [RequirePermission("OvertimePolicy.Manage")]
    [EndpointSummary("Create new overtime policy")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateOvertimePolicyRequest request)
    {
        var result = await _policyService.CreatePolicyAsync(request, CurrentUser);
        if (!result.Success)
            return BadRequest(result);

        return CreatedAtAction(nameof(GetById), new { id = result.Data?.Id }, result);
    }

    [HttpPut("{id:guid}")]
    [RequirePermission("OvertimePolicy.Manage")]
    [EndpointSummary("Update overtime policy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateOvertimePolicyRequest request)
    {
        var result = await _policyService.UpdatePolicyAsync(id, request, CurrentUser);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    [RequirePermission("OvertimePolicy.Manage")]
    [EndpointSummary("Delete overtime policy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _policyService.DeletePolicyAsync(id, CurrentUser);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpGet("resolve")]
    [RequirePermission("OvertimePolicy.View")]
    [EndpointSummary("Resolve effective overtime policy for an employee on a given date")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Resolve([FromQuery] Guid employeeId, [FromQuery] DateOnly workDate)
    {
        var result = await _policyService.ResolvePolicyAsync(employeeId, workDate);
        return Ok(result);
    }

    [HttpPost("assign-employee")]
    [RequirePermission("OvertimePolicy.Manage")]
    [EndpointSummary("Assign effective-dated overtime policy to an employee")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AssignToEmployee([FromBody] AssignEmployeeOvertimePolicyRequest request)
    {
        var result = await _policyService.AssignPolicyToEmployeeAsync(request, CurrentUser);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpPost("assign-department/{departmentId:guid}")]
    [RequirePermission("OvertimePolicy.Manage")]
    [EndpointSummary("Assign default overtime policy to a department")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AssignToDepartment(Guid departmentId, [FromQuery] Guid? policyId)
    {
        var result = await _policyService.AssignPolicyToDepartmentAsync(departmentId, policyId, CurrentUser);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }
}
