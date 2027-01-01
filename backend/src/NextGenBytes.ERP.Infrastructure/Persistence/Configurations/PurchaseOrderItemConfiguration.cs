using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Purchases;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations;

public sealed class PurchaseOrderItemConfiguration : IEntityTypeConfiguration<PurchaseOrderItem>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderItem> builder)
    {
        builder.ToTable("PurchaseOrderItems");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Description)
            .HasMaxLength(500);

        builder.Property(x => x.OrderedQuantity)
            .HasColumnType("decimal(33,15)")
            .IsRequired();

        builder.Property(x => x.ReceivedQuantity)
            .HasColumnType("decimal(33,15)")
            .IsRequired()
            .HasDefaultValue(0m);

        builder.Property(x => x.UnitPrice)
            .HasColumnType("decimal(18,4)")
            .IsRequired()
            .HasDefaultValue(0m);

        builder.Property(x => x.LineAmount)
            .HasColumnType("decimal(18,4)")
            .IsRequired()
            .HasDefaultValue(0m);

        builder.Property(x => x.SortOrder)
            .IsRequired();

        builder.Property(x => x.RowVersion)
            .IsRowVersion();

        builder.HasOne(x => x.PurchaseOrder)
            .WithMany(po => po.Items)
            .HasForeignKey(x => x.PurchaseOrderId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.MaterialRequirementItem)
            .WithMany()
            .HasForeignKey(x => x.MaterialRequirementItemId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PurchaseOrderId, x.SortOrder });
        builder.HasIndex(x => x.MaterialRequirementItemId);
        builder.HasIndex(x => x.ProductId);
    }
}
