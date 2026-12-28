using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NextGenBytes.ERP.Api.Authorization;
using NextGenBytes.ERP.Application.Production.DTOs;
using NextGenBytes.ERP.Application.Production.Interfaces;

namespace NextGenBytes.ERP.Api.Controllers.V1;

[ApiController]
[Route("api/v1/item-recipes")]
[Authorize]
[ModuleGate("Production")]
public sealed class ItemRecipesController : ControllerBase
{
    private readonly IItemRecipeService _itemRecipeService;

    public ItemRecipesController(IItemRecipeService itemRecipeService)
    {
        _itemRecipeService = itemRecipeService;
    }

    private string CurrentUser => User.Identity?.Name ?? "system";

    [HttpGet]
    [RequirePermission("Production.View")]
    [EndpointSummary("List item recipes (paginated)")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] Guid? productTypeId = null,
        [FromQuery] string? status = null)
    {
        var result = await _itemRecipeService.GetAllAsync(page, pageSize, search, productTypeId, status);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [RequirePermission("Production.View")]
    [EndpointSummary("Get item recipe by ID")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetById(Guid id)
    {
        var result = await _itemRecipeService.GetByIdAsync(id);
        if (!result.Success)
            return NotFound(result);
        return Ok(result);
    }

    [HttpGet("products")]
    [RequirePermission("Production.View")]
    [EndpointSummary("Search active Finished Goods and Semi Finished products eligible for recipes")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetEligibleProducts([FromQuery] string? search = null)
    {
        var result = await _itemRecipeService.GetEligibleProductsAsync(search);
        return Ok(result);
    }

    [HttpGet("next-code")]
    [RequirePermission("Production.View")]
    [EndpointSummary("Preview the next auto-generated item recipe code")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetNextCode()
    {
        var result = await _itemRecipeService.GetNextRecipeCodeAsync();
        return Ok(result);
    }

    [HttpGet("ingredient-items")]
    [RequirePermission("Production.View")]
    [EndpointSummary("Search active ingredient items allowed for a given recipe product")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetEligibleIngredientItems(
        [FromQuery] Guid parentProductId,
        [FromQuery] string? search = null)
    {
        var result = await _itemRecipeService.GetEligibleIngredientItemsAsync(parentProductId, search);
        if (!result.Success)
            return BadRequest(result);
        return Ok(result);
    }

    [HttpPost]
    [RequirePermission("Production.Manage")]
    [EndpointSummary("Create an item recipe (RecipeCode RCP-XXXXXX auto-generated)")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] CreateItemRecipeRequest request)
    {
        var result = await _itemRecipeService.CreateAsync(request, CurrentUser);
        if (!result.Success)
            return BadRequest(result);
        return Ok(result);
    }

    [HttpPut("{id:guid}")]
    [RequirePermission("Production.Manage")]
    [EndpointSummary("Update an item recipe (RecipeCode is immutable)")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateItemRecipeRequest request)
    {
        var result = await _itemRecipeService.UpdateAsync(id, request, CurrentUser);
        if (!result.Success)
            return result.Message?.Contains("not found", StringComparison.OrdinalIgnoreCase) == true
                ? NotFound(result)
                : BadRequest(result);
        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    [RequirePermission("Production.Manage")]
    [EndpointSummary("Soft delete an item recipe")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _itemRecipeService.DeleteAsync(id, CurrentUser);
        if (!result.Success)
            return NotFound(result);
        return Ok(result);
    }
}
