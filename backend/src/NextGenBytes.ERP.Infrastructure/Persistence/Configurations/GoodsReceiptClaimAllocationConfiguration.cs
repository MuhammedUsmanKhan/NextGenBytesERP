using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Purchases;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations;

public sealed class GoodsReceiptClaimAllocationConfiguration : IEntityTypeConfiguration<GoodsReceiptClaimAllocation>
{
    public void Configure(EntityTypeBuilder<GoodsReceiptClaimAllocation> builder)
    {
        builder.ToTable("GoodsReceiptClaimAllocations");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Quantity)
            .HasColumnType("decimal(33,15)")
            .IsRequired();

        builder.HasOne(x => x.GoodsReceiptItem)
            .WithMany(i => i.ClaimAllocations)
            .HasForeignKey(x => x.GoodsReceiptItemId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.PurchaseOrderClaim)
            .WithMany()
            .HasForeignKey(x => x.PurchaseOrderClaimId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.GoodsReceiptItemId);
        builder.HasIndex(x => x.PurchaseOrderClaimId);
        builder.HasIndex(x => x.StockReservationId);
    }
}
