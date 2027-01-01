using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Common.Interfaces;
using NextGenBytes.ERP.Application.Purchases.DTOs;
using NextGenBytes.ERP.Application.Purchases.Interfaces;
using NextGenBytes.ERP.Domain.Inventory;
using NextGenBytes.ERP.Domain.Production;
using NextGenBytes.ERP.Domain.Purchases;
using NextGenBytes.ERP.Infrastructure.Persistence;
using InvEntity = NextGenBytes.ERP.Domain.Inventory.Inventory;

namespace NextGenBytes.ERP.Infrastructure.Purchases.Services;

public sealed class PurchaseOrderService : IPurchaseOrderService
{
    private const string PoCodePrefix = "PO-";
    private const string GrnCodePrefix = "GRN-";
    private const string MrReservationRefType = "MaterialRequirement";

    private readonly AppDbContext _context;
    private readonly ISequenceService _sequenceService;

    public PurchaseOrderService(AppDbContext context, ISequenceService sequenceService)
    {
        _context = context;
        _sequenceService = sequenceService;
    }

    public async Task<ApiResponse<PagedResponse<PurchaseOrderListDto>>> GetAllAsync(
        int page, int pageSize, string? search, string? status, Guid? vendorId)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _context.PurchaseOrders
            .AsNoTracking()
            .Include(x => x.Vendor)
            .Include(x => x.Warehouse)
            .Include(x => x.Items)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                x.PurchaseOrderNumber.Contains(term) ||
                x.Vendor.CompanyName.Contains(term) ||
                (x.Reference != null && x.Reference.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status.Trim());

