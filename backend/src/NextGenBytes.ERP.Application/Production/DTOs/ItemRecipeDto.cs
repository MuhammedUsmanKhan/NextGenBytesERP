using System.ComponentModel.DataAnnotations;
using System.Globalization;
using NextGenBytes.ERP.Domain.Production;

namespace NextGenBytes.ERP.Application.Production.DTOs;

public sealed record ItemRecipeItemResponse(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? Description,
    Guid ProductTypeId,
    string ProductTypeCode,
    string ProductTypeName,
    Guid UnitId,
    string UnitName,
    string UnitShortName,
    string Quantity,
    string Wastage,
    int SortOrder);

public sealed record ItemRecipeListDto(
    Guid Id,
    string RecipeCode,
    Guid ProductId,
    string ProductCode,
    string ProductName,
    Guid ProductTypeId,
    string ProductTypeCode,
    string ProductTypeName,
    int ItemCount,
    string Status,
    DateTime LastUpdated);

public sealed record ItemRecipeResponse(
    Guid Id,
    string RecipeCode,
    Guid ProductId,
    string ProductCode,
    string ProductName,
    Guid ProductTypeId,
    string ProductTypeCode,
    string ProductTypeName,
    Guid UnitId,
    string UnitName,
    string UnitShortName,
    string Status,
    List<ItemRecipeItemResponse> Items,
    DateTime CreatedAt,
    string CreatedBy,
    DateTime? UpdatedAt,
    string? UpdatedBy);

public sealed record ItemRecipeProductOptionDto(
    Guid Id,
    string ProductCode,
    string Name,
    Guid ProductTypeId,
    string ProductTypeCode,
    string ProductTypeName,
    Guid UnitId,
    string UnitName,
    string UnitShortName,
    string? ColorScheme,
    string Status);

public sealed record CreateItemRecipeItemRequest(
    [Required] Guid ItemId,
    [MaxLength(500)] string? Description,
    [Required]
    [RegularExpression(@"^\d+(\.\d{1,15})?$", ErrorMessage = "Quantity must be a valid non-negative number with at most 15 decimal places.")]
    string Quantity,
    [Required]
    [RegularExpression(@"^\d+(\.\d{1,15})?$", ErrorMessage = "Wastage must be a valid non-negative number with at most 15 decimal places.")]
    string Wastage);

public sealed record CreateItemRecipeRequest(
    [Required] Guid ProductId,
    [Required][MaxLength(20)] string Status,
    [Required] List<CreateItemRecipeItemRequest> Items);

public sealed record UpdateItemRecipeRequest(
    [Required] Guid ProductId,
    [Required][MaxLength(20)] string Status,
    [Required] List<CreateItemRecipeItemRequest> Items);

public static class ItemRecipeMappings
{
    public static ItemRecipeItemResponse ToItemResponse(this ItemRecipeItem entity) => new(
        entity.Id,
        entity.ItemId,
        entity.Item?.ProductCode ?? string.Empty,
        entity.Item?.Name ?? string.Empty,
        entity.Description,
        entity.Item?.ProductTypeId ?? Guid.Empty,
        entity.Item?.ProductType?.Code ?? string.Empty,
        entity.Item?.ProductType?.Name ?? string.Empty,
        entity.Item?.UnitId ?? Guid.Empty,
        entity.Item?.Unit?.Name ?? string.Empty,
        entity.Item?.Unit?.ShortName ?? string.Empty,
        entity.Quantity.ToString("0.###############", CultureInfo.InvariantCulture),
        entity.Wastage.ToString("0.###############", CultureInfo.InvariantCulture),
        entity.SortOrder);

    public static ItemRecipeListDto ToListDto(this ItemRecipe entity) => new(
        entity.Id,
        entity.RecipeCode,
        entity.ProductId,
        entity.Product?.ProductCode ?? string.Empty,
        entity.Product?.Name ?? string.Empty,
        entity.Product?.ProductTypeId ?? Guid.Empty,
        entity.Product?.ProductType?.Code ?? string.Empty,
        entity.Product?.ProductType?.Name ?? string.Empty,
        entity.Items.Count,
        entity.Status,
        entity.UpdatedAt ?? entity.CreatedAt);

    public static ItemRecipeResponse ToResponse(this ItemRecipe entity) => new(
        entity.Id,
        entity.RecipeCode,
        entity.ProductId,
        entity.Product?.ProductCode ?? string.Empty,
        entity.Product?.Name ?? string.Empty,
        entity.Product?.ProductTypeId ?? Guid.Empty,
        entity.Product?.ProductType?.Code ?? string.Empty,
        entity.Product?.ProductType?.Name ?? string.Empty,
        entity.Product?.UnitId ?? Guid.Empty,
        entity.Product?.Unit?.Name ?? string.Empty,
        entity.Product?.Unit?.ShortName ?? string.Empty,
        entity.Status,
        entity.Items.OrderBy(i => i.SortOrder).Select(i => i.ToItemResponse()).ToList(),
        entity.CreatedAt,
        entity.CreatedBy,
        entity.UpdatedAt,
        entity.UpdatedBy);
}
