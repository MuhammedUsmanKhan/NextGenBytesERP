using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Purchases.DTOs;

namespace NextGenBytes.ERP.Application.Purchases.Interfaces;

public interface IPurchaseOrderService
{
    Task<ApiResponse<PagedResponse<PurchaseOrderListDto>>> GetAllAsync(
        int page, int pageSize, string? search, string? status, Guid? vendorId);
    Task<ApiResponse<PurchaseOrderResponse>> GetByIdAsync(Guid id);
    Task<ApiResponse<string>> GetNextOrderNumberAsync();
    Task<ApiResponse<List<BomOptionDto>>> GetBomOptionsAsync(Guid? warehouseId);
    Task<ApiResponse<List<BomItemDto>>> GetBomItemsAsync(Guid materialRequirementId, Guid? excludePurchaseOrderId = null);
    Task<ApiResponse<PurchaseOrderResponse>> CreateDraftAsync(SavePurchaseOrderRequest request, string createdBy);
    Task<ApiResponse<PurchaseOrderResponse>> UpdateDraftAsync(Guid id, SavePurchaseOrderRequest request, string updatedBy);
    Task<ApiResponse<PurchaseOrderResponse>> ApproveAsync(Guid id, string approvedBy);
    Task<ApiResponse<PurchaseOrderResponse>> ReceiveAsync(Guid id, ReceivePurchaseOrderRequest request, string receivedBy);
    Task<ApiResponse<PurchaseOrderResponse>> ShortCloseAsync(Guid id, ShortClosePurchaseOrderRequest request, string shortClosedBy);
    Task<ApiResponse<PurchaseOrderResponse>> CancelAsync(Guid id, string cancelledBy);
    Task<ApiResponse<bool>> DeleteDraftAsync(Guid id, string deletedBy);
}
