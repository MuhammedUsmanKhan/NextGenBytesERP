using NextGenBytes.ERP.Domain.Products;

namespace NextGenBytes.ERP.Domain.Production;

public sealed class ItemRecipeItem
{
    public Guid Id { get; set; }

    public Guid ItemRecipeId { get; set; }
    public ItemRecipe ItemRecipe { get; set; } = null!;

    public Guid ItemId { get; set; }
    public Product Item { get; set; } = null!;

    public string? Description { get; set; }
    public decimal Quantity { get; set; }
    public decimal Wastage { get; set; }
    public int SortOrder { get; set; }

    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}
