using System.ComponentModel.DataAnnotations;

namespace NextGenBytes.ERP.Application.Purchases.DTOs;

public sealed record PurchaseOrderListDto(
    Guid Id,
    string PurchaseOrderNumber,
    DateTime OrderDate,
    DateTime? ExpectedDeliveryDate,
    Guid VendorId,
    string VendorCode,
    string VendorName,
    Guid WarehouseId,
    string WarehouseName,
    string Status,
    int ItemCount,
    decimal TotalAmount,
    DateTime LastUpdated,
    bool IsShortClosed = false);

public sealed record PurchaseOrderItemDto(
    Guid Id,
    Guid ProductId,
    string ProductCode,
    string ProductName,
    Guid? MaterialRequirementItemId,
    Guid? MaterialRequirementId,
    string? MaterialRequirementNumber,
    string UnitName,
    string UnitShortName,
    int DecimalPlaces,
    DateTime? DeliveryDate,
    string? Description,
    decimal? PendingOnMrQty,
    decimal OrderedQuantity,
    decimal ReceivedQuantity,
    decimal PendingToReceiveQty,
    decimal ClaimedQuantity,
    decimal UnitPrice,
    decimal LineAmount,
    int SortOrder);

public sealed record GoodsReceiptItemDto(
    Guid Id,
    Guid PurchaseOrderItemId,
    Guid ProductId,
    string ProductCode,
    string ProductName,
    string? Description,
    string? LotNumber,
    string UnitShortName,
    decimal ReceivedQuantity);

public sealed record GoodsReceiptDto(
    Guid Id,
    string ReceiptNumber,
    DateTime ReceiptDate,
    string? Remarks,
    DateTime CreatedAt,
    string CreatedBy,
    List<GoodsReceiptItemDto> Items);

public sealed record PurchaseOrderResponse(
    Guid Id,
    string PurchaseOrderNumber,
    Guid VendorId,
    string VendorCode,
    string VendorName,
    string? VendorAddress,
    Guid WarehouseId,
    string WarehouseName,
    DateTime OrderDate,
    DateTime? ExpectedDeliveryDate,
    string? PaymentTerms,
    string? Reference,
    string? Remarks,
    string Status,
    decimal TotalAmount,
    List<PurchaseOrderItemDto> Items,
    List<GoodsReceiptDto> GoodsReceipts,
    DateTime CreatedAt,
    string CreatedBy,
    DateTime? UpdatedAt,
    string? UpdatedBy,
    bool IsShortClosed = false,
    string? ShortCloseReason = null,
    DateTime? ShortClosedAt = null,
    string? ShortClosedBy = null);

public sealed record BomOptionDto(
    Guid MaterialRequirementId,
    string RequirementNumber,
    DateTime RequirementDate,
    string SalesOrderNumber,
    string CustomerName,
    Guid WarehouseId,
    string WarehouseName,
    string Status,
    int PendingItemCount);

public sealed record BomItemDto(
    Guid MaterialRequirementItemId,
    Guid MaterialRequirementId,
    string RequirementNumber,
    Guid ProductId,
    string ProductCode,
    string ProductName,
    string DefaultDescription,
    string UnitName,
    string UnitShortName,
    int DecimalPlaces,
    decimal ToBuyQty,
    decimal AlreadyOnPoQty,
    decimal PendingQty,
    bool IsFullyOrdered);

public sealed record SavePurchaseOrderItemRequest(
    [Required] Guid ProductId,
    Guid? MaterialRequirementItemId,
    DateTime? DeliveryDate,
    [MaxLength(500)] string? Description,
    [Required] decimal OrderedQuantity,
    decimal UnitPrice);

public sealed record SavePurchaseOrderRequest(
    [Required] Guid VendorId,
    [MaxLength(500)] string? VendorAddress,
    [Required] Guid WarehouseId,
    [Required] DateTime OrderDate,
    DateTime? ExpectedDeliveryDate,
    [MaxLength(100)] string? PaymentTerms,
    [MaxLength(250)] string? Reference,
    [MaxLength(1000)] string? Remarks,
    [Required] List<SavePurchaseOrderItemRequest> Items);

public sealed record ReceivePurchaseOrderItemRequest(
    [Required] Guid PurchaseOrderItemId,
    [Required] decimal ReceiveQuantity);

public sealed record ReceivePurchaseOrderRequest(
    [Required] DateTime ReceiptDate,
    [MaxLength(500)] string? Remarks,
    [Required] List<ReceivePurchaseOrderItemRequest> Items);

public sealed record ShortClosePurchaseOrderRequest(
    [Required, MaxLength(500)] string Reason);
