using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Production;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations;

public sealed class ItemRecipeItemConfiguration : IEntityTypeConfiguration<ItemRecipeItem>
{
    public void Configure(EntityTypeBuilder<ItemRecipeItem> builder)
    {
        builder.ToTable("ItemRecipeItems");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Description)
            .HasMaxLength(500);

        builder.Property(x => x.Quantity)
            .HasColumnType("decimal(33,15)")
            .IsRequired();

        builder.Property(x => x.Wastage)
            .HasColumnType("decimal(33,15)")
            .IsRequired()
            .HasDefaultValue(0m);

        builder.Property(x => x.SortOrder)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.CreatedBy)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.UpdatedBy)
            .HasMaxLength(256);

        builder.HasOne(x => x.ItemRecipe)
            .WithMany(r => r.Items)
            .HasForeignKey(x => x.ItemRecipeId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Item)
            .WithMany()
            .HasForeignKey(x => x.ItemId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ItemRecipeId, x.ItemId }).IsUnique();
    }
}
