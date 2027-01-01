using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NextGenBytes.ERP.Api.Authorization;
using NextGenBytes.ERP.Application.Purchases.DTOs;
using NextGenBytes.ERP.Application.Purchases.Interfaces;

namespace NextGenBytes.ERP.Api.Controllers.V1;

[ApiController]
[Route("api/v1/purchase-orders")]
[Authorize]
[ModuleGate("Purchases")]
public sealed class PurchaseOrdersController : ControllerBase
{
    private readonly IPurchaseOrderService _service;

    public PurchaseOrdersController(IPurchaseOrderService service)
    {
        _service = service;
    }

    private string CurrentUser => User.Identity?.Name ?? "system";

    [HttpGet]
    [RequirePermission("Purchases.View")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        [FromQuery] Guid? vendorId = null)
    {
        var result = await _service.GetAllAsync(page, pageSize, search, status, vendorId);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [RequirePermission("Purchases.View")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var result = await _service.GetByIdAsync(id);
        if (!result.Success)
            return NotFound(result);
        return Ok(result);
    }

    [HttpGet("next-code")]
    [RequirePermission("Purchases.View")]
    public async Task<IActionResult> GetNextOrderNumber()
    {
        var result = await _service.GetNextOrderNumberAsync();
        return Ok(result);
    }

    [HttpGet("bom-options")]
    [RequirePermission("Purchases.View")]
    public async Task<IActionResult> GetBomOptions([FromQuery] Guid? warehouseId = null)
    {
        var result = await _service.GetBomOptionsAsync(warehouseId);
        return Ok(result);
    }

    [HttpGet("bom-items/{materialRequirementId:guid}")]
    [RequirePermission("Purchases.View")]
    public async Task<IActionResult> GetBomItems(
        Guid materialRequirementId,
        [FromQuery] Guid? excludePurchaseOrderId = null)
    {
        var result = await _service.GetBomItemsAsync(materialRequirementId, excludePurchaseOrderId);
        if (!result.Success)
            return BadRequest(result);
        return Ok(result);
    }

    [HttpPost]
    [RequirePermission("Purchases.Manage")]
    public async Task<IActionResult> CreateDraft([FromBody] SavePurchaseOrderRequest request)
    {
        var result = await _service.CreateDraftAsync(request, CurrentUser);
        if (!result.Success)
            return BadRequest(result);
        return Ok(result);
    }

    [HttpPut("{id:guid}")]
    [RequirePermission("Purchases.Manage")]
    public async Task<IActionResult> UpdateDraft(Guid id, [FromBody] SavePurchaseOrderRequest request)
    {
        var result = await _service.UpdateDraftAsync(id, request, CurrentUser);
        if (!result.Success)
            return BadRequest(result);
        return Ok(result);
    }

    [HttpPost("{id:guid}/approve")]
    [RequirePermission("Purchases.Approve")]
    public async Task<IActionResult> Approve(Guid id)
    {
        var result = await _service.ApproveAsync(id, CurrentUser);
        if (!result.Success)
            return BadRequest(result);
        return Ok(result);
    }

    [HttpPost("{id:guid}/receive")]
    [RequirePermission("Purchases.Receive")]
    public async Task<IActionResult> Receive(Guid id, [FromBody] ReceivePurchaseOrderRequest request)
    {
        var result = await _service.ReceiveAsync(id, request, CurrentUser);
        if (!result.Success)
            return BadRequest(result);
        return Ok(result);
    }

    [HttpPost("{id:guid}/short-close")]
    [RequirePermission("Purchases.Approve")]
    public async Task<IActionResult> ShortClose(Guid id, [FromBody] ShortClosePurchaseOrderRequest request)
    {
        var result = await _service.ShortCloseAsync(id, request, CurrentUser);
        if (!result.Success)
            return BadRequest(result);
        return Ok(result);
    }

    [HttpPost("{id:guid}/cancel")]
    [RequirePermission("Purchases.Approve")]
    public async Task<IActionResult> Cancel(Guid id)
    {
        var result = await _service.CancelAsync(id, CurrentUser);
        if (!result.Success)
            return BadRequest(result);
        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    [RequirePermission("Purchases.Manage")]
    public async Task<IActionResult> DeleteDraft(Guid id)
    {
        var result = await _service.DeleteDraftAsync(id, CurrentUser);
        if (!result.Success)
            return BadRequest(result);
        return Ok(result);
    }
}
