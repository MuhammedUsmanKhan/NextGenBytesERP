using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NextGenBytes.ERP.Api.Authorization;
using NextGenBytes.ERP.Application.Production.DTOs;
using NextGenBytes.ERP.Application.Production.Interfaces;

namespace NextGenBytes.ERP.Api.Controllers.V1;

[ApiController]
[Route("api/v1/production/material-requirements")]
[Authorize]
[ModuleGate("Production")]
public sealed class MaterialRequirementsController : ControllerBase
{
    private readonly IMaterialRequirementService _service;

    public MaterialRequirementsController(IMaterialRequirementService service)
    {
        _service = service;
    }

    private string CurrentUser => User.Identity?.Name ?? "system";

    [HttpGet]
    [RequirePermission("Production.View")]
    [EndpointSummary("List material requirements (paginated)")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? status = null)
    {
        var result = await _service.GetAllAsync(page, pageSize, search, status);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [RequirePermission("Production.View")]
    [EndpointSummary("Get material requirement by ID")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetById(Guid id)
    {
        var result = await _service.GetByIdAsync(id);
        if (!result.Success)
            return NotFound(result);
        return Ok(result);
    }

    [HttpGet("next-code")]
    [RequirePermission("Production.View")]
    [EndpointSummary("Preview the next auto-generated material requirement code")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetNextCode()
    {
        var result = await _service.GetNextCodeAsync();
        return Ok(result);
    }

    [HttpPost("calculate")]
    [RequirePermission("Production.View")]
    [EndpointSummary("Calculate BOM explosion, stock usage, and material shortages for a Sales Order")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Calculate([FromBody] CalculateMaterialRequirementRequest request)
    {
        var result = await _service.CalculateAsync(request);
        if (!result.Success)
            return BadRequest(result);
        return Ok(result);
    }

    [HttpPost]
    [RequirePermission("Production.Manage")]
    [EndpointSummary("Create a material requirement draft (reserves no stock)")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CreateDraft([FromBody] SaveMaterialRequirementRequest request)
    {
        var result = await _service.CreateDraftAsync(request, CurrentUser);
        if (!result.Success)
            return BadRequest(result);
        return Ok(result);
    }

    [HttpPut("{id:guid}")]
    [RequirePermission("Production.Manage")]
    [EndpointSummary("Update a draft material requirement")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateDraft(Guid id, [FromBody] SaveMaterialRequirementRequest request)
    {
        var result = await _service.UpdateDraftAsync(id, request, CurrentUser);
        if (!result.Success)
            return result.Message?.Contains("not found", StringComparison.OrdinalIgnoreCase) == true
                ? NotFound(result)
                : BadRequest(result);
        return Ok(result);
    }

    [HttpPost("{id:guid}/confirm")]
    [RequirePermission("Production.Manage")]
    [EndpointSummary("Confirm a draft material requirement and reserve stock")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Confirm(Guid id)
    {
        var result = await _service.ConfirmAsync(id, CurrentUser);
        if (!result.Success)
            return result.Message?.Contains("not found", StringComparison.OrdinalIgnoreCase) == true
                ? NotFound(result)
                : BadRequest(result);
        return Ok(result);
    }

    [HttpPost("{id:guid}/cancel")]
    [RequirePermission("Production.Manage")]
    [EndpointSummary("Cancel a confirmed material requirement and release stock reservations")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Cancel(Guid id)
    {
        var result = await _service.CancelAsync(id, CurrentUser);
        if (!result.Success)
            return result.Message?.Contains("not found", StringComparison.OrdinalIgnoreCase) == true
                ? NotFound(result)
                : BadRequest(result);
        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    [RequirePermission("Production.Manage")]
    [EndpointSummary("Soft delete a draft material requirement")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> DeleteDraft(Guid id)
    {
        var result = await _service.DeleteDraftAsync(id, CurrentUser);
        if (!result.Success)
            return result.Message?.Contains("not found", StringComparison.OrdinalIgnoreCase) == true
                ? NotFound(result)
                : BadRequest(result);
        return Ok(result);
    }
}
