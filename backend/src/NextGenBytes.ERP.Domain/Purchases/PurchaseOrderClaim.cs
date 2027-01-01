using NextGenBytes.ERP.Domain.Production;

namespace NextGenBytes.ERP.Domain.Purchases;

public sealed class PurchaseOrderClaim
{
    public Guid Id { get; set; }

    public Guid PurchaseOrderItemId { get; set; }
    public PurchaseOrderItem PurchaseOrderItem { get; set; } = null!;

    public Guid MaterialRequirementId { get; set; }
    public MaterialRequirement MaterialRequirement { get; set; } = null!;

    public Guid MaterialRequirementItemId { get; set; }
    public MaterialRequirementItem MaterialRequirementItem { get; set; } = null!;

    public decimal ClaimedQuantity { get; set; }
    public decimal ConvertedToReservationQty { get; set; }
    public string Status { get; set; } = "Active";

    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
