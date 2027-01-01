using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Purchases.DTOs;

namespace NextGenBytes.ERP.Application.Purchases.Interfaces;

public interface IGoodsReceiptService
{
    Task<ApiResponse<PagedResponse<GoodsReceiptListDto>>> GetAllAsync(
        int page, int pageSize, string? search, Guid? warehouseId, DateTime? dateFrom, DateTime? dateTo);
    Task<ApiResponse<GoodsReceiptResponse>> GetByIdAsync(Guid id);
    Task<ApiResponse<GoodsReceiptPrintDto>> GetForPrintAsync(Guid id, string printedBy, string? ipAddress = null);
    Task<ApiResponse<string>> GetNextReceiptNumberAsync();
    Task<ApiResponse<List<EligiblePurchaseOrderDto>>> GetEligiblePurchaseOrdersAsync(Guid? vendorId, Guid? includePurchaseOrderId = null);
    Task<ApiResponse<DuplicateDcCheckDto>> CheckDuplicateDcAsync(Guid vendorId, string dcNumber, Guid? excludeGrnId = null);
    Task<ApiResponse<GoodsReceiptResponse>> CreateAsync(SaveGoodsReceiptRequest request, string createdBy, string? ipAddress = null);
    Task<ApiResponse<GoodsReceiptResponse>> UpdateAsync(Guid id, SaveGoodsReceiptRequest request, string updatedBy, string? ipAddress = null);
    Task<ApiResponse<bool>> DeleteAsync(Guid id, DeleteGoodsReceiptRequest? request, string deletedBy, string? ipAddress = null);
}
