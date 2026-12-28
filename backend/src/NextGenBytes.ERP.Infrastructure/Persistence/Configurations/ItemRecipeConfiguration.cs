using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Production;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations;

public sealed class ItemRecipeConfiguration : IEntityTypeConfiguration<ItemRecipe>
{
    public void Configure(EntityTypeBuilder<ItemRecipe> builder)
    {
        builder.ToTable("ItemRecipes");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.RecipeCode)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasMaxLength(20)
            .IsRequired()
            .HasDefaultValue("Draft");

        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.CreatedBy)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.UpdatedBy)
            .HasMaxLength(256);

        builder.HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.RecipeCode).IsUnique();

        builder.HasIndex(x => x.ProductId)
            .IsUnique()
            .HasDatabaseName("UX_ItemRecipes_ProductId_Active")
            .HasFilter("[Status] = 'Active' AND [IsDeleted] = 0");

        builder.HasIndex(x => new { x.Status, x.UpdatedAt });

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
