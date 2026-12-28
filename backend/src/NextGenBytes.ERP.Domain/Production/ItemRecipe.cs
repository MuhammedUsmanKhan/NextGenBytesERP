using NextGenBytes.ERP.Domain.Products;

namespace NextGenBytes.ERP.Domain.Production;

public sealed class ItemRecipe
{
    public Guid Id { get; set; }
    public string RecipeCode { get; set; } = string.Empty;

    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public string Status { get; set; } = "Draft";

    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public ICollection<ItemRecipeItem> Items { get; set; } = [];
}
