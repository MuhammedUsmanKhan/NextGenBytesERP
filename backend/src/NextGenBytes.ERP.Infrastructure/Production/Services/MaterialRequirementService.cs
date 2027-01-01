using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Common.Interfaces;
using NextGenBytes.ERP.Application.Production.DTOs;
using NextGenBytes.ERP.Application.Production.Interfaces;
using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.Production;
using NextGenBytes.ERP.Domain.Products;
using NextGenBytes.ERP.Domain.Purchases;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.Infrastructure.Production.Services;

public sealed class MaterialRequirementService : IMaterialRequirementService
{
    private const string CodePrefix = "MR-";
    private const string SequenceEntityName = "MaterialRequirement";
    private const string ReservationReferenceType = "MaterialRequirement";

    private readonly AppDbContext _context;
    private readonly ISequenceService _sequenceService;

    public MaterialRequirementService(AppDbContext context, ISequenceService sequenceService)
    {
        _context = context;
        _sequenceService = sequenceService;
    }

    public async Task<ApiResponse<PagedResponse<MaterialRequirementListDto>>> GetAllAsync(
        int page, int pageSize, string? search, string? status)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _context.MaterialRequirements
            .AsNoTracking()
            .Include(x => x.SalesOrder)
                .ThenInclude(so => so.Customer)
            .Include(x => x.Warehouse)
            .Include(x => x.Items)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("All", StringComparison.OrdinalIgnoreCase))
            query = query.Where(x => x.Status == status);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(x =>
                x.RequirementNumber.ToLower().Contains(term) ||
                (x.Reference != null && x.Reference.ToLower().Contains(term)) ||
                x.SalesOrder.SalesOrderNumber.ToLower().Contains(term) ||
                x.SalesOrder.Customer.CompanyName.ToLower().Contains(term) ||
                x.Warehouse.Name.ToLower().Contains(term));
        }

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new MaterialRequirementListDto(
                x.Id,
                x.RequirementNumber,
                x.RequirementDate,
                x.Reference,
                x.Status,
                x.SalesOrderId,
                x.SalesOrder.SalesOrderNumber,
                x.SalesOrder.Customer.CompanyName,
                x.WarehouseId,
                x.Warehouse.Name,
                x.Items.Count,
                x.Items.Count(i => i.ToBuyQty > 0m),
                x.UpdatedAt ?? x.CreatedAt))
            .ToListAsync();

        return ApiResponse<PagedResponse<MaterialRequirementListDto>>.Ok(new PagedResponse<MaterialRequirementListDto>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        });
    }

    public async Task<ApiResponse<MaterialRequirementResponse>> GetByIdAsync(Guid id)
    {
        var response = await BuildResponseAsync(id);
        if (response is null)
            return ApiResponse<MaterialRequirementResponse>.Fail("Material requirement not found.");

        return ApiResponse<MaterialRequirementResponse>.Ok(response);
    }

    public async Task<ApiResponse<string>> GetNextCodeAsync()
    {
        var nextNumber = await _sequenceService.PeekNextSequenceAsync(SequenceEntityName, "DEFAULT");
        return ApiResponse<string>.Ok($"{CodePrefix}{nextNumber:D6}");
    }

    public async Task<ApiResponse<CalculateMaterialRequirementResponse>> CalculateAsync(
        CalculateMaterialRequirementRequest request)
    {
        return await RunCalculationAsync(request, excludeRequirementId: null);
    }

    public async Task<ApiResponse<MaterialRequirementResponse>> CreateDraftAsync(
        SaveMaterialRequirementRequest request, string createdBy)
    {
        var calcResult = await RunCalculationAsync(
            new CalculateMaterialRequirementRequest(
                request.SalesOrderId,
                request.WarehouseId,
                request.UseFinishedStock,
                request.UseSemiFinishedStock,
                request.UseMaterialStock,
                request.CountOpenPOs),
            excludeRequirementId: null);

        if (!calcResult.Success || calcResult.Data is null)
            return ApiResponse<MaterialRequirementResponse>.Fail(calcResult.Message ?? "Calculation failed.");

        var seq = await _sequenceService.GetNextSequenceAsync(SequenceEntityName, "DEFAULT");
        var requirement = new MaterialRequirement
        {
            Id = Guid.NewGuid(),
            RequirementNumber = $"{CodePrefix}{seq:D6}",
            RequirementDate = request.RequirementDate,
            Reference = string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim(),
            Status = "Draft",
            SalesOrderId = request.SalesOrderId,
            WarehouseId = request.WarehouseId,
            UseFinishedStock = request.UseFinishedStock,
            UseSemiFinishedStock = request.UseSemiFinishedStock,
            UseMaterialStock = request.UseMaterialStock,
            CountOpenPOs = request.CountOpenPOs,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = createdBy
        };

        ApplyCalculationToEntity(requirement, calcResult.Data);

        _context.MaterialRequirements.Add(requirement);
        await _context.SaveChangesAsync();

        var response = await BuildResponseAsync(requirement.Id);
        return ApiResponse<MaterialRequirementResponse>.Ok(response!, "Material requirement draft created.");
    }

    public async Task<ApiResponse<MaterialRequirementResponse>> UpdateDraftAsync(
        Guid id, SaveMaterialRequirementRequest request, string updatedBy)
    {
        var requirement = await _context.MaterialRequirements
            .Include(x => x.Items)
            .Include(x => x.BreakdownNodes)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (requirement is null)
            return ApiResponse<MaterialRequirementResponse>.Fail("Material requirement not found.");

        if (requirement.Status != "Draft")
            return ApiResponse<MaterialRequirementResponse>.Fail("Only Draft material requirements can be edited.");

        var calcResult = await RunCalculationAsync(
            new CalculateMaterialRequirementRequest(
                request.SalesOrderId,
                request.WarehouseId,
                request.UseFinishedStock,
                request.UseSemiFinishedStock,
                request.UseMaterialStock,
                request.CountOpenPOs),
            excludeRequirementId: id);

        if (!calcResult.Success || calcResult.Data is null)
            return ApiResponse<MaterialRequirementResponse>.Fail(calcResult.Message ?? "Calculation failed.");

        foreach (var existingNode in requirement.BreakdownNodes.ToList())
            _context.Entry(existingNode).State = EntityState.Deleted;

        foreach (var existingItem in requirement.Items.ToList())
            _context.Entry(existingItem).State = EntityState.Deleted;

        requirement.SalesOrderId = request.SalesOrderId;
        requirement.WarehouseId = request.WarehouseId;
        requirement.RequirementDate = request.RequirementDate;
        requirement.Reference = string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim();
        requirement.UseFinishedStock = request.UseFinishedStock;
        requirement.UseSemiFinishedStock = request.UseSemiFinishedStock;
        requirement.UseMaterialStock = request.UseMaterialStock;
        requirement.CountOpenPOs = request.CountOpenPOs;
        requirement.UpdatedAt = DateTime.UtcNow;
        requirement.UpdatedBy = updatedBy;

        ApplyCalculationToEntity(requirement, calcResult.Data);

        await _context.SaveChangesAsync();

        var response = await BuildResponseAsync(requirement.Id);
        return ApiResponse<MaterialRequirementResponse>.Ok(response!, "Material requirement draft updated.");
    }

    public async Task<ApiResponse<ConfirmMaterialRequirementResponse>> ConfirmAsync(Guid id, string confirmedBy)
    {
        await using var tx = await _context.Database.BeginTransactionAsync();

        var requirement = await _context.MaterialRequirements
            .Include(x => x.Items)
            .Include(x => x.BreakdownNodes)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (requirement is null)
            return ApiResponse<ConfirmMaterialRequirementResponse>.Fail("Material requirement not found.");

        if (requirement.Status != "Draft")
            return ApiResponse<ConfirmMaterialRequirementResponse>.Fail("Only Draft material requirements can be confirmed.");

        var hasOtherConfirmed = await _context.MaterialRequirements
            .AnyAsync(x => x.Id != id && x.SalesOrderId == requirement.SalesOrderId && x.Status == "Confirmed");

        if (hasOtherConfirmed)
            return ApiResponse<ConfirmMaterialRequirementResponse>.Fail(
                "A Confirmed material requirement already exists for this Sales Order. Cancel it before confirming another.");

        var calcResult = await RunCalculationAsync(
            new CalculateMaterialRequirementRequest(
                requirement.SalesOrderId,
                requirement.WarehouseId,
                requirement.UseFinishedStock,
                requirement.UseSemiFinishedStock,
                requirement.UseMaterialStock,
                requirement.CountOpenPOs),
            excludeRequirementId: id);

        if (!calcResult.Success || calcResult.Data is null)
            return ApiResponse<ConfirmMaterialRequirementResponse>.Fail(calcResult.Message ?? "Calculation failed.");

        if (HasCalculationChanged(requirement, calcResult.Data))
        {
            return ApiResponse<ConfirmMaterialRequirementResponse>.Ok(
                new ConfirmMaterialRequirementResponse(
                    RequiresReconfirmation: true,
                    ReconfirmationReason: "Stock levels or active recipes have changed since this draft was saved. Review the updated figures and confirm again.",
                    Requirement: null,
                    UpdatedCalculation: calcResult.Data));
        }

        // Aggregate all stock to reserve across breakdown nodes (Finished/SemiFinished) and material items
        var toReserveByProduct = new Dictionary<Guid, decimal>();
        foreach (var node in requirement.BreakdownNodes)
        {
            if (node.StockUsedQty > 0m)
                toReserveByProduct[node.ProductId] = toReserveByProduct.GetValueOrDefault(node.ProductId) + node.StockUsedQty;
        }
        foreach (var item in requirement.Items)
        {
            if (item.ReservedFromStockQty > 0m)
                toReserveByProduct[item.ProductId] = toReserveByProduct.GetValueOrDefault(item.ProductId) + item.ReservedFromStockQty;
        }

        var productIds = toReserveByProduct.Keys.ToList();
        var inventories = productIds.Count == 0
            ? new Dictionary<Guid, Domain.Inventory.Inventory>()
            : await _context.Inventories
                .Where(inv => inv.WarehouseId == requirement.WarehouseId && productIds.Contains(inv.ProductId))
                .ToDictionaryAsync(inv => inv.ProductId);

        var now = DateTime.UtcNow;
        foreach (var (productId, qtyToReserve) in toReserveByProduct)
        {
            if (!inventories.TryGetValue(productId, out var inv))
                return ApiResponse<ConfirmMaterialRequirementResponse>.Fail(
                    $"Inventory record not found for product '{productId}' in the selected warehouse.");

            var available = inv.QuantityOnHand - inv.ReservedQuantity;
            if (available < qtyToReserve)
                return ApiResponse<ConfirmMaterialRequirementResponse>.Fail(
                    $"Insufficient available stock for product '{productId}' (available: {available}, required to reserve: {qtyToReserve}).");

            inv.ReservedQuantity += qtyToReserve;
            inv.UpdatedAt = now;

            _context.StockReservations.Add(new StockReservation
            {
                Id = Guid.NewGuid(),
                ProductId = productId,
                WarehouseId = requirement.WarehouseId,
                ReferenceType = ReservationReferenceType,
                ReferenceId = requirement.Id,
                ReservedQuantity = qtyToReserve,
                Status = "Active",
                CreatedAt = now,
                CreatedBy = confirmedBy
            });
        }

        var itemsToClaim = requirement.CountOpenPOs
            ? requirement.Items
                .Select(i => new
                {
                    Item = i,
                    ClaimNeeded = Math.Min(Math.Max(0m, i.RequiredQty - i.ReservedFromStockQty), i.OnOrderFreeQty)
                })
                .Where(x => x.ClaimNeeded > 0m)
                .ToList()
            : [];

        if (itemsToClaim.Count > 0)
        {
            var claimProductIds = itemsToClaim.Select(x => x.Item.ProductId).Distinct().ToList();
            var eligiblePoLines = await _context.PurchaseOrderItems
                .Include(i => i.PurchaseOrder)
                .Include(i => i.Claims)
                .Where(i =>
                    claimProductIds.Contains(i.ProductId) &&
                    !i.PurchaseOrder.IsDeleted &&
                    i.PurchaseOrder.WarehouseId == requirement.WarehouseId &&
                    (i.PurchaseOrder.Status == "Approved" || i.PurchaseOrder.Status == "PartiallyReceived") &&
                    i.OrderedQuantity > i.ReceivedQuantity)
                .OrderBy(i => i.PurchaseOrder.OrderDate)
                .ThenBy(i => i.PurchaseOrder.CreatedAt)
                .ThenBy(i => i.SortOrder)
                .ToListAsync();

            var poLinesByProduct = eligiblePoLines
                .GroupBy(i => i.ProductId)
                .ToDictionary(g => g.Key, g => g.ToList());

            foreach (var entry in itemsToClaim)
            {
                var remainingToClaim = entry.ClaimNeeded;
                if (poLinesByProduct.TryGetValue(entry.Item.ProductId, out var lines))
                {
                    foreach (var poLine in lines)
                    {
                        if (remainingToClaim <= 0m)
                            break;

                        var activeClaimed = poLine.Claims
                            .Where(c => c.Status == "Active")
                            .Sum(c => c.ClaimedQuantity - c.ConvertedToReservationQty);
                        var freeOnLine = Math.Max(0m, poLine.OrderedQuantity - poLine.ReceivedQuantity - activeClaimed);
                        var take = Math.Min(remainingToClaim, freeOnLine);
                        if (take <= 0m)
                            continue;

                        var claim = new PurchaseOrderClaim
                        {
                            Id = Guid.NewGuid(),
                            PurchaseOrderItemId = poLine.Id,
                            MaterialRequirementId = requirement.Id,
                            MaterialRequirementItemId = entry.Item.Id,
                            ClaimedQuantity = take,
                            ConvertedToReservationQty = 0m,
                            Status = "Active",
                            CreatedAt = now,
                            CreatedBy = confirmedBy
                        };
                        _context.PurchaseOrderClaims.Add(claim);
                        poLine.Claims.Add(claim);
                        remainingToClaim -= take;
                    }
                }

                if (remainingToClaim > 0m)
                {
                    return ApiResponse<ConfirmMaterialRequirementResponse>.Fail(
                        "Incoming PO quantity was modified concurrently by another user. Please recalculate and try again.");
                }
            }
        }

        requirement.Status = "Confirmed";
        requirement.UpdatedAt = now;
        requirement.UpdatedBy = confirmedBy;

        try
        {
            await _context.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return ApiResponse<ConfirmMaterialRequirementResponse>.Fail(
                "Stock was modified concurrently by another user. Please recalculate and try again.");
        }
        catch (DbUpdateException)
        {
            return ApiResponse<ConfirmMaterialRequirementResponse>.Fail(
                "Unable to confirm material requirement due to a conflicting confirmed requirement or concurrent update.");
        }

        var response = await BuildResponseAsync(requirement.Id);
        return ApiResponse<ConfirmMaterialRequirementResponse>.Ok(
            new ConfirmMaterialRequirementResponse(
                RequiresReconfirmation: false,
                ReconfirmationReason: null,
                Requirement: response,
                UpdatedCalculation: null),
            "Material requirement confirmed and stock reserved.");
    }

    public async Task<ApiResponse<MaterialRequirementResponse>> CancelAsync(Guid id, string cancelledBy)
    {
        await using var tx = await _context.Database.BeginTransactionAsync();

        var requirement = await _context.MaterialRequirements
            .FirstOrDefaultAsync(x => x.Id == id);

        if (requirement is null)
            return ApiResponse<MaterialRequirementResponse>.Fail("Material requirement not found.");

        if (requirement.Status != "Confirmed")
            return ApiResponse<MaterialRequirementResponse>.Fail("Only Confirmed material requirements can be cancelled.");

        var activeReservations = await _context.StockReservations
            .Where(r => r.ReferenceType == ReservationReferenceType && r.ReferenceId == id && r.Status == "Active")
            .ToListAsync();

        var now = DateTime.UtcNow;
        if (activeReservations.Count > 0)
        {
            var productIds = activeReservations.Select(r => r.ProductId).Distinct().ToList();
            var inventories = await _context.Inventories
                .Where(inv => inv.WarehouseId == requirement.WarehouseId && productIds.Contains(inv.ProductId))
                .ToDictionaryAsync(inv => inv.ProductId);

            foreach (var res in activeReservations)
            {
                if (inventories.TryGetValue(res.ProductId, out var inv))
                {
                    inv.ReservedQuantity = Math.Max(0m, inv.ReservedQuantity - res.ReservedQuantity);
                    inv.UpdatedAt = now;
                }

                res.Status = "Released";
                res.ReleasedAt = now;
                res.ReleasedBy = cancelledBy;
            }
        }

        var activeClaims = await _context.PurchaseOrderClaims
            .Where(c => c.MaterialRequirementId == id && c.Status == "Active")
            .ToListAsync();

        foreach (var claim in activeClaims)
        {
            claim.Status = "Cancelled";
            claim.UpdatedAt = now;
            claim.UpdatedBy = cancelledBy;
        }

        requirement.Status = "Cancelled";
        requirement.UpdatedAt = now;
        requirement.UpdatedBy = cancelledBy;

        await _context.SaveChangesAsync();
        await tx.CommitAsync();

        var response = await BuildResponseAsync(requirement.Id);
        return ApiResponse<MaterialRequirementResponse>.Ok(response!, "Material requirement cancelled and reservations released.");
    }

    public async Task<ApiResponse<bool>> DeleteDraftAsync(Guid id, string deletedBy)
    {
        var requirement = await _context.MaterialRequirements
            .FirstOrDefaultAsync(x => x.Id == id);

        if (requirement is null)
            return ApiResponse<bool>.Fail("Material requirement not found.");

        if (requirement.Status != "Draft")
            return ApiResponse<bool>.Fail("Only Draft material requirements can be deleted.");

        var now = DateTime.UtcNow;
        requirement.IsDeleted = true;
        requirement.DeletedAt = now;
        requirement.UpdatedAt = now;
        requirement.UpdatedBy = deletedBy;

        await _context.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true, "Material requirement draft deleted.");
    }

    private async Task<ApiResponse<CalculateMaterialRequirementResponse>> RunCalculationAsync(
        CalculateMaterialRequirementRequest request,
        Guid? excludeRequirementId)
    {
        var salesOrder = await _context.SalesOrders
            .AsNoTracking()
            .Include(so => so.Items)
                .ThenInclude(i => i.Product)
                    .ThenInclude(p => p.ProductType)
            .Include(so => so.Items)
                .ThenInclude(i => i.Product)
                    .ThenInclude(p => p.Unit)
            .FirstOrDefaultAsync(so => so.Id == request.SalesOrderId);

        if (salesOrder is null)
            return ApiResponse<CalculateMaterialRequirementResponse>.Fail("Sales Order not found.");

        if (!string.Equals(salesOrder.Status, "Open", StringComparison.OrdinalIgnoreCase))
            return ApiResponse<CalculateMaterialRequirementResponse>.Fail("Material requirements can only be calculated for Open Sales Orders.");

        if (salesOrder.Items.Count == 0)
            return ApiResponse<CalculateMaterialRequirementResponse>.Fail("Sales Order has no line items.");

        var warehouse = await _context.Warehouses
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == request.WarehouseId);

        if (warehouse is null)
            return ApiResponse<CalculateMaterialRequirementResponse>.Fail("Warehouse not found.");

        var hasConfirmed = await _context.MaterialRequirements
            .AsNoTracking()
            .AnyAsync(x => x.SalesOrderId == request.SalesOrderId
                        && x.Status == "Confirmed"
                        && (!excludeRequirementId.HasValue || x.Id != excludeRequirementId.Value));

        if (hasConfirmed)
            return ApiResponse<CalculateMaterialRequirementResponse>.Fail(
                $"A Confirmed material requirement already exists for Sales Order '{salesOrder.SalesOrderNumber}'.");

        var activeRecipes = await _context.ItemRecipes
            .AsNoTracking()
            .Where(r => r.Status == "Active")
            .Include(r => r.Items)
                .ThenInclude(ri => ri.Item)
                    .ThenInclude(p => p.ProductType)
            .Include(r => r.Items)
                .ThenInclude(ri => ri.Item)
                    .ThenInclude(p => p.Unit)
            .ToListAsync();

        var recipeByProductId = activeRecipes.ToDictionary(r => r.ProductId);

        var remainingAvailable = await _context.Inventories
            .AsNoTracking()
            .Where(inv => inv.WarehouseId == request.WarehouseId)
            .ToDictionaryAsync(
                inv => inv.ProductId,
                inv => Math.Max(0m, inv.QuantityOnHand - inv.ReservedQuantity));

        var remainingIncomingFree = new Dictionary<Guid, decimal>();
        if (request.CountOpenPOs)
        {
            var openPoLines = await _context.PurchaseOrderItems
                .AsNoTracking()
                .Include(i => i.PurchaseOrder)
                .Include(i => i.Claims)
                .Where(i =>
                    !i.PurchaseOrder.IsDeleted &&
                    i.PurchaseOrder.WarehouseId == request.WarehouseId &&
                    (i.PurchaseOrder.Status == "Approved" || i.PurchaseOrder.Status == "PartiallyReceived") &&
                    i.OrderedQuantity > i.ReceivedQuantity)
                .ToListAsync();

            foreach (var line in openPoLines)
            {
                var activeClaimed = line.Claims
                    .Where(c => c.Status == "Active" && (!excludeRequirementId.HasValue || c.MaterialRequirementId != excludeRequirementId.Value))
                    .Sum(c => Math.Max(0m, c.ClaimedQuantity - c.ConvertedToReservationQty));
                var lineFree = Math.Max(0m, line.OrderedQuantity - line.ReceivedQuantity - activeClaimed);
                if (lineFree > 0m)
                {
                    remainingIncomingFree[line.ProductId] =
                        remainingIncomingFree.GetValueOrDefault(line.ProductId, 0m) + lineFree;
                }
            }
        }

        var breakdownNodes = new List<MaterialRequirementBreakdownNodeDto>();
        var materialTotals = new Dictionary<Guid, decimal>();
        var materialProducts = new Dictionary<Guid, Product>();
        var materialOrder = new List<Guid>();
        var sortCounter = 0;

        foreach (var soItem in salesOrder.Items)
        {
            var product = soItem.Product;
            var role = ClassifyProductRole(product.ProductType);
            var avail = remainingAvailable.GetValueOrDefault(product.Id, 0m);

            var useStock = role switch
            {
                "Finished" => request.UseFinishedStock,
                "SemiFinished" => request.UseSemiFinishedStock,
                _ => request.UseMaterialStock
            };

            var stockUsed = useStock ? Math.Min(soItem.Quantity, avail) : 0m;
            if (stockUsed > 0m)
                remainingAvailable[product.Id] = avail - stockUsed;

            var toProduce = Math.Max(0m, soItem.Quantity - stockUsed);

            if (role is "Finished" or "SemiFinished")
            {
                recipeByProductId.TryGetValue(product.Id, out var recipe);
                if (toProduce > 0m && recipe is null)
                {
                    return ApiResponse<CalculateMaterialRequirementResponse>.Fail(
                        $"No active recipe found for product '{product.Name}' ({product.ProductCode}).");
                }

                var rootNodeId = Guid.NewGuid();
                breakdownNodes.Add(new MaterialRequirementBreakdownNodeDto(
                    Id: rootNodeId,
                    ParentNodeId: null,
                    ProductId: product.Id,
                    ProductCode: product.ProductCode,
                    ProductName: product.Name,
                    ItemRole: role,
                    UnitShortName: product.Unit?.ShortName ?? string.Empty,
                    RecipeId: recipe?.Id,
                    RecipeCode: recipe?.RecipeCode,
                    DemandQty: soItem.Quantity,
                    StockUsedQty: stockUsed,
                    ToProduceQty: toProduce,
                    Depth: 0,
                    SortOrder: sortCounter++));

                if (toProduce > 0m && recipe is not null)
                {
                    var visiting = new HashSet<Guid> { product.Id };
                    var error = ExplodeRecipe(
                        recipe,
                        toProduce,
                        rootNodeId,
                        depth: 1,
                        visiting,
                        request,
                        recipeByProductId,
                        remainingAvailable,
                        breakdownNodes,
                        materialTotals,
                        materialProducts,
                        materialOrder,
                        ref sortCounter);

                    if (error is not null)
                        return ApiResponse<CalculateMaterialRequirementResponse>.Fail(error);
                }
            }
            else
            {
                if (!materialTotals.ContainsKey(product.Id))
                {
                    materialTotals[product.Id] = 0m;
                    materialProducts[product.Id] = product;
                    materialOrder.Add(product.Id);
                }
                materialTotals[product.Id] += soItem.Quantity;
            }
        }

        var itemDtos = new List<MaterialRequirementItemDto>(materialOrder.Count);
        for (var i = 0; i < materialOrder.Count; i++)
        {
            var productId = materialOrder[i];
            var product = materialProducts[productId];
            var requiredQty = materialTotals[productId];
            var decimalPlaces = product.Unit?.DecimalPlaces ?? 2;
            var avail = remainingAvailable.GetValueOrDefault(productId, 0m);
            var used = request.UseMaterialStock ? Math.Min(requiredQty, avail) : 0m;
            if (used > 0m)
                remainingAvailable[productId] = avail - used;

            var onOrderFree = request.CountOpenPOs ? remainingIncomingFree.GetValueOrDefault(productId, 0m) : 0m;
            var shortAfterStock = Math.Max(0m, requiredQty - used);
            var usedIncoming = request.CountOpenPOs ? Math.Min(shortAfterStock, onOrderFree) : 0m;
            if (usedIncoming > 0m)
                remainingIncomingFree[productId] = onOrderFree - usedIncoming;

            var rawToBuy = Math.Max(0m, requiredQty - used - usedIncoming);
            var toBuy = RoundUpToDecimalPlaces(rawToBuy, decimalPlaces);

            itemDtos.Add(new MaterialRequirementItemDto(
                Id: Guid.NewGuid(),
                ProductId: product.Id,
                ProductCode: product.ProductCode,
                ProductName: product.Name,
                ItemRole: ClassifyProductRole(product.ProductType),
                UnitId: product.UnitId,
                UnitName: product.Unit?.Name ?? string.Empty,
                UnitShortName: product.Unit?.ShortName ?? string.Empty,
                DecimalPlaces: decimalPlaces,
                RequiredQty: requiredQty,
                RoundedRequiredQty: requiredQty,
                AvailableStockQty: avail,
                ReservedFromStockQty: used,
                OnOrderFreeQty: onOrderFree,
                ToBuyQty: toBuy,
                SortOrder: i));
        }

        var summary = BuildSummary(breakdownNodes, itemDtos);

        return ApiResponse<CalculateMaterialRequirementResponse>.Ok(
            new CalculateMaterialRequirementResponse(
                SalesOrderId: salesOrder.Id,
                SalesOrderNumber: salesOrder.SalesOrderNumber,
                WarehouseId: warehouse.Id,
                WarehouseName: warehouse.Name,
                Summary: summary,
                BreakdownNodes: breakdownNodes,
                Items: itemDtos));
    }

    private static string? ExplodeRecipe(
        ItemRecipe recipe,
        decimal parentToProduce,
        Guid parentNodeId,
        int depth,
        HashSet<Guid> visiting,
        CalculateMaterialRequirementRequest request,
        Dictionary<Guid, ItemRecipe> recipeByProductId,
        Dictionary<Guid, decimal> remainingAvailable,
        List<MaterialRequirementBreakdownNodeDto> breakdownNodes,
        Dictionary<Guid, decimal> materialTotals,
        Dictionary<Guid, Product> materialProducts,
        List<Guid> materialOrder,
        ref int sortCounter)
    {
        const decimal recipeBaseQty = 1m;

        foreach (var recipeItem in recipe.Items.OrderBy(x => x.SortOrder))
        {
            var component = recipeItem.Item;
            var componentQty = (parentToProduce / recipeBaseQty) * (recipeItem.Quantity + recipeItem.Wastage);
            var role = ClassifyProductRole(component.ProductType);

            if (visiting.Contains(component.Id))
                return $"Circular recipe detected involving product '{component.Name}' ({component.ProductCode}).";

            if (role == "SemiFinished")
            {
                var avail = remainingAvailable.GetValueOrDefault(component.Id, 0m);
                var used = request.UseSemiFinishedStock ? Math.Min(componentQty, avail) : 0m;
                if (used > 0m)
                    remainingAvailable[component.Id] = avail - used;

                var subToProduce = Math.Max(0m, componentQty - used);

                recipeByProductId.TryGetValue(component.Id, out var subRecipe);
                if (subToProduce > 0m && subRecipe is null)
                    return $"No active recipe found for product '{component.Name}' ({component.ProductCode}).";

                var childNodeId = Guid.NewGuid();
                breakdownNodes.Add(new MaterialRequirementBreakdownNodeDto(
                    Id: childNodeId,
                    ParentNodeId: parentNodeId,
                    ProductId: component.Id,
                    ProductCode: component.ProductCode,
                    ProductName: component.Name,
                    ItemRole: role,
                    UnitShortName: component.Unit?.ShortName ?? string.Empty,
                    RecipeId: subRecipe?.Id,
                    RecipeCode: subRecipe?.RecipeCode,
                    DemandQty: componentQty,
                    StockUsedQty: used,
                    ToProduceQty: subToProduce,
                    Depth: depth,
                    SortOrder: sortCounter++));

                if (subToProduce > 0m && subRecipe is not null)
                {
                    visiting.Add(component.Id);
                    var error = ExplodeRecipe(
                        subRecipe,
                        subToProduce,
                        childNodeId,
                        depth + 1,
                        visiting,
                        request,
                        recipeByProductId,
                        remainingAvailable,
                        breakdownNodes,
                        materialTotals,
                        materialProducts,
                        materialOrder,
                        ref sortCounter);
                    visiting.Remove(component.Id);

                    if (error is not null)
                        return error;
                }
            }
            else
            {
                if (!materialTotals.ContainsKey(component.Id))
                {
                    materialTotals[component.Id] = 0m;
                    materialProducts[component.Id] = component;
                    materialOrder.Add(component.Id);
                }
                materialTotals[component.Id] += componentQty;
            }
        }

        return null;
    }

    private void ApplyCalculationToEntity(
        MaterialRequirement requirement,
        CalculateMaterialRequirementResponse calc)
    {
        var nodeIdMap = new Dictionary<Guid, Guid>(calc.BreakdownNodes.Count);
        foreach (var node in calc.BreakdownNodes)
            nodeIdMap[node.Id] = Guid.NewGuid();

        foreach (var node in calc.BreakdownNodes)
        {
            _context.MaterialRequirementBreakdownNodes.Add(new MaterialRequirementBreakdownNode
            {
                Id = nodeIdMap[node.Id],
                MaterialRequirementId = requirement.Id,
                ParentNodeId = node.ParentNodeId.HasValue ? nodeIdMap[node.ParentNodeId.Value] : null,
                ProductId = node.ProductId,
                RecipeId = node.RecipeId,
                RecipeCode = node.RecipeCode,
                DemandQty = node.DemandQty,
                StockUsedQty = node.StockUsedQty,
                ToProduceQty = node.ToProduceQty,
                Depth = node.Depth,
                SortOrder = node.SortOrder
            });
        }

        foreach (var item in calc.Items)
        {
            _context.MaterialRequirementItems.Add(new MaterialRequirementItem
            {
                Id = Guid.NewGuid(),
                MaterialRequirementId = requirement.Id,
                ProductId = item.ProductId,
                ItemRole = item.ItemRole,
                RequiredQty = item.RequiredQty,
                RoundedRequiredQty = item.RoundedRequiredQty,
                AvailableStockQty = item.AvailableStockQty,
                ReservedFromStockQty = item.ReservedFromStockQty,
                OnOrderFreeQty = item.OnOrderFreeQty,
                ToBuyQty = item.ToBuyQty,
                SortOrder = item.SortOrder
            });
        }
    }

    private static bool HasCalculationChanged(
        MaterialRequirement draft,
        CalculateMaterialRequirementResponse latest)
    {
        var draftItems = draft.Items.OrderBy(i => i.SortOrder).ToList();
        var latestItems = latest.Items.OrderBy(i => i.SortOrder).ToList();

        if (draftItems.Count != latestItems.Count)
            return true;

        for (var i = 0; i < draftItems.Count; i++)
        {
            var a = draftItems[i];
            var b = latestItems[i];
            if (a.ProductId != b.ProductId ||
                a.RequiredQty != b.RequiredQty ||
                a.RoundedRequiredQty != b.RoundedRequiredQty ||
                a.AvailableStockQty != b.AvailableStockQty ||
                a.ReservedFromStockQty != b.ReservedFromStockQty ||
                a.OnOrderFreeQty != b.OnOrderFreeQty ||
                a.ToBuyQty != b.ToBuyQty)
            {
                return true;
            }
        }

        var draftNodes = draft.BreakdownNodes.OrderBy(n => n.SortOrder).ToList();
        var latestNodes = latest.BreakdownNodes.OrderBy(n => n.SortOrder).ToList();

        if (draftNodes.Count != latestNodes.Count)
            return true;

        for (var i = 0; i < draftNodes.Count; i++)
        {
            var a = draftNodes[i];
            var b = latestNodes[i];
            if (a.ProductId != b.ProductId ||
                a.RecipeId != b.RecipeId ||
                a.DemandQty != b.DemandQty ||
                a.StockUsedQty != b.StockUsedQty ||
                a.ToProduceQty != b.ToProduceQty)
            {
                return true;
            }
        }

        return false;
    }

    private async Task<MaterialRequirementResponse?> BuildResponseAsync(Guid id)
    {
        var mr = await _context.MaterialRequirements
            .AsNoTracking()
            .Include(x => x.SalesOrder)
                .ThenInclude(so => so.Customer)
            .Include(x => x.Warehouse)
            .Include(x => x.Items)
                .ThenInclude(i => i.Product)
                    .ThenInclude(p => p.Unit)
            .Include(x => x.Items)
                .ThenInclude(i => i.Product)
                    .ThenInclude(p => p.ProductType)
            .Include(x => x.BreakdownNodes)
                .ThenInclude(n => n.Product)
                    .ThenInclude(p => p.Unit)
            .Include(x => x.BreakdownNodes)
                .ThenInclude(n => n.Product)
                    .ThenInclude(p => p.ProductType)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (mr is null)
            return null;

        var nodes = mr.BreakdownNodes
            .OrderBy(n => n.SortOrder)
            .Select(n => new MaterialRequirementBreakdownNodeDto(
                n.Id,
                n.ParentNodeId,
                n.ProductId,
                n.Product.ProductCode,
                n.Product.Name,
                ClassifyProductRole(n.Product.ProductType),
                n.Product.Unit?.ShortName ?? string.Empty,
                n.RecipeId,
                n.RecipeCode,
                n.DemandQty,
                n.StockUsedQty,
                n.ToProduceQty,
                n.Depth,
                n.SortOrder))
            .ToList();

        var items = mr.Items
            .OrderBy(i => i.SortOrder)
            .Select(i => new MaterialRequirementItemDto(
                i.Id,
                i.ProductId,
                i.Product.ProductCode,
                i.Product.Name,
                i.ItemRole,
                i.Product.UnitId,
                i.Product.Unit?.Name ?? string.Empty,
                i.Product.Unit?.ShortName ?? string.Empty,
                i.Product.Unit?.DecimalPlaces ?? 2,
                i.RequiredQty,
                i.RoundedRequiredQty,
                i.AvailableStockQty,
                i.ReservedFromStockQty,
                i.OnOrderFreeQty,
                i.ToBuyQty,
                i.SortOrder))
            .ToList();

        var summary = BuildSummary(nodes, items);

        return new MaterialRequirementResponse(
            mr.Id,
            mr.RequirementNumber,
            mr.RequirementDate,
            mr.Reference,
            mr.Status,
            mr.SalesOrderId,
            mr.SalesOrder.SalesOrderNumber,
            mr.SalesOrder.Customer.CompanyName,
            mr.WarehouseId,
            mr.Warehouse.Name,
            mr.UseFinishedStock,
            mr.UseSemiFinishedStock,
            mr.UseMaterialStock,
            mr.CountOpenPOs,
            summary,
            nodes,
            items,
            mr.CreatedAt,
            mr.CreatedBy,
            mr.UpdatedAt,
            mr.UpdatedBy);
    }

    private static MaterialRequirementSummaryDto BuildSummary(
        List<MaterialRequirementBreakdownNodeDto> nodes,
        List<MaterialRequirementItemDto> items)
    {
        var rootNodes = nodes.Where(n => n.Depth == 0).ToList();
        return new MaterialRequirementSummaryDto(
            TotalOrderedQty: rootNodes.Sum(n => n.DemandQty),
            ReadyInStockQty: rootNodes.Sum(n => n.StockUsedQty),
            ToProduceQty: rootNodes.Sum(n => n.ToProduceQty),
            TotalMaterialsCount: items.Count,
            MaterialsShortCount: items.Count(i => i.ToBuyQty > 0m));
    }

    private static string ClassifyProductRole(ProductType? productType)
    {
        if (productType is null)
            return "Unknown";

        var code = productType.Code?.Trim().ToUpperInvariant();
        if (code == "FIN") return "Finished";
        if (code == "SEMI") return "SemiFinished";
        if (code == "RAW") return "RawMaterial";
        if (code == "PACK") return "PackingMaterial";

        var name = productType.Name?.Trim().ToUpperInvariant() ?? string.Empty;
        if (name.Contains("FINISHED GOODS")) return "Finished";
        if (name.Contains("SEMI FINISHED") || name.Contains("SEMI-FINISHED")) return "SemiFinished";
        if (name.Contains("RAW")) return "RawMaterial";
        if (name.Contains("PACK")) return "PackingMaterial";

        return "Unknown";
    }

    private static decimal RoundUpToDecimalPlaces(decimal value, int decimalPlaces)
    {
        if (value <= 0m)
            return 0m;

        var clamped = Math.Clamp(decimalPlaces, 0, 15);
        if (clamped == 0)
            return Math.Ceiling(value);

        decimal factor = 1m;
        for (var i = 0; i < clamped; i++)
            factor *= 10m;

        return Math.Ceiling(value * factor) / factor;
    }
}
