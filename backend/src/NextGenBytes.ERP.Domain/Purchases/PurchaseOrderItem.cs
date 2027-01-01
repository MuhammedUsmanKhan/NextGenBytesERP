using NextGenBytes.ERP.Domain.Production;
using NextGenBytes.ERP.Domain.Products;

namespace NextGenBytes.ERP.Domain.Purchases;

public sealed class PurchaseOrderItem
{
    public Guid Id { get; set; }

    public Guid PurchaseOrderId { get; set; }
    public PurchaseOrder PurchaseOrder { get; set; } = null!;

    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public Guid? MaterialRequirementItemId { get; set; }
    public MaterialRequirementItem? MaterialRequirementItem { get; set; }

    public DateTime? DeliveryDate { get; set; }
    public string? Description { get; set; }

    public decimal OrderedQuantity { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineAmount { get; set; }
    public int SortOrder { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public ICollection<PurchaseOrderClaim> Claims { get; set; } = new List<PurchaseOrderClaim>();
}
