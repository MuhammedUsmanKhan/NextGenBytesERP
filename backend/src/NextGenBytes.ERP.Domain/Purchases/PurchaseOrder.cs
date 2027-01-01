using NextGenBytes.ERP.Domain.Definitions;

namespace NextGenBytes.ERP.Domain.Purchases;

public sealed class PurchaseOrder
{
    public Guid Id { get; set; }
    public string PurchaseOrderNumber { get; set; } = string.Empty;

    public Guid VendorId { get; set; }
    public Vendor Vendor { get; set; } = null!;
    public string? VendorAddress { get; set; }

    public Guid WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;

    public DateTime OrderDate { get; set; }
    public DateTime? ExpectedDeliveryDate { get; set; }
    public string? PaymentTerms { get; set; }
    public string? Reference { get; set; }
    public string? Remarks { get; set; }

    public string Status { get; set; } = "Draft";
    public decimal TotalAmount { get; set; }

    public bool IsShortClosed { get; set; }
    public string? ShortCloseReason { get; set; }
    public DateTime? ShortClosedAt { get; set; }
    public string? ShortClosedBy { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public ICollection<PurchaseOrderItem> Items { get; set; } = new List<PurchaseOrderItem>();
    public ICollection<GoodsReceipt> GoodsReceipts { get; set; } = new List<GoodsReceipt>();
}
