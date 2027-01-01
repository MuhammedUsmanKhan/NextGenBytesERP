using NextGenBytes.ERP.Domain.Definitions;

namespace NextGenBytes.ERP.Domain.Purchases;

public sealed class GoodsReceipt
{
    public Guid Id { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;

    public Guid PurchaseOrderId { get; set; }
    public PurchaseOrder PurchaseOrder { get; set; } = null!;

    public Guid VendorId { get; set; }
    public Vendor Vendor { get; set; } = null!;
    public string? VendorAddress { get; set; }

    public Guid WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;

    public DateTime ReceiptDate { get; set; }
    public string DcNumber { get; set; } = string.Empty;
    public string? VehicleNumber { get; set; }
    public string? ContainerNumber { get; set; }
    public string? SealNumber { get; set; }
    public string? Remarks { get; set; }

    public string Status { get; set; } = "Received";
    public bool IsInvoiced { get; set; }

    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }
    public string? DeleteReason { get; set; }

    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public ICollection<GoodsReceiptItem> Items { get; set; } = new List<GoodsReceiptItem>();
}
