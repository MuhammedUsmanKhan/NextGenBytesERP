using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.Products;
using Inv = NextGenBytes.ERP.Domain.Inventory.Inventory;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations;

public sealed class InventoryConfiguration : IEntityTypeConfiguration<Inv>
{
    public void Configure(EntityTypeBuilder<Inv> builder)
    {
        builder.ToTable("Inventories");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.QuantityOnHand)
            .HasColumnType("decimal(33,15)")
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(x => x.ReservedQuantity)
            .HasColumnType("decimal(33,15)")
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(x => x.AverageCost)
            .HasColumnType("decimal(18,4)")
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(x => x.MinStock)
            .HasColumnType("decimal(33,15)");

        builder.Property(x => x.MaxStock)
            .HasColumnType("decimal(33,15)");

        builder.Property(x => x.ReorderLevel)
            .HasColumnType("decimal(33,15)");

        builder.Property(x => x.UpdatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.RowVersion)
            .IsRowVersion();

        builder.HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Warehouse)
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ProductId, x.WarehouseId }).IsUnique();

        builder.Property(x => x.AvailableQuantity)
            .HasColumnType("decimal(34,15)")
            .HasComputedColumnSql("[QuantityOnHand] - [ReservedQuantity]");

        builder.HasQueryFilter(x => x.Product != null && !x.Product.IsDeleted);
    }
}
