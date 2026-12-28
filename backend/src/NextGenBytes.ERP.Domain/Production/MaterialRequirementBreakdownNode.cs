using NextGenBytes.ERP.Domain.Products;

namespace NextGenBytes.ERP.Domain.Production;

public sealed class MaterialRequirementBreakdownNode
{
    public Guid Id { get; set; }

    public Guid MaterialRequirementId { get; set; }
    public MaterialRequirement MaterialRequirement { get; set; } = null!;

    public Guid? ParentNodeId { get; set; }
    public MaterialRequirementBreakdownNode? ParentNode { get; set; }

    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public Guid? RecipeId { get; set; }
    public ItemRecipe? Recipe { get; set; }
    public string? RecipeCode { get; set; }

    public decimal DemandQty { get; set; }
    public decimal StockUsedQty { get; set; }
    public decimal ToProduceQty { get; set; }
    public int Depth { get; set; }
    public int SortOrder { get; set; }

    public ICollection<MaterialRequirementBreakdownNode> Children { get; set; } = [];
}
