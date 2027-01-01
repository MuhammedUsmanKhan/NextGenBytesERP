using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NextGenBytes.ERP.Api.Authorization;
using NextGenBytes.ERP.Application.Purchases.DTOs;
using NextGenBytes.ERP.Application.Purchases.Interfaces;

namespace NextGenBytes.ERP.Api.Controllers.V1;

[ApiController]
[Route("api/v1/goods-receipts")]
[Authorize]
[ModuleGate("Purchases")]
public sealed class GoodsReceiptsController : ControllerBase
{
    private readonly IGoodsReceiptService _service;

    public GoodsReceiptsController(IGoodsReceiptService service)
    {
        _service = service;
    }

    private string CurrentUser =>
        User.Identity?.Name
        ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? User.FindFirstValue("sub")
        ?? "system";

    private string? ClientIp => HttpContext?.Connection?.RemoteIpAddress?.ToString();

    [HttpGet]
    [RequirePermission("GoodsReceipts.View")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] Guid? warehouseId = null,
        [FromQuery] DateTime? dateFrom = null,
        [FromQuery] DateTime? dateTo = null)
    {
        var result = await _service.GetAllAsync(page, pageSize, search, warehouseId, dateFrom, dateTo);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [RequirePermission("GoodsReceipts.View")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var result = await _service.GetByIdAsync(id);
        if (!result.Success)
            return NotFound(result);
        return Ok(result);
    }

    [HttpGet("{id:guid}/print")]
    [RequirePermission("GoodsReceipts.Print")]
    public async Task<IActionResult> GetForPrint(Guid id)
    {
        var result = await _service.GetForPrintAsync(id, CurrentUser, ClientIp);
        if (!result.Success)
            return NotFound(result);
        return Ok(result);
    }

    [HttpGet("next-code")]
    [RequirePermission("GoodsReceipts.View")]
    public async Task<IActionResult> GetNextReceiptNumber()
    {
        var result = await _service.GetNextReceiptNumberAsync();
        return Ok(result);
    }

    [HttpGet("eligible-purchase-orders")]
    [RequirePermission("GoodsReceipts.View")]
    public async Task<IActionResult> GetEligiblePurchaseOrders(
        [FromQuery] Guid? vendorId = null,
        [FromQuery] Guid? includePurchaseOrderId = null)
    {
        var result = await _service.GetEligiblePurchaseOrdersAsync(vendorId, includePurchaseOrderId);
        return Ok(result);
    }

    [HttpGet("check-duplicate-dc")]
    [RequirePermission("GoodsReceipts.View")]
    public async Task<IActionResult> CheckDuplicateDc(
        [FromQuery] Guid vendorId,
        [FromQuery] string dcNumber,
        [FromQuery] Guid? excludeGrnId = null)
    {
        var result = await _service.CheckDuplicateDcAsync(vendorId, dcNumber, excludeGrnId);
        return Ok(result);
    }

    [HttpPost]
    [RequirePermission("GoodsReceipts.Create")]
    public async Task<IActionResult> Create([FromBody] SaveGoodsReceiptRequest request)
    {
        var result = await _service.CreateAsync(request, CurrentUser, ClientIp);
        if (!result.Success)
            return BadRequest(result);
        return Ok(result);
    }

    [HttpPut("{id:guid}")]
    [RequirePermission("GoodsReceipts.Edit")]
    public async Task<IActionResult> Update(Guid id, [FromBody] SaveGoodsReceiptRequest request)
    {
        var result = await _service.UpdateAsync(id, request, CurrentUser, ClientIp);
        if (!result.Success)
            return BadRequest(result);
        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    [RequirePermission("GoodsReceipts.Delete")]
    public async Task<IActionResult> Delete(Guid id, [FromBody] DeleteGoodsReceiptRequest? request = null)
    {
        var result = await _service.DeleteAsync(id, request, CurrentUser, ClientIp);
        if (!result.Success)
            return BadRequest(result);
        return Ok(result);
    }
}
