namespace NextGenBytes.ERP.Domain.Purchases;

public sealed class GoodsReceiptClaimAllocation
{
    public Guid Id { get; set; }

    public Guid GoodsReceiptItemId { get; set; }
    public GoodsReceiptItem GoodsReceiptItem { get; set; } = null!;

    public Guid PurchaseOrderClaimId { get; set; }
    public PurchaseOrderClaim PurchaseOrderClaim { get; set; } = null!;

    public Guid StockReservationId { get; set; }

    public decimal Quantity { get; set; }
}
