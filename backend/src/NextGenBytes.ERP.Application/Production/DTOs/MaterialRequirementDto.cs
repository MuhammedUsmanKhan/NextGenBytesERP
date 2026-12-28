using System.ComponentModel.DataAnnotations;

namespace NextGenBytes.ERP.Application.Production.DTOs;

public sealed record MaterialRequirementListDto(
    Guid Id,
    string RequirementNumber,
    DateTime RequirementDate,
    string? Reference,
    string Status,
    Guid SalesOrderId,
    string SalesOrderNumber,
    string CustomerName,
    Guid WarehouseId,
    string WarehouseName,
    int MaterialCount,
    int ShortageCount,
    DateTime LastUpdated);

public sealed record MaterialRequirementItemDto(
    Guid Id,
    Guid ProductId,
    string ProductCode,
    string ProductName,
    string ItemRole,
    Guid UnitId,
    string UnitName,
    string UnitShortName,
    int DecimalPlaces,
    decimal RequiredQty,
    decimal RoundedRequiredQty,
    decimal AvailableStockQty,
    decimal ReservedFromStockQty,
    decimal OnOrderFreeQty,
    decimal ToBuyQty,
    int SortOrder);

public sealed record MaterialRequirementBreakdownNodeDto(
    Guid Id,
    Guid? ParentNodeId,
    Guid ProductId,
    string ProductCode,
    string ProductName,
    string ItemRole,
    string UnitShortName,
    Guid? RecipeId,
    string? RecipeCode,
    decimal DemandQty,
    decimal StockUsedQty,
    decimal ToProduceQty,
    int Depth,
    int SortOrder);

public sealed record MaterialRequirementSummaryDto(
    decimal TotalOrderedQty,
    decimal ReadyInStockQty,
    decimal ToProduceQty,
    int TotalMaterialsCount,
    int MaterialsShortCount);

public sealed record CalculateMaterialRequirementRequest(
    [Required] Guid SalesOrderId,
    [Required] Guid WarehouseId,
    bool UseFinishedStock = true,
    bool UseSemiFinishedStock = true,
    bool UseMaterialStock = true,
    bool CountOpenPOs = true);

public sealed record CalculateMaterialRequirementResponse(
    Guid SalesOrderId,
    string SalesOrderNumber,
    Guid WarehouseId,
    string WarehouseName,
    MaterialRequirementSummaryDto Summary,
    List<MaterialRequirementBreakdownNodeDto> BreakdownNodes,
    List<MaterialRequirementItemDto> Items);

public sealed record SaveMaterialRequirementRequest(
    [Required] Guid SalesOrderId,
    [Required] Guid WarehouseId,
    [Required] DateTime RequirementDate,
    [MaxLength(250)] string? Reference,
    bool UseFinishedStock = true,
    bool UseSemiFinishedStock = true,
    bool UseMaterialStock = true,
    bool CountOpenPOs = true);

public sealed record MaterialRequirementResponse(
    Guid Id,
    string RequirementNumber,
    DateTime RequirementDate,
    string? Reference,
    string Status,
    Guid SalesOrderId,
    string SalesOrderNumber,
    string CustomerName,
    Guid WarehouseId,
    string WarehouseName,
    bool UseFinishedStock,
    bool UseSemiFinishedStock,
    bool UseMaterialStock,
    bool CountOpenPOs,
    MaterialRequirementSummaryDto Summary,
    List<MaterialRequirementBreakdownNodeDto> BreakdownNodes,
    List<MaterialRequirementItemDto> Items,
    DateTime CreatedAt,
    string CreatedBy,
    DateTime? UpdatedAt,
    string? UpdatedBy);

public sealed record ConfirmMaterialRequirementResponse(
    bool RequiresReconfirmation,
    string? ReconfirmationReason,
    MaterialRequirementResponse? Requirement,
    CalculateMaterialRequirementResponse? UpdatedCalculation);
