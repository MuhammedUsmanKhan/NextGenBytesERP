using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Common.Interfaces;
using NextGenBytes.ERP.Application.Purchases.DTOs;
using NextGenBytes.ERP.Application.Purchases.Interfaces;
using NextGenBytes.ERP.Domain.Audit;
using NextGenBytes.ERP.Domain.Inventory;
using NextGenBytes.ERP.Domain.Production;
using NextGenBytes.ERP.Domain.Purchases;
using NextGenBytes.ERP.Infrastructure.Persistence;
using InvEntity = NextGenBytes.ERP.Domain.Inventory.Inventory;

namespace NextGenBytes.ERP.Infrastructure.Purchases.Services;

public sealed class GoodsReceiptService : IGoodsReceiptService
{
    private const string GrnCodePrefix = "GRN-";
    private const string MrReservationRefType = "MaterialRequirement";

    private readonly AppDbContext _context;
    private readonly ISequenceService _sequenceService;

    public GoodsReceiptService(AppDbContext context, ISequenceService sequenceService)
    {
        _context = context;
        _sequenceService = sequenceService;
    }

    public async Task<ApiResponse<PagedResponse<GoodsReceiptListDto>>> GetAllAsync(
        int page, int pageSize, string? search, Guid? warehouseId, DateTime? dateFrom, DateTime? dateTo)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _context.GoodsReceipts
            .AsNoTracking()
            .Include(x => x.PurchaseOrder)
            .Include(x => x.Vendor)
            .Include(x => x.Warehouse)
            .Include(x => x.Items)
                .ThenInclude(i => i.Product)
                    .ThenInclude(p => p.Unit)
            .Include(x => x.Items)
                .ThenInclude(i => i.ClaimAllocations)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                x.ReceiptNumber.Contains(term) ||
                x.PurchaseOrder.PurchaseOrderNumber.Contains(term) ||
                x.Vendor.CompanyName.Contains(term) ||
                x.Vendor.VendorCode.Contains(term) ||
                x.DcNumber.Contains(term));
        }

        if (warehouseId.HasValue)
            query = query.Where(x => x.WarehouseId == warehouseId.Value);

        if (dateFrom.HasValue)
            query = query.Where(x => x.ReceiptDate >= dateFrom.Value.Date);

        if (dateTo.HasValue)
            query = query.Where(x => x.ReceiptDate <= dateTo.Value.Date.AddDays(1).AddTicks(-1));

        var totalCount = await query.CountAsync();

        var grns = await query
            .OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt)
            .ThenByDescending(x => x.ReceiptNumber)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var eligibilityMap = await EvaluateModifyEligibilityBatchAsync(grns);

        var items = grns.Select(grn =>
        {
            var (canModify, blockedReason) = eligibilityMap[grn.Id];
            return new GoodsReceiptListDto(
                Id: grn.Id,
                ReceiptNumber: grn.ReceiptNumber,
                ReceiptDate: grn.ReceiptDate,
                PurchaseOrderId: grn.PurchaseOrderId,
                PurchaseOrderNumber: grn.PurchaseOrder.PurchaseOrderNumber,
                VendorId: grn.VendorId,
                VendorCode: grn.Vendor.VendorCode,
                VendorName: grn.Vendor.CompanyName,
                DcNumber: grn.DcNumber,
                WarehouseId: grn.WarehouseId,
                WarehouseName: grn.Warehouse.Name,
                Status: grn.Status,
                IsInvoiced: grn.IsInvoiced,
                CanModify: canModify,
                ModifyBlockedReason: blockedReason,
                LineCount: grn.Items.Count,
                UnitTotals: BuildUnitTotals(grn.Items),
                LastUpdated: grn.UpdatedAt ?? grn.CreatedAt);
        }).ToList();

        return ApiResponse<PagedResponse<GoodsReceiptListDto>>.Ok(
            new PagedResponse<GoodsReceiptListDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            });
    }

    public async Task<ApiResponse<GoodsReceiptResponse>> GetByIdAsync(Guid id)
    {
        var response = await BuildResponseAsync(id, []);
        if (response is null)
            return ApiResponse<GoodsReceiptResponse>.Fail($"Goods Receiving Note with ID '{id}' not found.");

        return ApiResponse<GoodsReceiptResponse>.Ok(response);
    }

    public async Task<ApiResponse<GoodsReceiptPrintDto>> GetForPrintAsync(Guid id, string printedBy, string? ipAddress = null)
    {
        var grn = await _context.GoodsReceipts
            .AsNoTracking()
            .Include(x => x.PurchaseOrder)
                .ThenInclude(po => po.Items)
            .Include(x => x.Vendor)
            .Include(x => x.Warehouse)
            .Include(x => x.Items)
                .ThenInclude(i => i.Product)
                    .ThenInclude(p => p.Unit)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (grn is null)
            return ApiResponse<GoodsReceiptPrintDto>.Fail($"Goods Receiving Note with ID '{id}' not found.");

        var otherGrnByPoItem = await GetOtherGrnReceivedByPoItemAsync(grn.PurchaseOrderId, grn.Id);
        var poItemMap = grn.PurchaseOrder.Items.ToDictionary(i => i.Id);

        var lines = grn.Items
            .OrderBy(i => i.SortOrder)
            .Select(i =>
            {
                poItemMap.TryGetValue(i.PurchaseOrderItemId, out var poItem);
                var ordered = poItem?.OrderedQuantity ?? i.ReceivedQuantity;
                var otherRec = otherGrnByPoItem.GetValueOrDefault(i.PurchaseOrderItemId, 0m);
                var ordBal = Math.Max(0m, ordered - otherRec);

                return new GoodsReceiptLineResponseDto(
                    Id: i.Id,
                    PurchaseOrderItemId: i.PurchaseOrderItemId,
                    ProductId: i.ProductId,
                    ProductCode: i.Product.ProductCode,
                    ProductName: i.Product.Name,
                    Description: i.Description,
                    UnitName: i.Product.Unit?.Name ?? string.Empty,
                    UnitShortName: i.Product.Unit?.ShortName ?? string.Empty,
                    DecimalPlaces: i.Product.Unit?.DecimalPlaces ?? 2,
                    OrderedQuantity: ordered,
                    OrderBalanceQuantity: ordBal,
                    ReceivedQuantity: i.ReceivedQuantity,
                    LotNumber: i.LotNumber,
                    SortOrder: i.SortOrder);
            })
            .ToList();

        var printDto = new GoodsReceiptPrintDto(
            Id: grn.Id,
            ReceiptNumber: grn.ReceiptNumber,
            ReceiptDate: grn.ReceiptDate,
            PurchaseOrderNumber: grn.PurchaseOrder.PurchaseOrderNumber,
            VendorName: grn.Vendor.CompanyName,
            VendorAddress: grn.VendorAddress,
            WarehouseName: grn.Warehouse.Name,
            DcNumber: grn.DcNumber,
            VehicleNumber: grn.VehicleNumber,
            ContainerNumber: grn.ContainerNumber,
            SealNumber: grn.SealNumber,
            Remarks: grn.Remarks,
            Status: grn.Status,
            Items: lines,
            UnitTotals: BuildUnitTotals(grn.Items),
            PreparedBy: grn.CreatedBy,
            CreatedAt: grn.CreatedAt);

        _context.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            UserId = TruncateUserId(printedBy),
            Entity = "GoodsReceipt",
            EntityId = grn.Id,
            Action = "Printed",
            OldValues = null,
            NewValues = JsonSerializer.Serialize(new
            {
                grn.ReceiptNumber,
                grn.PurchaseOrder.PurchaseOrderNumber,
                grn.DcNumber,
                PrintedAt = DateTime.UtcNow
            }),
            IPAddress = ipAddress,
            CreatedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        return ApiResponse<GoodsReceiptPrintDto>.Ok(printDto);
    }

    public async Task<ApiResponse<string>> GetNextReceiptNumberAsync()
    {
        var next = await _sequenceService.PeekNextSequenceAsync("GoodsReceipt", "DEFAULT");
        return ApiResponse<string>.Ok($"{GrnCodePrefix}{next:D6}");
    }

    public async Task<ApiResponse<List<EligiblePurchaseOrderDto>>> GetEligiblePurchaseOrdersAsync(
        Guid? vendorId,
        Guid? includePurchaseOrderId = null)
    {
        var query = _context.PurchaseOrders
            .AsNoTracking()
            .Include(x => x.Vendor)
            .Include(x => x.Warehouse)
            .Include(x => x.Items)
                .ThenInclude(i => i.Product)
                    .ThenInclude(p => p.Unit)
            .Where(x => !x.IsDeleted);

        if (vendorId.HasValue)
            query = query.Where(x => x.VendorId == vendorId.Value);

        if (includePurchaseOrderId.HasValue)
        {
            query = query.Where(x =>
                x.Id == includePurchaseOrderId.Value ||
                ((x.Status == "Approved" || x.Status == "PartiallyReceived") &&
                 !x.IsShortClosed &&
                 x.Items.Any(i => i.OrderedQuantity > i.ReceivedQuantity)));
        }
        else
        {
            query = query.Where(x =>
                (x.Status == "Approved" || x.Status == "PartiallyReceived") &&
                !x.IsShortClosed &&
                x.Items.Any(i => i.OrderedQuantity > i.ReceivedQuantity));
        }

        var pos = await query
            .OrderByDescending(x => x.OrderDate)
            .ThenByDescending(x => x.PurchaseOrderNumber)
            .ToListAsync();

        var result = pos.Select(po =>
        {
            var lines = po.Items
                .OrderBy(i => i.SortOrder)
                .Where(i => i.OrderedQuantity > i.ReceivedQuantity || po.Id == includePurchaseOrderId)
                .Select(i => new EligiblePurchaseOrderLineDto(
                    PurchaseOrderItemId: i.Id,
                    ProductId: i.ProductId,
                    ProductCode: i.Product.ProductCode,
                    ProductName: i.Product.Name,
                    Description: string.IsNullOrWhiteSpace(i.Description) ? i.Product.Name : i.Description,
                    UnitName: i.Product.Unit?.Name ?? string.Empty,
                    UnitShortName: i.Product.Unit?.ShortName ?? string.Empty,
                    DecimalPlaces: i.Product.Unit?.DecimalPlaces ?? 2,
                    OrderedQuantity: i.OrderedQuantity,
                    ReceivedQuantity: i.ReceivedQuantity,
                    OrderBalanceQuantity: Math.Max(0m, i.OrderedQuantity - i.ReceivedQuantity),
                    SortOrder: i.SortOrder))
                .ToList();

            return new EligiblePurchaseOrderDto(
                Id: po.Id,
                PurchaseOrderNumber: po.PurchaseOrderNumber,
                OrderDate: po.OrderDate,
                VendorId: po.VendorId,
                VendorCode: po.Vendor.VendorCode,
                VendorName: po.Vendor.CompanyName,
                VendorAddress: string.IsNullOrWhiteSpace(po.VendorAddress) ? po.Vendor.Address : po.VendorAddress,
                WarehouseId: po.WarehouseId,
                WarehouseName: po.Warehouse.Name,
                Status: po.Status,
                RowVersion: Convert.ToBase64String(po.RowVersion ?? []),
                Items: lines);
        }).ToList();

        return ApiResponse<List<EligiblePurchaseOrderDto>>.Ok(result);
    }

    public async Task<ApiResponse<DuplicateDcCheckDto>> CheckDuplicateDcAsync(
        Guid vendorId,
        string dcNumber,
        Guid? excludeGrnId = null)
    {
        if (vendorId == Guid.Empty || string.IsNullOrWhiteSpace(dcNumber))
            return ApiResponse<DuplicateDcCheckDto>.Ok(new DuplicateDcCheckDto(false, []));

        var normalizedDc = dcNumber.Trim();
        var matching = await FindDuplicateDcReceiptNumbersAsync(vendorId, normalizedDc, excludeGrnId);
        return ApiResponse<DuplicateDcCheckDto>.Ok(new DuplicateDcCheckDto(matching.Count > 0, matching));
    }

    public async Task<ApiResponse<GoodsReceiptResponse>> CreateAsync(
        SaveGoodsReceiptRequest request,
        string createdBy,
        string? ipAddress = null)
    {
        var basicError = ValidateBasicRequest(request);
        if (basicError is not null)
            return ApiResponse<GoodsReceiptResponse>.Fail(basicError);

        await using var tx = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            var po = await LoadPurchaseOrderForReceivingAsync(request.PurchaseOrderId);
            if (po is null)
                return ApiResponse<GoodsReceiptResponse>.Fail($"Purchase order with ID '{request.PurchaseOrderId}' not found.");

            var poError = ValidatePoForReceiving(po, request, isEdit: false);
            if (poError is not null)
                return ApiResponse<GoodsReceiptResponse>.Fail(poError);

            var warnings = await BuildWarningsAsync(po, request, excludeGrnId: null);

            var now = DateTime.UtcNow;
            var nextSeq = await _sequenceService.GetNextSequenceAsync("GoodsReceipt", "DEFAULT");
            var receiptNumber = $"{GrnCodePrefix}{nextSeq:D6}";
            var normalizedDc = request.DcNumber.Trim();

            var grn = new GoodsReceipt
            {
                Id = Guid.NewGuid(),
                ReceiptNumber = receiptNumber,
                PurchaseOrderId = po.Id,
                VendorId = po.VendorId,
                VendorAddress = string.IsNullOrWhiteSpace(request.VendorAddress)
                    ? (string.IsNullOrWhiteSpace(po.VendorAddress) ? po.Vendor.Address : po.VendorAddress)
                    : request.VendorAddress.Trim(),
                WarehouseId = po.WarehouseId,
                ReceiptDate = request.ReceiptDate.Date,
                DcNumber = normalizedDc,
                VehicleNumber = TrimOrNull(request.VehicleNumber),
                ContainerNumber = TrimOrNull(request.ContainerNumber),
                SealNumber = TrimOrNull(request.SealNumber),
                Remarks = TrimOrNull(request.Remarks),
                Status = "Received",
                IsInvoiced = false,
                IsDeleted = false,
                CreatedAt = now,
                CreatedBy = createdBy,
                RowVersion = _context.Database.IsRelational() ? [] : Guid.NewGuid().ToByteArray()
            };
            _context.GoodsReceipts.Add(grn);

            await ApplyReceiptLinesAsync(grn, po, request.Items, createdBy, now);
            UpdatePurchaseOrderStatusAfterReceipt(po, createdBy, now);

            _context.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                UserId = TruncateUserId(createdBy),
                Entity = "GoodsReceipt",
                EntityId = grn.Id,
                Action = "Created",
                OldValues = null,
                NewValues = BuildAuditSnapshotJson(grn, po.PurchaseOrderNumber),
                IPAddress = ipAddress,
                CreatedAt = now
            });

            await _context.SaveChangesAsync();
            if (tx is not null)
                await tx.CommitAsync();

            var response = await BuildResponseAsync(grn.Id, warnings);
            return ApiResponse<GoodsReceiptResponse>.Ok(
                response!,
                $"Goods Receiving Note {receiptNumber} saved for {po.PurchaseOrderNumber}.");
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync();
            return ApiResponse<GoodsReceiptResponse>.Fail(
                "Purchase order or inventory balance changed concurrently. Please refresh and try again.");
        }
    }

    public async Task<ApiResponse<GoodsReceiptResponse>> UpdateAsync(
        Guid id,
        SaveGoodsReceiptRequest request,
        string updatedBy,
        string? ipAddress = null)
    {
        var basicError = ValidateBasicRequest(request);
        if (basicError is not null)
            return ApiResponse<GoodsReceiptResponse>.Fail(basicError);

        await using var tx = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            var grn = await _context.GoodsReceipts
                .Include(x => x.PurchaseOrder)
                    .ThenInclude(po => po.Vendor)
                .Include(x => x.PurchaseOrder)
                    .ThenInclude(po => po.Items)
                        .ThenInclude(i => i.Product)
                .Include(x => x.PurchaseOrder)
                    .ThenInclude(po => po.Items)
                        .ThenInclude(i => i.Claims)
                .Include(x => x.Warehouse)
                .Include(x => x.Items)
                    .ThenInclude(i => i.Product)
                .Include(x => x.Items)
                    .ThenInclude(i => i.ClaimAllocations)
                        .ThenInclude(a => a.PurchaseOrderClaim)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (grn is null)
                return ApiResponse<GoodsReceiptResponse>.Fail($"Goods Receiving Note with ID '{id}' not found.");

            if (!string.IsNullOrWhiteSpace(request.RowVersion) &&
                !RowVersionMatches(grn.RowVersion, request.RowVersion))
            {
                return ApiResponse<GoodsReceiptResponse>.Fail(
                    "Goods Receiving Note was modified concurrently. Please refresh and try again.");
            }

            var (canModify, blockedReason) = await EvaluateModifyEligibilityAsync(grn);
            if (!canModify)
                return ApiResponse<GoodsReceiptResponse>.Fail(blockedReason!);

            var oldSnapshotJson = BuildAuditSnapshotJson(grn, grn.PurchaseOrder.PurchaseOrderNumber);
            var now = DateTime.UtcNow;

            // Reverse prior GRN impact first so balances and PO status reflect pre-GRN state cleanly
            await ReverseReceiptEffectAsync(grn, updatedBy, now);
            UpdatePurchaseOrderStatusAfterReceipt(grn.PurchaseOrder, updatedBy, now);
            _context.GoodsReceiptItems.RemoveRange(grn.Items);
            grn.Items.Clear();

            var targetPo = grn.PurchaseOrderId == request.PurchaseOrderId
                ? grn.PurchaseOrder
                : await LoadPurchaseOrderForReceivingAsync(request.PurchaseOrderId);

            if (targetPo is null)
            {
                if (tx is not null) await tx.RollbackAsync();
                return ApiResponse<GoodsReceiptResponse>.Fail($"Purchase order with ID '{request.PurchaseOrderId}' not found.");
            }

            var poError = ValidatePoForReceiving(targetPo, request, isEdit: true);
            if (poError is not null)
            {
                if (tx is not null) await tx.RollbackAsync();
                return ApiResponse<GoodsReceiptResponse>.Fail(poError);
            }

            var warnings = await BuildWarningsAsync(targetPo, request, excludeGrnId: grn.Id);

            grn.PurchaseOrderId = targetPo.Id;
            grn.VendorId = targetPo.VendorId;
            grn.VendorAddress = string.IsNullOrWhiteSpace(request.VendorAddress)
                ? (string.IsNullOrWhiteSpace(targetPo.VendorAddress) ? targetPo.Vendor?.Address : targetPo.VendorAddress)
                : request.VendorAddress.Trim();
            grn.WarehouseId = targetPo.WarehouseId;
            grn.ReceiptDate = request.ReceiptDate.Date;
            grn.DcNumber = request.DcNumber.Trim();
            grn.VehicleNumber = TrimOrNull(request.VehicleNumber);
            grn.ContainerNumber = TrimOrNull(request.ContainerNumber);
            grn.SealNumber = TrimOrNull(request.SealNumber);
            grn.Remarks = TrimOrNull(request.Remarks);
            grn.UpdatedAt = now;
            grn.UpdatedBy = updatedBy;
            if (!_context.Database.IsRelational())
                grn.RowVersion = Guid.NewGuid().ToByteArray();

            await ApplyReceiptLinesAsync(grn, targetPo, request.Items, updatedBy, now);
            UpdatePurchaseOrderStatusAfterReceipt(targetPo, updatedBy, now);

            _context.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                UserId = TruncateUserId(updatedBy),
                Entity = "GoodsReceipt",
                EntityId = grn.Id,
                Action = "Updated",
                OldValues = oldSnapshotJson,
                NewValues = BuildAuditSnapshotJson(grn, targetPo.PurchaseOrderNumber),
                IPAddress = ipAddress,
                CreatedAt = now
            });

            await _context.SaveChangesAsync();
            if (tx is not null)
                await tx.CommitAsync();

            var response = await BuildResponseAsync(grn.Id, warnings);
            return ApiResponse<GoodsReceiptResponse>.Ok(
                response!,
                $"Goods Receiving Note {grn.ReceiptNumber} updated.");
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync();
            return ApiResponse<GoodsReceiptResponse>.Fail(
                "Goods Receiving Note or inventory was modified concurrently. Please refresh and try again.");
        }
    }

    public async Task<ApiResponse<bool>> DeleteAsync(
        Guid id,
        DeleteGoodsReceiptRequest? request,
        string deletedBy,
        string? ipAddress = null)
    {
        await using var tx = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            var grn = await _context.GoodsReceipts
                .Include(x => x.PurchaseOrder)
                    .ThenInclude(po => po.Vendor)
                .Include(x => x.PurchaseOrder)
                    .ThenInclude(po => po.Items)
                .Include(x => x.Warehouse)
                .Include(x => x.Items)
                    .ThenInclude(i => i.Product)
                .Include(x => x.Items)
                    .ThenInclude(i => i.ClaimAllocations)
                        .ThenInclude(a => a.PurchaseOrderClaim)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (grn is null)
                return ApiResponse<bool>.Fail($"Goods Receiving Note with ID '{id}' not found.");

            if (!string.IsNullOrWhiteSpace(request?.RowVersion) &&
                !RowVersionMatches(grn.RowVersion, request.RowVersion))
            {
                return ApiResponse<bool>.Fail(
                    "Goods Receiving Note was modified concurrently. Please refresh and try again.");
            }

            var (canModify, blockedReason) = await EvaluateModifyEligibilityAsync(grn);
            if (!canModify)
                return ApiResponse<bool>.Fail(blockedReason!);

            var oldSnapshotJson = BuildAuditSnapshotJson(grn, grn.PurchaseOrder.PurchaseOrderNumber);
            var now = DateTime.UtcNow;

            await ReverseReceiptEffectAsync(grn, deletedBy, now);
            UpdatePurchaseOrderStatusAfterReceipt(grn.PurchaseOrder, deletedBy, now);

            grn.IsDeleted = true;
            grn.DeletedAt = now;
            grn.DeletedBy = deletedBy;
            grn.DeleteReason = TrimOrNull(request?.Reason);
            grn.Status = "Deleted";
            grn.UpdatedAt = now;
            grn.UpdatedBy = deletedBy;

            _context.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                UserId = TruncateUserId(deletedBy),
                Entity = "GoodsReceipt",
                EntityId = grn.Id,
                Action = "Deleted",
                OldValues = oldSnapshotJson,
                NewValues = JsonSerializer.Serialize(new
                {
                    grn.ReceiptNumber,
                    grn.IsDeleted,
                    grn.DeletedAt,
                    grn.DeletedBy,
                    grn.DeleteReason,
                    grn.Status
                }),
                IPAddress = ipAddress,
                CreatedAt = now
            });

            await _context.SaveChangesAsync();
            if (tx is not null)
                await tx.CommitAsync();

            return ApiResponse<bool>.Ok(true, $"Goods Receiving Note {grn.ReceiptNumber} deleted and stock/PO balances reversed.");
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync();
            return ApiResponse<bool>.Fail(
                "Goods Receiving Note or inventory was modified concurrently. Please refresh and try again.");
        }
    }

    private string? ValidateBasicRequest(SaveGoodsReceiptRequest request)
    {
        if (request.VendorId == Guid.Empty)
            return "Vendor is required.";

        if (request.PurchaseOrderId == Guid.Empty)
            return "Purchase Order is required.";

        if (string.IsNullOrWhiteSpace(request.DcNumber))
            return "Delivery Challan (DC) no. is required.";

        if (request.ReceiptDate.Date > DateTime.UtcNow.Date)
            return "Receipt date cannot be in the future.";

        if (request.Items is null || request.Items.Count == 0)
            return "At least one line item is required. Cannot save an empty GRN.";

        foreach (var item in request.Items)
        {
            if (item.PurchaseOrderItemId == Guid.Empty)
                return "Invalid purchase order line reference.";

            if (item.ReceivedQuantity <= 0m)
                return "Received quantity must be greater than 0 for all rows.";
        }

        return null;
    }

    private static string? ValidatePoForReceiving(PurchaseOrder po, SaveGoodsReceiptRequest request, bool isEdit)
    {
        if (po.VendorId != request.VendorId)
            return "Selected vendor does not match the Purchase Order's vendor.";

        if (po.IsShortClosed)
            return $"Purchase order {po.PurchaseOrderNumber} is short-closed and cannot receive goods.";

        if (po.Status is not ("Approved" or "PartiallyReceived"))
            return $"Only Approved or Partially Received purchase orders can receive goods (current status: {po.Status}).";

        if (!isEdit && po.Items.All(i => i.ReceivedQuantity >= i.OrderedQuantity))
            return $"Purchase order {po.PurchaseOrderNumber} has no remaining balance to receive.";

        if (request.ReceiptDate.Date < po.OrderDate.Date)
            return $"Receipt date cannot be earlier than the Purchase Order date ({po.OrderDate:yyyy-MM-dd}).";

        if (!isEdit &&
            !string.IsNullOrWhiteSpace(request.PurchaseOrderRowVersion) &&
            !RowVersionMatches(po.RowVersion, request.PurchaseOrderRowVersion))
        {
            return "Purchase order balance has changed since you loaded it. Please refresh and try again.";
        }

        var poItemIds = po.Items.Select(i => i.Id).ToHashSet();
        foreach (var line in request.Items)
        {
            if (!poItemIds.Contains(line.PurchaseOrderItemId))
                return $"Purchase order item '{line.PurchaseOrderItemId}' does not belong to {po.PurchaseOrderNumber}.";
        }

        return null;
    }

    private async Task<PurchaseOrder?> LoadPurchaseOrderForReceivingAsync(Guid purchaseOrderId)
    {
        return await _context.PurchaseOrders
            .Include(x => x.Vendor)
            .Include(x => x.Warehouse)
            .Include(x => x.Items)
                .ThenInclude(i => i.Product)
                    .ThenInclude(p => p.Unit)
            .Include(x => x.Items)
                .ThenInclude(i => i.Claims)
            .FirstOrDefaultAsync(x => x.Id == purchaseOrderId && !x.IsDeleted);
    }

    private async Task<List<string>> BuildWarningsAsync(
        PurchaseOrder po,
        SaveGoodsReceiptRequest request,
        Guid? excludeGrnId)
    {
        var warnings = new List<string>();

        var duplicateReceipts = await FindDuplicateDcReceiptNumbersAsync(po.VendorId, request.DcNumber.Trim(), excludeGrnId);
        if (duplicateReceipts.Count > 0)
        {
            warnings.Add(
                $"Duplicate DC warning: DC '{request.DcNumber.Trim()}' has already been used for this vendor on {string.Join(", ", duplicateReceipts)}.");
        }

        var poItemMap = po.Items.ToDictionary(i => i.Id);
        var groupedByPoItem = request.Items
            .GroupBy(x => x.PurchaseOrderItemId)
            .Select(g => new { PoItemId = g.Key, TotalRecQty = g.Sum(x => x.ReceivedQuantity) });

        foreach (var grp in groupedByPoItem)
        {
            var poItem = poItemMap[grp.PoItemId];
            var balance = Math.Max(0m, poItem.OrderedQuantity - poItem.ReceivedQuantity);
            if (grp.TotalRecQty > balance)
            {
                warnings.Add(
                    $"Over-receipt warning for {poItem.Product.ProductCode} {poItem.Product.Name}: received {FormatQty(grp.TotalRecQty)} exceeds order balance {FormatQty(balance)}. Full quantity saved; PO balance stays 0.");
            }
        }

        return warnings;
    }

    private async Task<List<string>> FindDuplicateDcReceiptNumbersAsync(
        Guid vendorId,
        string normalizedDc,
        Guid? excludeGrnId)
    {
        var candidates = await _context.GoodsReceipts
            .AsNoTracking()
            .Where(g => g.VendorId == vendorId && (!excludeGrnId.HasValue || g.Id != excludeGrnId.Value))
            .Select(g => new { g.ReceiptNumber, g.DcNumber })
            .ToListAsync();

        return candidates
            .Where(g => string.Equals(g.DcNumber.Trim(), normalizedDc, StringComparison.OrdinalIgnoreCase))
            .Select(g => g.ReceiptNumber)
            .Distinct()
            .OrderBy(x => x)
            .ToList();
    }

    private async Task ApplyReceiptLinesAsync(
        GoodsReceipt grn,
        PurchaseOrder po,
        List<SaveGoodsReceiptLineRequest> lines,
        string user,
        DateTime now)
    {
        var poItemMap = po.Items.ToDictionary(i => i.Id);
        var productIds = lines.Select(l => poItemMap[l.PurchaseOrderItemId].ProductId).Distinct().ToList();

        var inventories = await _context.Inventories
            .Where(inv => inv.WarehouseId == po.WarehouseId && productIds.Contains(inv.ProductId))
            .ToDictionaryAsync(inv => inv.ProductId);

        var claimingMrIds = po.Items
            .SelectMany(i => i.Claims)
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

        for (int idx = 0; idx < lines.Count; idx++)
        {
            var reqLine = lines[idx];
            var poItem = poItemMap[reqLine.PurchaseOrderItemId];

            poItem.ReceivedQuantity += reqLine.ReceivedQuantity;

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
            var newOnHand = prevQty + reqLine.ReceivedQuantity;
            if (newOnHand > 0m)
            {
                inv.AverageCost = Math.Round(
                    ((prevQty * prevAvgCost) + (reqLine.ReceivedQuantity * poItem.UnitPrice)) / newOnHand,
                    4,
                    MidpointRounding.AwayFromZero);
            }
            inv.QuantityOnHand = newOnHand;
            inv.UpdatedAt = now;

            var lot = TrimOrNull(reqLine.LotNumber);
            var desc = string.IsNullOrWhiteSpace(reqLine.Description)
                ? (string.IsNullOrWhiteSpace(poItem.Description) ? poItem.Product.Name : poItem.Description)
                : reqLine.Description.Trim();

            var grnItem = new GoodsReceiptItem
            {
                Id = Guid.NewGuid(),
                GoodsReceiptId = grn.Id,
                PurchaseOrderItemId = poItem.Id,
                ProductId = poItem.ProductId,
                Description = desc,
                LotNumber = lot,
                SortOrder = idx,
                ReceivedQuantity = reqLine.ReceivedQuantity,
                UnitPrice = poItem.UnitPrice,
                PreviousQuantityOnHand = prevQty,
                PreviousAverageCost = prevAvgCost
            };
            _context.GoodsReceiptItems.Add(grnItem);
            if (!grn.Items.Any(x => x.Id == grnItem.Id))
                grn.Items.Add(grnItem);

            _context.InventoryTransactions.Add(new InventoryTransaction
            {
                Id = Guid.NewGuid(),
                ProductId = poItem.ProductId,
                WarehouseId = po.WarehouseId,
                TransactionType = "PurchaseReceipt",
                ReferenceType = "GoodsReceipt",
                ReferenceId = grn.Id,
                Quantity = reqLine.ReceivedQuantity,
                UnitCost = poItem.UnitPrice,
                TransactionDate = grn.ReceiptDate,
                Remarks = lot is null
                    ? $"Received via {grn.ReceiptNumber} ({po.PurchaseOrderNumber})"
                    : $"Received via {grn.ReceiptNumber} ({po.PurchaseOrderNumber}) [Lot: {lot}]",
                CreatedAt = now,
                CreatedBy = user
            });

            // Convert active PurchaseOrderClaims into StockReservations FIFO (up to claimed qty; excess is free stock)
            var remainingToReserve = reqLine.ReceivedQuantity;
            foreach (var claim in poItem.Claims
                .Where(c => c.Status == "Active")
                .OrderBy(c => c.CreatedAt))
            {
                if (remainingToReserve <= 0m)
                    break;

                var claimRemaining = claim.ClaimedQuantity - claim.ConvertedToReservationQty;
                if (claimRemaining <= 0m)
                {
                    claim.Status = "Fulfilled";
                    claim.UpdatedAt = now;
                    claim.UpdatedBy = user;
                    continue;
                }

                var convertQty = Math.Min(remainingToReserve, claimRemaining);
                claim.ConvertedToReservationQty += convertQty;
                claim.UpdatedAt = now;
                claim.UpdatedBy = user;
                if (claim.ConvertedToReservationQty >= claim.ClaimedQuantity)
                    claim.Status = "Fulfilled";

                inv.ReservedQuantity += convertQty;

                var resKey = (poItem.ProductId, claim.MaterialRequirementId);
                if (!activeReservations.TryGetValue(resKey, out var res))
                {
                    res = await _context.StockReservations.FirstOrDefaultAsync(r =>
                        r.WarehouseId == po.WarehouseId &&
                        r.ReferenceType == MrReservationRefType &&
                        r.ReferenceId == claim.MaterialRequirementId &&
                        r.ProductId == poItem.ProductId &&
                        r.Status == "Active");

                    if (res is null)
                    {
                        res = new StockReservation
                        {
                            Id = Guid.NewGuid(),
                            ProductId = poItem.ProductId,
                            WarehouseId = po.WarehouseId,
                            ReferenceType = MrReservationRefType,
                            ReferenceId = claim.MaterialRequirementId,
                            ReservedQuantity = 0m,
                            Status = "Active",
                            CreatedAt = now,
                            CreatedBy = user
                        };
                        _context.StockReservations.Add(res);
                    }
                    activeReservations[resKey] = res;
                }

                res.ReservedQuantity += convertQty;
                res.Status = "Active";
                res.ReleasedAt = null;
                res.ReleasedBy = null;

                var allocation = new GoodsReceiptClaimAllocation
                {
                    Id = Guid.NewGuid(),
                    GoodsReceiptItemId = grnItem.Id,
                    PurchaseOrderClaimId = claim.Id,
                    StockReservationId = res.Id,
                    Quantity = convertQty
                };
                _context.GoodsReceiptClaimAllocations.Add(allocation);
                if (!grnItem.ClaimAllocations.Any(a => a.Id == allocation.Id))
                    grnItem.ClaimAllocations.Add(allocation);

                remainingToReserve -= convertQty;
            }
        }
    }

    private async Task ReverseReceiptEffectAsync(GoodsReceipt grn, string user, DateTime now)
    {
        var poItemMap = grn.PurchaseOrder.Items.ToDictionary(i => i.Id);
        var productIds = grn.Items.Select(i => i.ProductId).Distinct().ToList();

        var inventories = await _context.Inventories
            .Where(inv => inv.WarehouseId == grn.WarehouseId && productIds.Contains(inv.ProductId))
            .ToDictionaryAsync(inv => inv.ProductId);

        var reservationIds = grn.Items
            .SelectMany(i => i.ClaimAllocations)
            .Select(a => a.StockReservationId)
            .Distinct()
            .ToList();

        var reservations = reservationIds.Count == 0
            ? new Dictionary<Guid, StockReservation>()
            : await _context.StockReservations
                .Where(r => reservationIds.Contains(r.Id))
                .ToDictionaryAsync(r => r.Id);

        foreach (var grnItem in grn.Items.OrderByDescending(i => i.SortOrder))
        {
            if (poItemMap.TryGetValue(grnItem.PurchaseOrderItemId, out var poItem))
            {
                poItem.ReceivedQuantity = Math.Max(0m, poItem.ReceivedQuantity - grnItem.ReceivedQuantity);
            }

            if (inventories.TryGetValue(grnItem.ProductId, out var inv))
            {
                foreach (var alloc in grnItem.ClaimAllocations)
                {
                    var claim = alloc.PurchaseOrderClaim;
                    claim.ConvertedToReservationQty = Math.Max(0m, claim.ConvertedToReservationQty - alloc.Quantity);
                    if (claim.Status == "Fulfilled" &&
                        claim.ConvertedToReservationQty < claim.ClaimedQuantity &&
                        grn.PurchaseOrder.Status != "Cancelled" &&
                        !grn.PurchaseOrder.IsShortClosed)
                    {
                        claim.Status = "Active";
                    }
                    claim.UpdatedAt = now;
                    claim.UpdatedBy = user;

                    if (reservations.TryGetValue(alloc.StockReservationId, out var res))
                    {
                        res.ReservedQuantity = Math.Max(0m, res.ReservedQuantity - alloc.Quantity);
                        if (res.ReservedQuantity <= 0m)
                        {
                            res.Status = "Released";
                            res.ReleasedAt = now;
                            res.ReleasedBy = user;
                        }
                    }

                    inv.ReservedQuantity = Math.Max(0m, inv.ReservedQuantity - alloc.Quantity);
                }

                var newOnHand = inv.QuantityOnHand - grnItem.ReceivedQuantity;
                if (newOnHand <= 0m)
                {
                    inv.QuantityOnHand = 0m;
                    inv.AverageCost = 0m;
                }
                else if (newOnHand == grnItem.PreviousQuantityOnHand)
                {
                    inv.QuantityOnHand = newOnHand;
                    inv.AverageCost = grnItem.PreviousAverageCost;
                }
                else
                {
                    var remainingValue = Math.Max(0m, (inv.QuantityOnHand * inv.AverageCost) - (grnItem.ReceivedQuantity * grnItem.UnitPrice));
                    inv.QuantityOnHand = newOnHand;
                    inv.AverageCost = Math.Round(remainingValue / newOnHand, 4, MidpointRounding.AwayFromZero);
                }
                inv.UpdatedAt = now;
            }

            _context.InventoryTransactions.Add(new InventoryTransaction
            {
                Id = Guid.NewGuid(),
                ProductId = grnItem.ProductId,
                WarehouseId = grn.WarehouseId,
                TransactionType = "PurchaseReceiptReversal",
                ReferenceType = "GoodsReceipt",
                ReferenceId = grn.Id,
                Quantity = -grnItem.ReceivedQuantity,
                UnitCost = grnItem.UnitPrice,
                TransactionDate = DateTime.UtcNow.Date,
                Remarks = $"Reversed {grn.ReceiptNumber} ({grn.PurchaseOrder.PurchaseOrderNumber})",
                CreatedAt = now,
                CreatedBy = user
            });
        }
    }

    private void UpdatePurchaseOrderStatusAfterReceipt(PurchaseOrder po, string user, DateTime now)
    {
        if (po.IsShortClosed || po.Status == "Cancelled")
            return;

        if (po.Items.All(i => i.ReceivedQuantity >= i.OrderedQuantity))
            po.Status = "Closed";
        else if (po.Items.Any(i => i.ReceivedQuantity > 0m))
            po.Status = "PartiallyReceived";
        else
            po.Status = "Approved";

        po.UpdatedAt = now;
        po.UpdatedBy = user;

        if (!_context.Database.IsRelational())
            po.RowVersion = Guid.NewGuid().ToByteArray();
    }

    private sealed record StockOutTxnInfo(Guid ProductId, Guid WarehouseId, DateTime CreatedAt);

    private async Task<Dictionary<Guid, (bool CanModify, string? Reason)>> EvaluateModifyEligibilityBatchAsync(
        List<GoodsReceipt> grns)
    {
        var result = new Dictionary<Guid, (bool, string?)>();
        if (grns.Count == 0)
            return result;

        var warehouseIds = grns.Select(g => g.WarehouseId).Distinct().ToList();
        var productIds = grns.SelectMany(g => g.Items).Select(i => i.ProductId).Distinct().ToList();

        var invList = productIds.Count == 0
            ? []
            : await _context.Inventories
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(inv => warehouseIds.Contains(inv.WarehouseId) && productIds.Contains(inv.ProductId))
                .ToListAsync();

        var inventories = invList.ToDictionary(inv => (inv.ProductId, inv.WarehouseId));

        var minCreatedAt = grns.Min(g => g.CreatedAt);
        var stockOutTxns = productIds.Count == 0
            ? []
            : await _context.InventoryTransactions
                .AsNoTracking()
                .Where(t =>
                    warehouseIds.Contains(t.WarehouseId) &&
                    productIds.Contains(t.ProductId) &&
                    t.CreatedAt > minCreatedAt &&
                    t.ReferenceType != "GoodsReceipt" &&
                    (t.Quantity < 0m || (t.TransactionType != "PurchaseReceipt" && t.TransactionType != "OpeningStock")))
                .Select(t => new StockOutTxnInfo(t.ProductId, t.WarehouseId, t.CreatedAt))
                .ToListAsync();

        foreach (var grn in grns)
        {
            result[grn.Id] = CheckGrnEligibilityInMemory(grn, inventories, stockOutTxns);
        }

        return result;
    }

    private async Task<(bool CanModify, string? Reason)> EvaluateModifyEligibilityAsync(GoodsReceipt grn)
    {
        var map = await EvaluateModifyEligibilityBatchAsync([grn]);
        return map[grn.Id];
    }

    private static (bool CanModify, string? Reason) CheckGrnEligibilityInMemory(
        GoodsReceipt grn,
        Dictionary<(Guid ProductId, Guid WarehouseId), InvEntity> inventories,
        List<StockOutTxnInfo> stockOutTxns)
    {
        if (grn.IsInvoiced)
            return (false, "This GRN has already been invoiced. Please create a Purchase Return instead.");

        if (grn.PurchaseOrder?.IsShortClosed == true)
            return (false, $"Purchase order {grn.PurchaseOrder.PurchaseOrderNumber} is short-closed. GRN cannot be modified or deleted.");

        if (grn.PurchaseOrder?.Status == "Cancelled")
            return (false, $"Purchase order {grn.PurchaseOrder.PurchaseOrderNumber} is cancelled. GRN cannot be modified or deleted.");

        var grnByProduct = grn.Items
            .GroupBy(i => i.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                ProductName = g.First().Product?.Name ?? g.Key.ToString(),
                TotalQty = g.Sum(x => x.ReceivedQuantity),
                ReservedQty = g.SelectMany(x => x.ClaimAllocations).Sum(a => a.Quantity)
            })
            .ToList();

        foreach (var p in grnByProduct)
        {
            bool hasSubsequentOut = stockOutTxns.Any(t =>
                t.ProductId == p.ProductId &&
                t.WarehouseId == grn.WarehouseId &&
                t.CreatedAt > grn.CreatedAt);

            if (hasSubsequentOut)
            {
                return (false,
                    $"Item '{p.ProductName}' has stock-out transactions in '{grn.Warehouse?.Name}' after receipt. Please create a Purchase Return instead.");
            }

            if (!inventories.TryGetValue((p.ProductId, grn.WarehouseId), out var inv) ||
                inv.QuantityOnHand < p.TotalQty)
            {
                return (false,
                    $"Stock on hand for '{p.ProductName}' in '{grn.Warehouse?.Name}' is less than the received quantity. Please create a Purchase Return instead.");
            }

            if (inv.ReservedQuantity < p.ReservedQty)
            {
                return (false,
                    $"Reserved stock from this GRN for '{p.ProductName}' has already been consumed. Please create a Purchase Return instead.");
            }

            var freeNeeded = Math.Max(0m, p.TotalQty - p.ReservedQty);
            var currentFree = inv.QuantityOnHand - inv.ReservedQuantity;
            if (currentFree < freeNeeded)
            {
                return (false,
                    $"Free stock added by this GRN for '{p.ProductName}' has been used or reserved elsewhere. Please create a Purchase Return instead.");
            }
        }

        return (true, null);
    }

    private async Task<GoodsReceiptResponse?> BuildResponseAsync(Guid id, List<string> warnings)
    {
        var grn = await _context.GoodsReceipts
            .AsNoTracking()
            .Include(x => x.PurchaseOrder)
                .ThenInclude(po => po.Items)
            .Include(x => x.Vendor)
            .Include(x => x.Warehouse)
            .Include(x => x.Items)
                .ThenInclude(i => i.Product)
                    .ThenInclude(p => p.Unit)
            .Include(x => x.Items)
                .ThenInclude(i => i.ClaimAllocations)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (grn is null)
            return null;

        var otherGrnByPoItem = await GetOtherGrnReceivedByPoItemAsync(grn.PurchaseOrderId, grn.Id);
        var poItemMap = grn.PurchaseOrder.Items.ToDictionary(i => i.Id);
        var (canModify, blockedReason) = await EvaluateModifyEligibilityAsync(grn);

        var lines = grn.Items
            .OrderBy(i => i.SortOrder)
            .Select(i =>
            {
                poItemMap.TryGetValue(i.PurchaseOrderItemId, out var poItem);
                var ordered = poItem?.OrderedQuantity ?? i.ReceivedQuantity;
                var otherRec = otherGrnByPoItem.GetValueOrDefault(i.PurchaseOrderItemId, 0m);
                var ordBal = Math.Max(0m, ordered - otherRec);

                return new GoodsReceiptLineResponseDto(
                    Id: i.Id,
                    PurchaseOrderItemId: i.PurchaseOrderItemId,
                    ProductId: i.ProductId,
                    ProductCode: i.Product.ProductCode,
                    ProductName: i.Product.Name,
                    Description: i.Description,
                    UnitName: i.Product.Unit?.Name ?? string.Empty,
                    UnitShortName: i.Product.Unit?.ShortName ?? string.Empty,
                    DecimalPlaces: i.Product.Unit?.DecimalPlaces ?? 2,
                    OrderedQuantity: ordered,
                    OrderBalanceQuantity: ordBal,
                    ReceivedQuantity: i.ReceivedQuantity,
                    LotNumber: i.LotNumber,
                    SortOrder: i.SortOrder);
            })
            .ToList();

        return new GoodsReceiptResponse(
            Id: grn.Id,
            ReceiptNumber: grn.ReceiptNumber,
            ReceiptDate: grn.ReceiptDate,
            PurchaseOrderId: grn.PurchaseOrderId,
            PurchaseOrderNumber: grn.PurchaseOrder.PurchaseOrderNumber,
            PurchaseOrderDate: grn.PurchaseOrder.OrderDate,
            PurchaseOrderStatus: grn.PurchaseOrder.Status,
            VendorId: grn.VendorId,
            VendorCode: grn.Vendor.VendorCode,
            VendorName: grn.Vendor.CompanyName,
            VendorAddress: grn.VendorAddress,
            WarehouseId: grn.WarehouseId,
            WarehouseName: grn.Warehouse.Name,
            DcNumber: grn.DcNumber,
            VehicleNumber: grn.VehicleNumber,
            ContainerNumber: grn.ContainerNumber,
            SealNumber: grn.SealNumber,
            Remarks: grn.Remarks,
            Status: grn.Status,
            IsInvoiced: grn.IsInvoiced,
            CanModify: canModify,
            ModifyBlockedReason: blockedReason,
            RowVersion: Convert.ToBase64String(grn.RowVersion ?? []),
            Items: lines,
            UnitTotals: BuildUnitTotals(grn.Items),
            HasOverReceiptWarning: warnings.Any(w => w.StartsWith("Over-receipt warning", StringComparison.Ordinal)),
            Warnings: warnings,
            CreatedAt: grn.CreatedAt,
            CreatedBy: grn.CreatedBy,
            UpdatedAt: grn.UpdatedAt,
            UpdatedBy: grn.UpdatedBy);
    }

    private async Task<Dictionary<Guid, decimal>> GetOtherGrnReceivedByPoItemAsync(Guid purchaseOrderId, Guid excludeGrnId)
    {
        return await _context.GoodsReceiptItems
            .AsNoTracking()
            .Where(i =>
                i.GoodsReceiptId != excludeGrnId &&
                i.GoodsReceipt.PurchaseOrderId == purchaseOrderId &&
                !i.GoodsReceipt.IsDeleted)
            .GroupBy(i => i.PurchaseOrderItemId)
            .Select(g => new { PoItemId = g.Key, Total = g.Sum(x => x.ReceivedQuantity) })
            .ToDictionaryAsync(x => x.PoItemId, x => x.Total);
    }

    private static List<GoodsReceiptUnitTotalDto> BuildUnitTotals(IEnumerable<GoodsReceiptItem> items)
    {
        return items
            .GroupBy(i => new
            {
                UnitName = i.Product?.Unit?.Name ?? string.Empty,
                UnitShortName = i.Product?.Unit?.ShortName ?? string.Empty,
                DecimalPlaces = i.Product?.Unit?.DecimalPlaces ?? 2
            })
            .Select(g => new GoodsReceiptUnitTotalDto(
                g.Key.UnitName,
                g.Key.UnitShortName,
                g.Key.DecimalPlaces,
                g.Sum(x => x.ReceivedQuantity)))
            .OrderBy(u => u.UnitShortName)
            .ToList();
    }

    private static string BuildAuditSnapshotJson(GoodsReceipt grn, string poNumber)
    {
        var snapshot = new
        {
            grn.ReceiptNumber,
            ReceiptDate = grn.ReceiptDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            PurchaseOrderNumber = poNumber,
            grn.VendorId,
            grn.VendorAddress,
            grn.WarehouseId,
            grn.DcNumber,
            grn.VehicleNumber,
            grn.ContainerNumber,
            grn.SealNumber,
            grn.Remarks,
            grn.Status,
            Items = grn.Items
                .OrderBy(i => i.SortOrder)
                .Select(i => new
                {
                    i.PurchaseOrderItemId,
                    i.ProductId,
                    i.Description,
                    i.LotNumber,
                    i.ReceivedQuantity
                })
                .ToList()
        };
        return JsonSerializer.Serialize(snapshot);
    }

    private static bool RowVersionMatches(byte[]? current, string clientBase64)
    {
        if (current is null || current.Length == 0)
            return true;

        try
        {
            var clientBytes = Convert.FromBase64String(clientBase64);
            return current.SequenceEqual(clientBytes);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string? TrimOrNull(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string FormatQty(decimal value)
        => value.ToString("0.###############", CultureInfo.InvariantCulture);

    private static string TruncateUserId(string userId)
        => userId.Length > 256 ? userId[..256] : userId;
}
