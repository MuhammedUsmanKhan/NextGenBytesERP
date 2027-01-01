using System.ComponentModel.DataAnnotations;

namespace NextGenBytes.ERP.Application.Purchases.DTOs;

public sealed record GoodsReceiptUnitTotalDto(
    string UnitName,
    string UnitShortName,
    int DecimalPlaces,
    decimal TotalQuantity);

public sealed record GoodsReceiptListDto(
    Guid Id,
    string ReceiptNumber,
    DateTime ReceiptDate,
    Guid PurchaseOrderId,
    string PurchaseOrderNumber,
    Guid VendorId,
    string VendorCode,
    string VendorName,
    string DcNumber,
    Guid WarehouseId,
    string WarehouseName,
    string Status,
    bool IsInvoiced,
    bool CanModify,
    string? ModifyBlockedReason,
    int LineCount,
    List<GoodsReceiptUnitTotalDto> UnitTotals,
    DateTime LastUpdated);

public sealed record GoodsReceiptLineResponseDto(
    Guid Id,
    Guid PurchaseOrderItemId,
    Guid ProductId,
    string ProductCode,
    string ProductName,
    string? Description,
    string UnitName,
    string UnitShortName,
    int DecimalPlaces,
    decimal OrderedQuantity,
    decimal OrderBalanceQuantity,
    decimal ReceivedQuantity,
    string? LotNumber,
    int SortOrder);

public sealed record GoodsReceiptResponse(
    Guid Id,
    string ReceiptNumber,
    DateTime ReceiptDate,
    Guid PurchaseOrderId,
    string PurchaseOrderNumber,
    DateTime PurchaseOrderDate,
    string PurchaseOrderStatus,
    Guid VendorId,
    string VendorCode,
    string VendorName,
    string? VendorAddress,
    Guid WarehouseId,
    string WarehouseName,
    string DcNumber,
    string? VehicleNumber,
    string? ContainerNumber,
    string? SealNumber,
    string? Remarks,
    string Status,
    bool IsInvoiced,
    bool CanModify,
    string? ModifyBlockedReason,
    string RowVersion,
    List<GoodsReceiptLineResponseDto> Items,
    List<GoodsReceiptUnitTotalDto> UnitTotals,
    bool HasOverReceiptWarning,
    List<string> Warnings,
    DateTime CreatedAt,
    string CreatedBy,
    DateTime? UpdatedAt,
    string? UpdatedBy);

public sealed record GoodsReceiptPrintDto(
    Guid Id,
    string ReceiptNumber,
    DateTime ReceiptDate,
    string PurchaseOrderNumber,
    string VendorName,
    string? VendorAddress,
    string WarehouseName,
    string DcNumber,
    string? VehicleNumber,
    string? ContainerNumber,
    string? SealNumber,
    string? Remarks,
    string Status,
    List<GoodsReceiptLineResponseDto> Items,
    List<GoodsReceiptUnitTotalDto> UnitTotals,
    string PreparedBy,
    DateTime CreatedAt);

public sealed record EligiblePurchaseOrderLineDto(
    Guid PurchaseOrderItemId,
    Guid ProductId,
    string ProductCode,
    string ProductName,
    string? Description,
    string UnitName,
    string UnitShortName,
    int DecimalPlaces,
    decimal OrderedQuantity,
    decimal ReceivedQuantity,
    decimal OrderBalanceQuantity,
    int SortOrder);

public sealed record EligiblePurchaseOrderDto(
    Guid Id,
    string PurchaseOrderNumber,
    DateTime OrderDate,
    Guid VendorId,
    string VendorCode,
    string VendorName,
    string? VendorAddress,
    Guid WarehouseId,
    string WarehouseName,
    string Status,
    string RowVersion,
    List<EligiblePurchaseOrderLineDto> Items);

public sealed record DuplicateDcCheckDto(
    bool Exists,
    List<string> MatchingReceiptNumbers);

public sealed record SaveGoodsReceiptLineRequest(
    [Required] Guid PurchaseOrderItemId,
    [MaxLength(500)] string? Description,
    [MaxLength(100)] string? LotNumber,
    [Required] decimal ReceivedQuantity);

public sealed record SaveGoodsReceiptRequest(
    [Required] DateTime ReceiptDate,
    [Required] Guid PurchaseOrderId,
    [Required] Guid VendorId,
    [MaxLength(500)] string? VendorAddress,
    [Required, MaxLength(100)] string DcNumber,
    [MaxLength(50)] string? VehicleNumber,
    [MaxLength(50)] string? ContainerNumber,
    [MaxLength(50)] string? SealNumber,
    [MaxLength(500)] string? Remarks,
    string? PurchaseOrderRowVersion,
    string? RowVersion,
    List<SaveGoodsReceiptLineRequest> Items);

public sealed record DeleteGoodsReceiptRequest(
    [MaxLength(500)] string? Reason,
    string? RowVersion);