        if (vendorId.HasValue)
            query = query.Where(x => x.VendorId == vendorId.Value);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt)
            .ThenByDescending(x => x.PurchaseOrderNumber)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new PurchaseOrderListDto(
                x.Id,
                x.PurchaseOrderNumber,
                x.OrderDate,
                x.ExpectedDeliveryDate,
                x.VendorId,
                x.Vendor.VendorCode,
                x.Vendor.CompanyName,
                x.WarehouseId,
                x.Warehouse.Name,
                x.Status,
                x.Items.Count,
                x.TotalAmount,
                x.UpdatedAt ?? x.CreatedAt,
                x.IsShortClosed))
            .ToListAsync();

        return ApiResponse<PagedResponse<PurchaseOrderListDto>>.Ok(
            new PagedResponse<PurchaseOrderListDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            });
    }

    public async Task<ApiResponse<PurchaseOrderResponse>> GetByIdAsync(Guid id)
    {
        var response = await BuildResponseAsync(id);
        if (response is null)
            return ApiResponse<PurchaseOrderResponse>.Fail($"Purchase order with ID '{id}' not found.");

        return ApiResponse<PurchaseOrderResponse>.Ok(response);
    }

    public async Task<ApiResponse<string>> GetNextOrderNumberAsync()
    {
        var next = await _sequenceService.PeekNextSequenceAsync("PurchaseOrder", "DEFAULT");
        return ApiResponse<string>.Ok($"{PoCodePrefix}{next:D6}");
    }

    public async Task<ApiResponse<List<BomOptionDto>>> GetBomOptionsAsync(Guid? warehouseId)
    {
        var mrQuery = _context.MaterialRequirements
            .AsNoTracking()
            .Include(x => x.SalesOrder)
                .ThenInclude(so => so.Customer)
            .Include(x => x.Warehouse)
            .Include(x => x.Items)
            .Where(x => x.Status == "Confirmed");

        if (warehouseId.HasValue)
            mrQuery = mrQuery.Where(x => x.WarehouseId == warehouseId.Value);

        var mrs = await mrQuery
            .OrderByDescending(x => x.RequirementDate)
            .ThenByDescending(x => x.RequirementNumber)
            .ToListAsync();

        var mrItemIds = mrs.SelectMany(m => m.Items).Where(i => i.ToBuyQty > 0m).Select(i => i.Id).ToList();
        var orderedByMrItem = await GetOrderedByMrItemAsync(mrItemIds, excludePurchaseOrderId: null);

        var options = new List<BomOptionDto>();
        foreach (var mr in mrs)
        {
            var buyItems = mr.Items.Where(i => i.ToBuyQty > 0m).ToList();
            if (buyItems.Count == 0)
                continue;

            var pendingCount = buyItems.Count(i => i.ToBuyQty - orderedByMrItem.GetValueOrDefault(i.Id, 0m) > 0m);
            options.Add(new BomOptionDto(
                MaterialRequirementId: mr.Id,
                RequirementNumber: mr.RequirementNumber,
                RequirementDate: mr.RequirementDate,
                SalesOrderNumber: mr.SalesOrder.SalesOrderNumber,
                CustomerName: mr.SalesOrder.Customer.CompanyName,
                WarehouseId: mr.WarehouseId,
                WarehouseName: mr.Warehouse.Name,
                Status: mr.Status,
                PendingItemCount: pendingCount));
        }

        return ApiResponse<List<BomOptionDto>>.Ok(options);
    }

    public async Task<ApiResponse<List<BomItemDto>>> GetBomItemsAsync(
        Guid materialRequirementId,
        Guid? excludePurchaseOrderId = null)
    {
        var mr = await _context.MaterialRequirements
            .AsNoTracking()
            .Include(x => x.Items)
                .ThenInclude(i => i.Product)
                    .ThenInclude(p => p.Unit)
            .FirstOrDefaultAsync(x => x.Id == materialRequirementId);

        if (mr is null)
            return ApiResponse<List<BomItemDto>>.Fail("Bill of material (Material requirement) not found.");

        if (mr.Status != "Confirmed")
            return ApiResponse<List<BomItemDto>>.Fail("Only Confirmed bills of material can be added to a purchase order.");

        var mrItemIds = mr.Items.Select(i => i.Id).ToList();
        var orderedByMrItem = await GetOrderedByMrItemAsync(mrItemIds, excludePurchaseOrderId);

        var result = mr.Items
            .Where(i => i.ToBuyQty > 0m)
            .OrderBy(i => i.SortOrder)
            .Select(i =>
            {
                var alreadyOnPo = orderedByMrItem.GetValueOrDefault(i.Id, 0m);
                var pending = Math.Max(0m, i.ToBuyQty - alreadyOnPo);
                return new BomItemDto(
                    MaterialRequirementItemId: i.Id,
                    MaterialRequirementId: mr.Id,
                    RequirementNumber: mr.RequirementNumber,
                    ProductId: i.ProductId,
                    ProductCode: i.Product.ProductCode,
                    ProductName: i.Product.Name,
                    DefaultDescription: i.Product.Name,
                    UnitName: i.Product.Unit?.Name ?? string.Empty,
                    UnitShortName: i.Product.Unit?.ShortName ?? string.Empty,
                    DecimalPlaces: i.Product.Unit?.DecimalPlaces ?? 2,
                    ToBuyQty: i.ToBuyQty,
                    AlreadyOnPoQty: alreadyOnPo,
                    PendingQty: pending,
                    IsFullyOrdered: pending <= 0m);
            })
            .ToList();

        return ApiResponse<List<BomItemDto>>.Ok(result);
    }

    public async Task<ApiResponse<PurchaseOrderResponse>> CreateDraftAsync(
        SavePurchaseOrderRequest request,
        string createdBy)
    {
        await using var tx = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            var validation = await ValidateOrderRequestAsync(request, excludePurchaseOrderId: null);
            if (validation.Error is not null)
                return ApiResponse<PurchaseOrderResponse>.Fail(validation.Error);

            var nextNum = await _sequenceService.GetNextSequenceAsync("PurchaseOrder", "DEFAULT");
            var poNumber = $"{PoCodePrefix}{nextNum:D6}";
            var now = DateTime.UtcNow;

            var po = new PurchaseOrder
            {
                Id = Guid.NewGuid(),
                PurchaseOrderNumber = poNumber,
                VendorId = request.VendorId,
                VendorAddress = string.IsNullOrWhiteSpace(request.VendorAddress)
                    ? validation.VendorAddress
                    : request.VendorAddress.Trim(),
                WarehouseId = request.WarehouseId,
                OrderDate = request.OrderDate,
                ExpectedDeliveryDate = request.ExpectedDeliveryDate,
                PaymentTerms = string.IsNullOrWhiteSpace(request.PaymentTerms) ? null : request.PaymentTerms.Trim(),
                Reference = string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim(),
                Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim(),
                Status = "Draft",
                CreatedAt = now,
                CreatedBy = createdBy
            };

            decimal totalAmount = 0m;
            for (var i = 0; i < request.Items.Count; i++)
            {
                var reqItem = request.Items[i];
                var productName = validation.ProductNames[reqItem.ProductId];
                var lineAmount = Math.Round(reqItem.OrderedQuantity * reqItem.UnitPrice, 4, MidpointRounding.AwayFromZero);
                totalAmount += lineAmount;

                po.Items.Add(new PurchaseOrderItem
                {
                    Id = Guid.NewGuid(),
                    PurchaseOrderId = po.Id,
                    ProductId = reqItem.ProductId,
                    MaterialRequirementItemId = reqItem.MaterialRequirementItemId,
                    DeliveryDate = reqItem.DeliveryDate ?? request.ExpectedDeliveryDate,
                    Description = string.IsNullOrWhiteSpace(reqItem.Description)
                        ? productName
                        : reqItem.Description.Trim(),
                    OrderedQuantity = reqItem.OrderedQuantity,
                    ReceivedQuantity = 0m,
                    UnitPrice = reqItem.UnitPrice,
                    LineAmount = lineAmount,
                    SortOrder = i
                });
            }

            po.TotalAmount = totalAmount;
            if (!_context.Database.IsRelational())
                po.RowVersion = Guid.NewGuid().ToByteArray();
            _context.PurchaseOrders.Add(po);
            await _context.SaveChangesAsync();

            if (tx is not null)
                await tx.CommitAsync();

            var response = await BuildResponseAsync(po.Id);
            return ApiResponse<PurchaseOrderResponse>.Ok(response!, $"Purchase order {poNumber} saved as Draft.");
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync();
            return ApiResponse<PurchaseOrderResponse>.Fail(
                "One or more BOM items were ordered concurrently by another user. Please refresh and try again.");
        }
    }

    public async Task<ApiResponse<PurchaseOrderResponse>> UpdateDraftAsync(
        Guid id,
        SavePurchaseOrderRequest request,
        string updatedBy)
    {
        await using var tx = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            var po = await _context.PurchaseOrders
                .Include(x => x.Items)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (po is null)
                return ApiResponse<PurchaseOrderResponse>.Fail($"Purchase order with ID '{id}' not found.");

            if (po.Status != "Draft")
                return ApiResponse<PurchaseOrderResponse>.Fail("Only Draft purchase orders can be updated.");

            var validation = await ValidateOrderRequestAsync(request, excludePurchaseOrderId: id);
            if (validation.Error is not null)
                return ApiResponse<PurchaseOrderResponse>.Fail(validation.Error);

            foreach (var existing in po.Items.ToList())
                _context.Entry(existing).State = EntityState.Deleted;

            var now = DateTime.UtcNow;
            po.VendorId = request.VendorId;
            po.VendorAddress = string.IsNullOrWhiteSpace(request.VendorAddress)
                ? validation.VendorAddress
                : request.VendorAddress.Trim();
            po.WarehouseId = request.WarehouseId;
            po.OrderDate = request.OrderDate;
            po.ExpectedDeliveryDate = request.ExpectedDeliveryDate;
            po.PaymentTerms = string.IsNullOrWhiteSpace(request.PaymentTerms) ? null : request.PaymentTerms.Trim();
            po.Reference = string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim();
            po.Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();
            po.UpdatedAt = now;
            po.UpdatedBy = updatedBy;

            decimal totalAmount = 0m;
            for (var i = 0; i < request.Items.Count; i++)
            {
                var reqItem = request.Items[i];
                var productName = validation.ProductNames[reqItem.ProductId];
                var lineAmount = Math.Round(reqItem.OrderedQuantity * reqItem.UnitPrice, 4, MidpointRounding.AwayFromZero);
                totalAmount += lineAmount;

                _context.PurchaseOrderItems.Add(new PurchaseOrderItem
                {
                    Id = Guid.NewGuid(),
                    PurchaseOrderId = po.Id,
                    ProductId = reqItem.ProductId,
                    MaterialRequirementItemId = reqItem.MaterialRequirementItemId,
                    DeliveryDate = reqItem.DeliveryDate ?? request.ExpectedDeliveryDate,
                    Description = string.IsNullOrWhiteSpace(reqItem.Description)
                        ? productName
                        : reqItem.Description.Trim(),
                    OrderedQuantity = reqItem.OrderedQuantity,
                    ReceivedQuantity = 0m,
                    UnitPrice = reqItem.UnitPrice,
                    LineAmount = lineAmount,
                    SortOrder = i
                });
            }

            po.TotalAmount = totalAmount;
            await _context.SaveChangesAsync();

            if (tx is not null)
                await tx.CommitAsync();

            var response = await BuildResponseAsync(po.Id);
            return ApiResponse<PurchaseOrderResponse>.Ok(response!, "Purchase order draft updated.");
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync();
            return ApiResponse<PurchaseOrderResponse>.Fail(
                "Purchase order or BOM items were modified concurrently. Please refresh and try again.");
        }
    }

    public async Task<ApiResponse<PurchaseOrderResponse>> ApproveAsync(Guid id, string approvedBy)
    {
        await using var tx = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            var po = await _context.PurchaseOrders
                .Include(x => x.Items)
                    .ThenInclude(i => i.MaterialRequirementItem)
                        .ThenInclude(mri => mri!.MaterialRequirement)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (po is null)
                return ApiResponse<PurchaseOrderResponse>.Fail($"Purchase order with ID '{id}' not found.");

            if (po.Status != "Draft")
                return ApiResponse<PurchaseOrderResponse>.Fail("Only Draft purchase orders can be approved.");

            if (po.Items.Count == 0)
                return ApiResponse<PurchaseOrderResponse>.Fail("Purchase order must have at least one item before approval.");

            var now = DateTime.UtcNow;
            var linkedMrItemIds = po.Items
                .Where(i => i.MaterialRequirementItemId.HasValue)
                .Select(i => i.MaterialRequirementItemId!.Value)
                .Distinct()
                .ToList();

            var existingClaimsByMrItem = linkedMrItemIds.Count == 0
                ? new Dictionary<Guid, decimal>()
                : await _context.PurchaseOrderClaims
                    .AsNoTracking()
                    .Where(c => linkedMrItemIds.Contains(c.MaterialRequirementItemId) && c.Status != "Cancelled")
                    .GroupBy(c => c.MaterialRequirementItemId)
                    .Select(g => new { MrItemId = g.Key, Claimed = g.Sum(c => c.ClaimedQuantity) })
                    .ToDictionaryAsync(x => x.MrItemId, x => x.Claimed);

            foreach (var item in po.Items.OrderBy(i => i.SortOrder))
            {
                if (!item.MaterialRequirementItemId.HasValue || item.MaterialRequirementItem is null)
                    continue;

                var mrItem = item.MaterialRequirementItem;
                if (mrItem.MaterialRequirement.Status != "Confirmed")
                {
                    return ApiResponse<PurchaseOrderResponse>.Fail(
                        $"Linked Bill of Material '{mrItem.MaterialRequirement.RequirementNumber}' is no longer Confirmed.");
                }

                var mrNeed = Math.Max(0m, mrItem.RequiredQty - mrItem.ReservedFromStockQty);
                var alreadyClaimed = existingClaimsByMrItem.GetValueOrDefault(mrItem.Id, 0m);
                var remainingNeed = Math.Max(0m, mrNeed - alreadyClaimed);
                var claimQty = Math.Min(item.OrderedQuantity, remainingNeed);

                if (claimQty > 0m)
                {
                    _context.PurchaseOrderClaims.Add(new PurchaseOrderClaim
                    {
                        Id = Guid.NewGuid(),
                        PurchaseOrderItemId = item.Id,
                        MaterialRequirementId = mrItem.MaterialRequirementId,
                        MaterialRequirementItemId = mrItem.Id,
                        ClaimedQuantity = claimQty,
                        ConvertedToReservationQty = 0m,
                        Status = "Active",
                        CreatedAt = now,
                        CreatedBy = approvedBy
                    });

                    existingClaimsByMrItem[mrItem.Id] = alreadyClaimed + claimQty;
                }
            }

            po.Status = "Approved";
            po.UpdatedAt = now;
            po.UpdatedBy = approvedBy;
            if (!_context.Database.IsRelational())
                po.RowVersion = Guid.NewGuid().ToByteArray();

            await _context.SaveChangesAsync();
            if (tx is not null)
                await tx.CommitAsync();

            var response = await BuildResponseAsync(po.Id);
            return ApiResponse<PurchaseOrderResponse>.Ok(response!, $"Purchase order {po.PurchaseOrderNumber} approved.");
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync();
            return ApiResponse<PurchaseOrderResponse>.Fail(
                "Purchase order was modified concurrently. Please refresh and try again.");
        }
    }

    public async Task<ApiResponse<PurchaseOrderResponse>> ReceiveAsync(
        Guid id,
        ReceivePurchaseOrderRequest request,
        string receivedBy)
    {
        if (request.Items is null || request.Items.Count == 0)
            return ApiResponse<PurchaseOrderResponse>.Fail("At least one item quantity must be specified to receive.");

        await using var tx = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            var po = await _context.PurchaseOrders
                .Include(x => x.Items)
                    .ThenInclude(i => i.Product)
                .Include(x => x.Items)
                    .ThenInclude(i => i.Claims)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (po is null)
                return ApiResponse<PurchaseOrderResponse>.Fail($"Purchase order with ID '{id}' not found.");

            if (po.Status is not ("Approved" or "PartiallyReceived"))
                return ApiResponse<PurchaseOrderResponse>.Fail("Only Approved or Partially Received purchase orders can receive goods.");

            var seenItemIds = new HashSet<Guid>();
            var poItemMap = po.Items.ToDictionary(i => i.Id);
            var receiveLines = new List<(PurchaseOrderItem PoItem, decimal Qty)>();

            foreach (var reqItem in request.Items)
            {
                if (!seenItemIds.Add(reqItem.PurchaseOrderItemId))
                    return ApiResponse<PurchaseOrderResponse>.Fail("Duplicate purchase order line in receipt request.");

                if (!poItemMap.TryGetValue(reqItem.PurchaseOrderItemId, out var poItem))
                    return ApiResponse<PurchaseOrderResponse>.Fail($"Purchase order item '{reqItem.PurchaseOrderItemId}' not found on this order.");

                if (reqItem.ReceiveQuantity <= 0m)
                    return ApiResponse<PurchaseOrderResponse>.Fail($"Receive quantity must be greater than 0 for '{poItem.Product.Name}'.");

                var pendingToReceive = poItem.OrderedQuantity - poItem.ReceivedQuantity;
                if (reqItem.ReceiveQuantity > pendingToReceive)
                    return ApiResponse<PurchaseOrderResponse>.Fail(
                        $"Cannot receive {reqItem.ReceiveQuantity} for '{poItem.Product.Name}' because only {pendingToReceive} is pending.");

                receiveLines.Add((poItem, reqItem.ReceiveQuantity));
            }

            var now = DateTime.UtcNow;
            var nextGrn = await _sequenceService.GetNextSequenceAsync("GoodsReceipt", "DEFAULT");
            var receiptNumber = $"{GrnCodePrefix}{nextGrn:D6}";

            var receipt = new GoodsReceipt
            {
                Id = Guid.NewGuid(),
                ReceiptNumber = receiptNumber,
                PurchaseOrderId = po.Id,
                VendorId = po.VendorId,
                VendorAddress = po.VendorAddress,
                WarehouseId = po.WarehouseId,
                ReceiptDate = request.ReceiptDate,
                DcNumber = "DIRECT",
                Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim(),
                Status = "Received",
                CreatedAt = now,
                CreatedBy = receivedBy,
                RowVersion = _context.Database.IsRelational() ? [] : Guid.NewGuid().ToByteArray()
            };
            _context.GoodsReceipts.Add(receipt);

            var productIds = receiveLines.Select(x => x.PoItem.ProductId).Distinct().ToList();
            var inventories = await _context.Inventories
                .Where(inv => inv.WarehouseId == po.WarehouseId && productIds.Contains(inv.ProductId))
                .ToDictionaryAsync(inv => inv.ProductId);

            var claimingMrIds = receiveLines
                .SelectMany(x => x.PoItem.Claims)
                .Where(c => c.Status == "Active")
                .Select(c => c.MaterialRequirementId)
                .Distinct()
                .ToList();

            var activeReservations = claimingMrIds.Count == 0
                ? new Dictionary<(Guid ProductId, Guid ReferenceId), StockReservation>()
                : await _context.StockReservations
                    .Where(r =>
                        r.WarehouseId == po.WarehouseId &&
                        r.ReferenceType == MrReservationRefType &&
                        claimingMrIds.Contains(r.ReferenceId) &&
                        productIds.Contains(r.ProductId) &&
                        r.Status == "Active")
                    .ToDictionaryAsync(r => (r.ProductId, r.ReferenceId));

            for (var lineIdx = 0; lineIdx < receiveLines.Count; lineIdx++)
            {
                var (poItem, receiveQty) = receiveLines[lineIdx];
                poItem.ReceivedQuantity += receiveQty;

                if (!inventories.TryGetValue(poItem.ProductId, out var inv))
                {
                    inv = new InvEntity
                    {
                        Id = Guid.NewGuid(),
                        ProductId = poItem.ProductId,
                        WarehouseId = po.WarehouseId,
                        QuantityOnHand = 0m,
                        ReservedQuantity = 0m,
                        AverageCost = poItem.UnitPrice,
                        UpdatedAt = now
                    };
                    _context.Inventories.Add(inv);
                    inventories[poItem.ProductId] = inv;
                }

                var prevQty = inv.QuantityOnHand;
                var prevAvgCost = inv.AverageCost;
                var grnItem = new GoodsReceiptItem
                {
                    Id = Guid.NewGuid(),
                    GoodsReceiptId = receipt.Id,
                    PurchaseOrderItemId = poItem.Id,
                    ProductId = poItem.ProductId,
                    Description = poItem.Description ?? poItem.Product.Name,
                    SortOrder = lineIdx,
                    ReceivedQuantity = receiveQty,
                    UnitPrice = poItem.UnitPrice,
                    PreviousQuantityOnHand = prevQty,
                    PreviousAverageCost = prevAvgCost
                };
                _context.GoodsReceiptItems.Add(grnItem);

                var newOnHand = inv.QuantityOnHand + receiveQty;
                if (newOnHand > 0m)
                {
                    inv.AverageCost = Math.Round(
                        ((inv.QuantityOnHand * inv.AverageCost) + (receiveQty * poItem.UnitPrice)) / newOnHand,
                        4,
                        MidpointRounding.AwayFromZero);
                }
                inv.QuantityOnHand = newOnHand;
                inv.UpdatedAt = now;

                _context.InventoryTransactions.Add(new InventoryTransaction
                {
                    Id = Guid.NewGuid(),
                    ProductId = poItem.ProductId,
                    WarehouseId = po.WarehouseId,
                    TransactionType = "PurchaseReceipt",
                    ReferenceType = "GoodsReceipt",
                    ReferenceId = receipt.Id,
                    Quantity = receiveQty,
                    UnitCost = poItem.UnitPrice,
                    TransactionDate = request.ReceiptDate,
                    Remarks = $"Received via {receiptNumber} ({po.PurchaseOrderNumber})",
                    CreatedAt = now,
                    CreatedBy = receivedBy
                });

                // Convert active PurchaseOrderClaims into StockReservations (FIFO)
                var remainingToConvert = receiveQty;
                foreach (var claim in poItem.Claims
                    .Where(c => c.Status == "Active")
                    .OrderBy(c => c.CreatedAt))
                {
                    if (remainingToConvert <= 0m)
                        break;

                    var claimRemaining = claim.ClaimedQuantity - claim.ConvertedToReservationQty;
                    if (claimRemaining <= 0m)
                    {
                        claim.Status = "Fulfilled";
                        claim.UpdatedAt = now;
                        claim.UpdatedBy = receivedBy;
                        continue;
                    }

                    var convertQty = Math.Min(remainingToConvert, claimRemaining);
                    claim.ConvertedToReservationQty += convertQty;
                    claim.UpdatedAt = now;
                    claim.UpdatedBy = receivedBy;
                    if (claim.ConvertedToReservationQty >= claim.ClaimedQuantity)
                        claim.Status = "Fulfilled";

                    inv.ReservedQuantity += convertQty;

                    var resKey = (poItem.ProductId, claim.MaterialRequirementId);
                    if (!activeReservations.TryGetValue(resKey, out var existingRes))
                    {
                        existingRes = new StockReservation
                        {
                            Id = Guid.NewGuid(),
                            ProductId = poItem.ProductId,
                            WarehouseId = po.WarehouseId,
                            ReferenceType = MrReservationRefType,
                            ReferenceId = claim.MaterialRequirementId,
                            ReservedQuantity = 0m,
                            Status = "Active",
                            CreatedAt = now,
                            CreatedBy = receivedBy
                        };
                        _context.StockReservations.Add(existingRes);
                        activeReservations[resKey] = existingRes;
                    }

                    existingRes.ReservedQuantity += convertQty;

                    _context.GoodsReceiptClaimAllocations.Add(new GoodsReceiptClaimAllocation
                    {
                        Id = Guid.NewGuid(),
                        GoodsReceiptItemId = grnItem.Id,
                        PurchaseOrderClaimId = claim.Id,
                        StockReservationId = existingRes.Id,
                        Quantity = convertQty
                    });

                    remainingToConvert -= convertQty;
                }
            }

            po.Status = po.Items.All(i => i.ReceivedQuantity >= i.OrderedQuantity)
                ? "Closed"
                : "PartiallyReceived";
            po.UpdatedAt = now;
            po.UpdatedBy = receivedBy;

            await _context.SaveChangesAsync();
            if (tx is not null)
                await tx.CommitAsync();

            var response = await BuildResponseAsync(po.Id);
            return ApiResponse<PurchaseOrderResponse>.Ok(
                response!,
                $"Goods receipt {receiptNumber} recorded for {po.PurchaseOrderNumber}.");
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync();
            return ApiResponse<PurchaseOrderResponse>.Fail(
                "Inventory or purchase order was modified concurrently. Please refresh and try again.");
        }
    }

    public async Task<ApiResponse<PurchaseOrderResponse>> ShortCloseAsync(
        Guid id,
        ShortClosePurchaseOrderRequest request,
        string shortClosedBy)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            return ApiResponse<PurchaseOrderResponse>.Fail("A reason is required to short-close a purchase order.");

        await using var tx = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            var po = await _context.PurchaseOrders
                .Include(x => x.Items)
                    .ThenInclude(i => i.Claims)
                        .ThenInclude(c => c.MaterialRequirementItem)
                            .ThenInclude(mri => mri.MaterialRequirement)
                .Include(x => x.Items)
                    .ThenInclude(i => i.Claims)
                        .ThenInclude(c => c.MaterialRequirementItem)
                            .ThenInclude(mri => mri.Product)
                                .ThenInclude(p => p.Unit)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (po is null)
                return ApiResponse<PurchaseOrderResponse>.Fail($"Purchase order with ID '{id}' not found.");

            if (po.IsShortClosed)
                return ApiResponse<PurchaseOrderResponse>.Fail($"Purchase order {po.PurchaseOrderNumber} is already short-closed.");

            if (po.Status is not ("Approved" or "PartiallyReceived"))
                return ApiResponse<PurchaseOrderResponse>.Fail("Only Approved or Partially Received purchase orders can be short-closed.");

            var now = DateTime.UtcNow;
            var reason = request.Reason.Trim();

            foreach (var item in po.Items)
            {
                foreach (var claim in item.Claims.Where(c => c.Status == "Active"))
                {
                    var unreleased = Math.Max(0m, claim.ClaimedQuantity - claim.ConvertedToReservationQty);
                    claim.ClaimedQuantity = claim.ConvertedToReservationQty;
                    claim.Status = claim.ConvertedToReservationQty > 0m ? "Fulfilled" : "Cancelled";
                    claim.UpdatedAt = now;
                    claim.UpdatedBy = shortClosedBy;

                    if (unreleased > 0m && claim.MaterialRequirementItem is { MaterialRequirement.Status: "Confirmed" } mrItem)
                    {
                        var onOrderReduction = Math.Min(mrItem.OnOrderFreeQty, unreleased);
                        if (onOrderReduction > 0m)
                        {
                            mrItem.OnOrderFreeQty -= onOrderReduction;
                            var shortage = Math.Max(0m, mrItem.RequiredQty - mrItem.ReservedFromStockQty - mrItem.OnOrderFreeQty);
                            var decimals = mrItem.Product?.Unit?.DecimalPlaces ?? 2;
                            mrItem.ToBuyQty = CeilingToDecimals(shortage, decimals);
                        }
                    }
                }
            }

            var oldStatus = po.Status;
            po.Status = "Closed";
            po.IsShortClosed = true;
            po.ShortCloseReason = reason;
            po.ShortClosedAt = now;
            po.ShortClosedBy = shortClosedBy;
            po.UpdatedAt = now;
            po.UpdatedBy = shortClosedBy;

            if (!_context.Database.IsRelational())
                po.RowVersion = Guid.NewGuid().ToByteArray();

            _context.AuditLogs.Add(new NextGenBytes.ERP.Domain.Audit.AuditLog
            {
                Id = Guid.NewGuid(),
                UserId = shortClosedBy.Length > 256 ? shortClosedBy[..256] : shortClosedBy,
                Entity = "PurchaseOrder",
                EntityId = po.Id,
                Action = "ShortClosed",
                OldValues = System.Text.Json.JsonSerializer.Serialize(new { Status = oldStatus, IsShortClosed = false }),
                NewValues = System.Text.Json.JsonSerializer.Serialize(new { Status = po.Status, po.IsShortClosed, po.ShortCloseReason }),
                CreatedAt = now
            });

            await _context.SaveChangesAsync();
            if (tx is not null)
                await tx.CommitAsync();

            var response = await BuildResponseAsync(po.Id);
            return ApiResponse<PurchaseOrderResponse>.Ok(response!, $"Purchase order {po.PurchaseOrderNumber} short-closed.");
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync();
            return ApiResponse<PurchaseOrderResponse>.Fail(
                "Purchase order was modified concurrently. Please refresh and try again.");
        }
    }

    private static decimal CeilingToDecimals(decimal value, int decimalPlaces)
    {
        if (value <= 0m) return 0m;
        var places = Math.Clamp(decimalPlaces, 0, 15);
        decimal factor = 1m;
        for (int i = 0; i < places; i++) factor *= 10m;
        return Math.Ceiling(value * factor) / factor;
    }

    public async Task<ApiResponse<PurchaseOrderResponse>> CancelAsync(Guid id, string cancelledBy)
    {
        await using var tx = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        var po = await _context.PurchaseOrders
            .Include(x => x.Items)
                .ThenInclude(i => i.Claims)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (po is null)
            return ApiResponse<PurchaseOrderResponse>.Fail($"Purchase order with ID '{id}' not found.");

        if (po.Status is not ("Draft" or "Approved"))
            return ApiResponse<PurchaseOrderResponse>.Fail("Only Draft or Approved purchase orders without receipts can be cancelled.");

        if (po.Items.Any(i => i.ReceivedQuantity > 0m))
            return ApiResponse<PurchaseOrderResponse>.Fail("Cannot cancel a purchase order that already has received goods.");

        var now = DateTime.UtcNow;
        foreach (var item in po.Items)
        {
            foreach (var claim in item.Claims.Where(c => c.Status == "Active"))
            {
                claim.Status = "Cancelled";
                claim.UpdatedAt = now;
                claim.UpdatedBy = cancelledBy;
            }
        }

        po.Status = "Cancelled";
        po.UpdatedAt = now;
        po.UpdatedBy = cancelledBy;

        await _context.SaveChangesAsync();
        if (tx is not null)
            await tx.CommitAsync();

        var response = await BuildResponseAsync(po.Id);
        return ApiResponse<PurchaseOrderResponse>.Ok(response!, $"Purchase order {po.PurchaseOrderNumber} cancelled.");
    }

    public async Task<ApiResponse<bool>> DeleteDraftAsync(Guid id, string deletedBy)
    {
        var po = await _context.PurchaseOrders.FirstOrDefaultAsync(x => x.Id == id);
        if (po is null)
            return ApiResponse<bool>.Fail($"Purchase order with ID '{id}' not found.");

        if (po.Status != "Draft")
            return ApiResponse<bool>.Fail("Only Draft purchase orders can be deleted.");

        var now = DateTime.UtcNow;
        po.IsDeleted = true;
        po.DeletedAt = now;
        po.UpdatedAt = now;
        po.UpdatedBy = deletedBy;

        await _context.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true, "Purchase order draft deleted.");
    }

    private async Task<(string? Error, string? VendorAddress, Dictionary<Guid, string> ProductNames)> ValidateOrderRequestAsync(
        SavePurchaseOrderRequest request,
        Guid? excludePurchaseOrderId)
    {
        var emptyNames = new Dictionary<Guid, string>();

        if (request.Items is null || request.Items.Count == 0)
            return ("At least one item is required.", null, emptyNames);

        var vendor = await _context.Vendors
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == request.VendorId && !v.IsDeleted);

        if (vendor is null)
            return ("Selected vendor was not found.", null, emptyNames);

        if (vendor.Status != "Active")
            return ($"Vendor '{vendor.CompanyName}' is inactive.", null, emptyNames);

        var warehouse = await _context.Warehouses
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == request.WarehouseId && !w.IsDeleted);

        if (warehouse is null)
            return ("Selected warehouse was not found.", null, emptyNames);

        if (warehouse.Status != "Active")
            return ($"Warehouse '{warehouse.Name}' is inactive.", null, emptyNames);

        var seenMrItemIds = new HashSet<Guid>();
        foreach (var item in request.Items)
        {
            if (item.OrderedQuantity <= 0m)
                return ("Order quantity must be greater than 0 for all items.", null, emptyNames);

            if (item.UnitPrice < 0m)
                return ("Unit rate cannot be negative.", null, emptyNames);

            if (item.MaterialRequirementItemId.HasValue && !seenMrItemIds.Add(item.MaterialRequirementItemId.Value))
                return ("Duplicate bill of material item cannot be added twice to the same purchase order.", null, emptyNames);
        }

        var productIds = request.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _context.Products
            .AsNoTracking()
            .Where(p => productIds.Contains(p.Id) && !p.IsDeleted)
            .ToDictionaryAsync(p => p.Id);

        foreach (var item in request.Items)
        {
            if (!products.TryGetValue(item.ProductId, out var product))
                return ($"Product with ID '{item.ProductId}' was not found.", null, emptyNames);

            if (product.Status != "Active")
                return ($"Product '{product.Name}' is inactive.", null, emptyNames);
        }

        var mrItemIds = seenMrItemIds.ToList();
        if (mrItemIds.Count > 0)
        {
            var mrItems = await _context.MaterialRequirementItems
                .AsNoTracking()
                .Include(i => i.MaterialRequirement)
                .Include(i => i.Product)
                .Where(i => mrItemIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id);

            var orderedByMrItem = await GetOrderedByMrItemAsync(mrItemIds, excludePurchaseOrderId);

            foreach (var item in request.Items)
            {
                if (!item.MaterialRequirementItemId.HasValue)
                    continue;

                if (!mrItems.TryGetValue(item.MaterialRequirementItemId.Value, out var mrItem))
                    return ("Referenced bill of material item was not found.", null, emptyNames);

                if (mrItem.MaterialRequirement.Status != "Confirmed")
                    return ($"Bill of material '{mrItem.MaterialRequirement.RequirementNumber}' must be Confirmed.", null, emptyNames);

                if (mrItem.MaterialRequirement.WarehouseId != request.WarehouseId)
                    return ($"Deliver-to warehouse must match '{mrItem.MaterialRequirement.RequirementNumber}' warehouse.", null, emptyNames);

                if (mrItem.ProductId != item.ProductId)
                    return ("Purchase order line product does not match the linked bill of material item.", null, emptyNames);

                var alreadyOnPo = orderedByMrItem.GetValueOrDefault(mrItem.Id, 0m);
                var pending = Math.Max(0m, mrItem.ToBuyQty - alreadyOnPo);
                if (pending <= 0m)
                    return ($"Item '{mrItem.Product.Name}' on '{mrItem.MaterialRequirement.RequirementNumber}' is already fully ordered on another PO.", null, emptyNames);
            }
        }

        var names = products.ToDictionary(kv => kv.Key, kv => kv.Value.Name);
        return (null, vendor.Address, names);
    }

    private async Task<Dictionary<Guid, decimal>> GetOrderedByMrItemAsync(
        List<Guid> mrItemIds,
        Guid? excludePurchaseOrderId)
    {
        if (mrItemIds.Count == 0)
            return new Dictionary<Guid, decimal>();

        var query = _context.PurchaseOrderItems
            .AsNoTracking()
            .Where(i =>
                i.MaterialRequirementItemId.HasValue &&
                mrItemIds.Contains(i.MaterialRequirementItemId.Value) &&
                !i.PurchaseOrder.IsDeleted &&
                i.PurchaseOrder.Status != "Cancelled");

        if (excludePurchaseOrderId.HasValue)
            query = query.Where(i => i.PurchaseOrderId != excludePurchaseOrderId.Value);

        return await query
            .GroupBy(i => i.MaterialRequirementItemId!.Value)
            .Select(g => new
            {
                MrItemId = g.Key,
                Ordered = g.Sum(x => x.PurchaseOrder.IsShortClosed ? x.ReceivedQuantity : x.OrderedQuantity)
            })
            .ToDictionaryAsync(x => x.MrItemId, x => x.Ordered);
    }

    private async Task<PurchaseOrderResponse?> BuildResponseAsync(Guid id)
    {
        var po = await _context.PurchaseOrders
            .AsNoTracking()
            .Include(x => x.Vendor)
            .Include(x => x.Warehouse)
            .Include(x => x.Items)
                .ThenInclude(i => i.Product)
                    .ThenInclude(p => p.Unit)
            .Include(x => x.Items)
                .ThenInclude(i => i.MaterialRequirementItem)
                    .ThenInclude(mri => mri!.MaterialRequirement)
            .Include(x => x.Items)
                .ThenInclude(i => i.Claims)
            .Include(x => x.GoodsReceipts)
                .ThenInclude(gr => gr.Items)
                    .ThenInclude(gri => gri.Product)
                        .ThenInclude(p => p.Unit)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (po is null)
            return null;

        var mrItemIds = po.Items
            .Where(i => i.MaterialRequirementItemId.HasValue)
            .Select(i => i.MaterialRequirementItemId!.Value)
            .Distinct()
            .ToList();

        var orderedExcludingSelf = await GetOrderedByMrItemAsync(mrItemIds, excludePurchaseOrderId: po.Id);

        var items = po.Items
            .OrderBy(i => i.SortOrder)
            .Select(i =>
            {
                decimal? pendingOnMr = null;
                if (i.MaterialRequirementItem is not null)
                {
                    var alreadyOther = orderedExcludingSelf.GetValueOrDefault(i.MaterialRequirementItem.Id, 0m);
                    pendingOnMr = Math.Max(0m, i.MaterialRequirementItem.ToBuyQty - alreadyOther);
                }

                var activeOrFulfilledClaimed = i.Claims
                    .Where(c => c.Status != "Cancelled")
                    .Sum(c => c.ClaimedQuantity);

                return new PurchaseOrderItemDto(
                    Id: i.Id,
                    ProductId: i.ProductId,
                    ProductCode: i.Product.ProductCode,
                    ProductName: i.Product.Name,
                    MaterialRequirementItemId: i.MaterialRequirementItemId,
                    MaterialRequirementId: i.MaterialRequirementItem?.MaterialRequirementId,
                    MaterialRequirementNumber: i.MaterialRequirementItem?.MaterialRequirement.RequirementNumber,
                    UnitName: i.Product.Unit?.Name ?? string.Empty,
                    UnitShortName: i.Product.Unit?.ShortName ?? string.Empty,
                    DecimalPlaces: i.Product.Unit?.DecimalPlaces ?? 2,
                    DeliveryDate: i.DeliveryDate,
                    Description: i.Description,
                    PendingOnMrQty: pendingOnMr,
                    OrderedQuantity: i.OrderedQuantity,
                    ReceivedQuantity: i.ReceivedQuantity,
                    PendingToReceiveQty: Math.Max(0m, i.OrderedQuantity - i.ReceivedQuantity),
                    ClaimedQuantity: activeOrFulfilledClaimed,
                    UnitPrice: i.UnitPrice,
                    LineAmount: i.LineAmount,
                    SortOrder: i.SortOrder);
            })
            .ToList();

        var receipts = po.GoodsReceipts
            .OrderByDescending(gr => gr.CreatedAt)
            .Select(gr => new GoodsReceiptDto(
                Id: gr.Id,
                ReceiptNumber: gr.ReceiptNumber,
                ReceiptDate: gr.ReceiptDate,
                Remarks: gr.Remarks,
                CreatedAt: gr.CreatedAt,
                CreatedBy: gr.CreatedBy,
                Items: gr.Items
                    .OrderBy(gri => gri.SortOrder)
                    .Select(gri => new GoodsReceiptItemDto(
                        Id: gri.Id,
                        PurchaseOrderItemId: gri.PurchaseOrderItemId,
                        ProductId: gri.ProductId,
                        ProductCode: gri.Product.ProductCode,
                        ProductName: gri.Product.Name,
                        Description: gri.Description,
                        LotNumber: gri.LotNumber,
                        UnitShortName: gri.Product.Unit?.ShortName ?? string.Empty,
                        ReceivedQuantity: gri.ReceivedQuantity)).ToList()))
            .ToList();

        return new PurchaseOrderResponse(
            Id: po.Id,
            PurchaseOrderNumber: po.PurchaseOrderNumber,
            VendorId: po.VendorId,
            VendorCode: po.Vendor.VendorCode,
            VendorName: po.Vendor.CompanyName,
            VendorAddress: po.VendorAddress,
            WarehouseId: po.WarehouseId,
            WarehouseName: po.Warehouse.Name,
            OrderDate: po.OrderDate,
            ExpectedDeliveryDate: po.ExpectedDeliveryDate,
            PaymentTerms: po.PaymentTerms,
            Reference: po.Reference,
            Remarks: po.Remarks,
            Status: po.Status,
            TotalAmount: po.TotalAmount,
            Items: items,
            GoodsReceipts: receipts,
            CreatedAt: po.CreatedAt,
            CreatedBy: po.CreatedBy,
            UpdatedAt: po.UpdatedAt,
            UpdatedBy: po.UpdatedBy,
            IsShortClosed: po.IsShortClosed,
            ShortCloseReason: po.ShortCloseReason,
            ShortClosedAt: po.ShortClosedAt,
            ShortClosedBy: po.ShortClosedBy);
    }
}
