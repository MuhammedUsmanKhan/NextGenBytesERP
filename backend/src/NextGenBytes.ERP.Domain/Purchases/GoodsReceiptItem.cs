using NextGenBytes.ERP.Domain.Products;

namespace NextGenBytes.ERP.Domain.Purchases;

public sealed class GoodsReceiptItem
{
    public Guid Id { get; set; }

    public Guid GoodsReceiptId { get; set; }
    public GoodsReceipt GoodsReceipt { get; set; } = null!;

    public Guid PurchaseOrderItemId { get; set; }
    public PurchaseOrderItem PurchaseOrderItem { get; set; } = null!;

    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public string? Description { get; set; }
    public string? LotNumber { get; set; }
    public int SortOrder { get; set; }

    public decimal ReceivedQuantity { get; set; }
    public decimal UnitPrice { get; set; }

    public decimal PreviousQuantityOnHand { get; set; }
    public decimal PreviousAverageCost { get; set; }

    public ICollection<GoodsReceiptClaimAllocation> ClaimAllocations { get; set; } = new List<GoodsReceiptClaimAllocation>();
}
