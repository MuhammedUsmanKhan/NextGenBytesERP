using NextGenBytes.ERP.Domain.Products;

namespace NextGenBytes.ERP.Domain.Production;

public sealed class MaterialRequirementItem
{
    public Guid Id { get; set; }

    public Guid MaterialRequirementId { get; set; }
    public MaterialRequirement MaterialRequirement { get; set; } = null!;

    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public string ItemRole { get; set; } = string.Empty;
    public decimal RequiredQty { get; set; }
    public decimal RoundedRequiredQty { get; set; }
    public decimal AvailableStockQty { get; set; }
    public decimal ReservedFromStockQty { get; set; }
    public decimal OnOrderFreeQty { get; set; }
    public decimal ToBuyQty { get; set; }
    public int SortOrder { get; set; }
}
