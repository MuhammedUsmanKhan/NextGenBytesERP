using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.Products;

namespace NextGenBytes.ERP.Domain.Production;

public sealed class StockReservation
{
    public Guid Id { get; set; }

    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public Guid WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;

    public string ReferenceType { get; set; } = "MaterialRequirement";
    public Guid ReferenceId { get; set; }

    public decimal ReservedQuantity { get; set; }
    public string Status { get; set; } = "Active";

    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? ReleasedAt { get; set; }
    public string? ReleasedBy { get; set; }
}
