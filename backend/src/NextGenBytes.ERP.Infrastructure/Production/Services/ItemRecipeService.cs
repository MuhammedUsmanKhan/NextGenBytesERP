using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Common.Interfaces;
using NextGenBytes.ERP.Application.Production.DTOs;
using NextGenBytes.ERP.Application.Production.Interfaces;
using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.Production;
using NextGenBytes.ERP.Domain.Products;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.Infrastructure.Production.Services;

public sealed class ItemRecipeService : IItemRecipeService
{
    private const string CodePrefix = "RCP-";
    private static readonly HashSet<string> ValidStatuses = new(StringComparer.Ordinal)
    {
        "Draft",
        "Active",
        "Inactive"
    };

    private enum ProductTypeKind
    {
        Unknown,
        FinishedGoods,
        SemiFinished,
        RawMaterial,
        PackingMaterial
    }

    private readonly AppDbContext _context;
    private readonly ISequenceService _sequenceService;

    public ItemRecipeService(AppDbContext context, ISequenceService sequenceService)
    {
        _context = context;
        _sequenceService = sequenceService;
    }

    public async Task<ApiResponse<PagedResponse<ItemRecipeListDto>>> GetAllAsync(
        int page, int pageSize, string? search, Guid? productTypeId, string? status)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        IQueryable<ItemRecipe> query = _context.ItemRecipes
            .AsNoTracking()
            .Include(x => x.Product)
                .ThenInclude(p => p.ProductType)
            .Include(x => x.Items);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                x.RecipeCode.Contains(term) ||
                x.Product.ProductCode.Contains(term) ||
                x.Product.Name.Contains(term));
        }

        if (productTypeId.HasValue)
            query = query.Where(x => x.Product.ProductTypeId == productTypeId.Value);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt)
            .ThenByDescending(x => x.RecipeCode)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => x.ToListDto())
            .ToListAsync();

        return ApiResponse<PagedResponse<ItemRecipeListDto>>.Ok(
            new PagedResponse<ItemRecipeListDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            });
    }

    public async Task<ApiResponse<ItemRecipeResponse>> GetByIdAsync(Guid id)
    {
        var entity = await LoadRecipeQuery()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (entity is null)
            return ApiResponse<ItemRecipeResponse>.Fail($"Item Recipe with ID '{id}' not found.");

        return ApiResponse<ItemRecipeResponse>.Ok(entity.ToResponse());
    }

    public async Task<ApiResponse<string>> GetNextRecipeCodeAsync()
    {
        var nextNumber = await _sequenceService.PeekNextSequenceAsync("ItemRecipe", "DEFAULT");
        return ApiResponse<string>.Ok($"{CodePrefix}{nextNumber:D6}");
    }

    public async Task<ApiResponse<List<ItemRecipeProductOptionDto>>> GetEligibleProductsAsync(string? search)
    {
        var products = await QueryActiveProducts(search)
            .ToListAsync();

        var eligible = products
            .Where(p =>
            {
                var kind = ClassifyProductType(p.ProductType);
                return kind is ProductTypeKind.FinishedGoods or ProductTypeKind.SemiFinished;
            })
            .Select(ToProductOptionDto)
            .ToList();

        return ApiResponse<List<ItemRecipeProductOptionDto>>.Ok(eligible);
    }

    public async Task<ApiResponse<List<ItemRecipeProductOptionDto>>> GetEligibleIngredientItemsAsync(
        Guid parentProductId, string? search)
    {
        var parentProduct = await _context.Products
            .AsNoTracking()
            .Include(p => p.ProductType)
            .FirstOrDefaultAsync(p => p.Id == parentProductId && !p.IsDeleted);

        if (parentProduct is null)
            return ApiResponse<List<ItemRecipeProductOptionDto>>.Fail($"Product with ID '{parentProductId}' not found.");

        var parentKind = ClassifyProductType(parentProduct.ProductType);
        if (parentKind is not (ProductTypeKind.FinishedGoods or ProductTypeKind.SemiFinished))
            return ApiResponse<List<ItemRecipeProductOptionDto>>.Fail(
                "Recipes can only be created for Finished Goods or Semi Finished products.");

        var candidates = await QueryActiveProducts(search)
            .Where(p => p.Id != parentProductId)
            .ToListAsync();

        var allowed = candidates
            .Where(p => IsAllowedIngredient(parentKind, ClassifyProductType(p.ProductType)))
            .Select(ToProductOptionDto)
            .ToList();

        return ApiResponse<List<ItemRecipeProductOptionDto>>.Ok(allowed);
    }

    public async Task<ApiResponse<ItemRecipeResponse>> CreateAsync(CreateItemRecipeRequest request, string createdBy)
    {
        var validationError = await ValidateRecipeRequestAsync(
            null,
            request.ProductId,
            request.Status,
            request.Items);

        if (validationError is not null)
            return ApiResponse<ItemRecipeResponse>.Fail(validationError);

        await using var tx = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            var nextNumber = await _sequenceService.GetNextSequenceAsync("ItemRecipe", "DEFAULT");
            var recipeCode = $"{CodePrefix}{nextNumber:D6}";

            var entity = new ItemRecipe
            {
                Id = Guid.NewGuid(),
                RecipeCode = recipeCode,
                ProductId = request.ProductId,
                Status = request.Status.Trim(),
                CreatedBy = createdBy
            };

            for (var index = 0; index < request.Items.Count; index++)
            {
                var item = request.Items[index];
                entity.Items.Add(new ItemRecipeItem
                {
                    Id = Guid.NewGuid(),
                    ItemRecipeId = entity.Id,
                    ItemId = item.ItemId,
                    Description = string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim(),
                    Quantity = ParseDecimalInvariant(item.Quantity),
                    Wastage = ParseDecimalInvariant(item.Wastage),
                    SortOrder = index + 1,
                    CreatedBy = createdBy
                });
            }

            _context.ItemRecipes.Add(entity);
            await _context.SaveChangesAsync();
            if (tx is not null)
                await tx.CommitAsync();

            var saved = await LoadRecipeQuery().FirstAsync(x => x.Id == entity.Id);
            return ApiResponse<ItemRecipeResponse>.Ok(
                saved.ToResponse(),
                $"Item Recipe created successfully. Recipe ID: {recipeCode}");
        }
        catch
        {
            if (tx is not null)
                await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<ApiResponse<ItemRecipeResponse>> UpdateAsync(Guid id, UpdateItemRecipeRequest request, string updatedBy)
    {
        var entity = await _context.ItemRecipes
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (entity is null)
            return ApiResponse<ItemRecipeResponse>.Fail($"Item Recipe with ID '{id}' not found.");

        var validationError = await ValidateRecipeRequestAsync(
            id,
            request.ProductId,
            request.Status,
            request.Items);

        if (validationError is not null)
            return ApiResponse<ItemRecipeResponse>.Fail(validationError);

        entity.ProductId = request.ProductId;
        entity.Status = request.Status.Trim();
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UpdatedBy = updatedBy;

        foreach (var existingItem in entity.Items.ToList())
        {
            _context.Entry(existingItem).State = EntityState.Deleted;
        }

        for (var index = 0; index < request.Items.Count; index++)
        {
            var item = request.Items[index];
            _context.ItemRecipeItems.Add(new ItemRecipeItem
            {
                Id = Guid.NewGuid(),
                ItemRecipeId = entity.Id,
                ItemId = item.ItemId,
                Description = string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim(),
                Quantity = ParseDecimalInvariant(item.Quantity),
                Wastage = ParseDecimalInvariant(item.Wastage),
                SortOrder = index + 1,
                CreatedBy = updatedBy
            });
        }

        await _context.SaveChangesAsync();

        var saved = await LoadRecipeQuery().FirstAsync(x => x.Id == entity.Id);
        return ApiResponse<ItemRecipeResponse>.Ok(saved.ToResponse(), "Item Recipe updated successfully.");
    }

    public async Task<ApiResponse<bool>> DeleteAsync(Guid id, string deletedBy)
    {
        var entity = await _context.ItemRecipes.FirstOrDefaultAsync(x => x.Id == id);
        if (entity is null)
            return ApiResponse<bool>.Fail($"Item Recipe with ID '{id}' not found.");

        entity.IsDeleted = true;
        entity.DeletedAt = DateTime.UtcNow;
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UpdatedBy = deletedBy;

        await _context.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true, "Item Recipe deleted successfully.");
    }

    private IQueryable<ItemRecipe> LoadRecipeQuery() =>
        _context.ItemRecipes
            .AsNoTracking()
            .Include(x => x.Product)
                .ThenInclude(p => p.ProductType)
            .Include(x => x.Product)
                .ThenInclude(p => p.Unit)
            .Include(x => x.Items)
                .ThenInclude(i => i.Item)
                    .ThenInclude(p => p.ProductType)
            .Include(x => x.Items)
                .ThenInclude(i => i.Item)
                    .ThenInclude(p => p.Unit);

    private IQueryable<Product> QueryActiveProducts(string? search)
    {
        var query = _context.Products
            .AsNoTracking()
            .Include(p => p.ProductType)
            .Include(p => p.Unit)
            .Where(p => !p.IsDeleted && p.Status == "Active");

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p => p.ProductCode.Contains(term) || p.Name.Contains(term));
        }

        return query.OrderBy(p => p.ProductCode);
    }

    private async Task<string?> ValidateRecipeRequestAsync(
        Guid? existingRecipeId,
        Guid productId,
        string status,
        List<CreateItemRecipeItemRequest>? items)
    {
        var normalizedStatus = status?.Trim() ?? string.Empty;
        if (!ValidStatuses.Contains(normalizedStatus))
            return "Status must be Draft, Active, or Inactive.";

        if (items is null || items.Count == 0)
            return "At least one item is required.";

        var parentProduct = await _context.Products
            .AsNoTracking()
            .Include(p => p.ProductType)
            .FirstOrDefaultAsync(p => p.Id == productId && !p.IsDeleted);

        if (parentProduct is null)
            return $"Product with ID '{productId}' not found.";

        if (parentProduct.Status != "Active")
            return $"Product '{parentProduct.Name}' must be Active to have a recipe.";

        var parentKind = ClassifyProductType(parentProduct.ProductType);
        if (parentKind is not (ProductTypeKind.FinishedGoods or ProductTypeKind.SemiFinished))
            return "Recipes can only be created for Finished Goods or Semi Finished products.";

        if (normalizedStatus == "Active")
        {
            var hasOtherActive = await _context.ItemRecipes
                .AsNoTracking()
                .AnyAsync(x =>
                    x.ProductId == productId &&
                    x.Status == "Active" &&
                    (!existingRecipeId.HasValue || x.Id != existingRecipeId.Value));

            if (hasOtherActive)
                return $"An Active recipe already exists for '{parentProduct.Name}'. Deactivate the existing recipe or save this one as Draft.";
        }

        var seenItemIds = new HashSet<Guid>();
        foreach (var item in items)
        {
            if (item.ItemId == Guid.Empty)
                return "All recipe rows must specify a valid item.";

            if (item.ItemId == productId)
                return "A product cannot reference itself as a recipe ingredient.";

            if (!seenItemIds.Add(item.ItemId))
                return "Duplicate items are not allowed in the same recipe.";

            if (!TryParseDecimal(item.Quantity, out var quantity, out var qtyTooManyDecimals))
                return qtyTooManyDecimals
                    ? "Quantity must have at most 15 decimal places."
                    : "All item quantities must be valid numbers.";

            if (quantity <= 0)
                return "All item quantities must be greater than 0.";

            if (!TryParseDecimal(item.Wastage, out var wastage, out var wastageTooManyDecimals))
                return wastageTooManyDecimals
                    ? "Wastage must have at most 15 decimal places."
                    : "Wastage must be a valid number.";

            if (wastage < 0)
                return "Wastage cannot be negative.";
        }

        var itemIds = seenItemIds.ToList();
        var itemProducts = await _context.Products
            .AsNoTracking()
            .Include(p => p.ProductType)
            .Where(p => itemIds.Contains(p.Id) && !p.IsDeleted)
            .ToDictionaryAsync(p => p.Id);

        foreach (var item in items)
        {
            if (!itemProducts.TryGetValue(item.ItemId, out var component))
                return $"Item with ID '{item.ItemId}' not found.";

            if (component.Status != "Active")
                return $"Item '{component.Name}' must be Active.";

            var componentKind = ClassifyProductType(component.ProductType);
            if (!IsAllowedIngredient(parentKind, componentKind))
            {
                return parentKind == ProductTypeKind.FinishedGoods
                    ? $"Item '{component.Name}' ({component.ProductType?.Name}) is not allowed. Finished Goods recipes may only contain Semi Finished, Raw Material, or Packing Material items."
                    : $"Item '{component.Name}' ({component.ProductType?.Name}) is not allowed. Semi Finished recipes may only contain Raw Material or Packing Material items.";
            }
        }

        return null;
    }

    private static decimal ParseDecimalInvariant(string raw) =>
        decimal.Parse(raw.Trim(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    private static bool TryParseDecimal(string? raw, out decimal value, out bool tooManyDecimals)
    {
        value = 0m;
        tooManyDecimals = false;

        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var trimmed = raw.Trim();
        if (!decimal.TryParse(
                trimmed,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out value))
        {
            return false;
        }

        var dotIndex = trimmed.IndexOf('.');
        if (dotIndex >= 0 && trimmed.Length - dotIndex - 1 > 15)
        {
            tooManyDecimals = true;
            return false;
        }

        return true;
    }

    private static ProductTypeKind ClassifyProductType(ProductType? productType)
    {
        if (productType is null)
            return ProductTypeKind.Unknown;

        var code = productType.Code?.Trim().ToUpperInvariant();
        if (code == "FIN") return ProductTypeKind.FinishedGoods;
        if (code == "SEMI") return ProductTypeKind.SemiFinished;
        if (code == "RAW") return ProductTypeKind.RawMaterial;
        if (code == "PACK") return ProductTypeKind.PackingMaterial;

        var name = productType.Name?.Trim().ToUpperInvariant() ?? string.Empty;
        if (name.Contains("FINISHED GOODS")) return ProductTypeKind.FinishedGoods;
        if (name.Contains("SEMI FINISHED") || name.Contains("SEMI-FINISHED")) return ProductTypeKind.SemiFinished;
        if (name.Contains("RAW")) return ProductTypeKind.RawMaterial;
        if (name.Contains("PACK")) return ProductTypeKind.PackingMaterial;

        return ProductTypeKind.Unknown;
    }

    private static bool IsAllowedIngredient(ProductTypeKind parentKind, ProductTypeKind componentKind) =>
        parentKind switch
        {
            ProductTypeKind.FinishedGoods => componentKind is ProductTypeKind.SemiFinished
                or ProductTypeKind.RawMaterial
                or ProductTypeKind.PackingMaterial,
            ProductTypeKind.SemiFinished => componentKind is ProductTypeKind.RawMaterial
                or ProductTypeKind.PackingMaterial,
            _ => false
        };

    private static ItemRecipeProductOptionDto ToProductOptionDto(Product product) => new(
        product.Id,
        product.ProductCode,
        product.Name,
        product.ProductTypeId,
        product.ProductType?.Code ?? string.Empty,
        product.ProductType?.Name ?? string.Empty,
        product.UnitId,
        product.Unit?.Name ?? string.Empty,
        product.Unit?.ShortName ?? string.Empty,
        product.ColorScheme,
        product.Status);
}
