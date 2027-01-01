using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Purchases;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations;

public sealed class GoodsReceiptItemConfiguration : IEntityTypeConfiguration<GoodsReceiptItem>
{
    public void Configure(EntityTypeBuilder<GoodsReceiptItem> builder)
    {
        builder.ToTable("GoodsReceiptItems");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Description)
            .HasMaxLength(500);

        builder.Property(x => x.LotNumber)
            .HasMaxLength(100);

        builder.Property(x => x.SortOrder)
            .IsRequired();

        builder.Property(x => x.ReceivedQuantity)
            .HasColumnType("decimal(33,15)")
            .IsRequired();

        builder.Property(x => x.UnitPrice)
            .HasColumnType("decimal(18,4)")
            .IsRequired()
            .HasDefaultValue(0m);

        builder.Property(x => x.PreviousQuantityOnHand)
            .HasColumnType("decimal(33,15)")
            .IsRequired()
            .HasDefaultValue(0m);

        builder.Property(x => x.PreviousAverageCost)
            .HasColumnType("decimal(18,4)")
            .IsRequired()
            .HasDefaultValue(0m);

        builder.HasOne(x => x.GoodsReceipt)
            .WithMany(gr => gr.Items)
            .HasForeignKey(x => x.GoodsReceiptId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.PurchaseOrderItem)
            .WithMany()
            .HasForeignKey(x => x.PurchaseOrderItemId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasQueryFilter(x => !x.GoodsReceipt.IsDeleted);
    }
}
