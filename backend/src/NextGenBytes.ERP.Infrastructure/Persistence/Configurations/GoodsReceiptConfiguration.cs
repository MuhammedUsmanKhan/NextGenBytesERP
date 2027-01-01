using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Purchases;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations;

public sealed class GoodsReceiptConfiguration : IEntityTypeConfiguration<GoodsReceipt>
{
    public void Configure(EntityTypeBuilder<GoodsReceipt> builder)
    {
        builder.ToTable("GoodsReceipts");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ReceiptNumber)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.VendorAddress)
            .HasMaxLength(500);

        builder.Property(x => x.ReceiptDate)
            .IsRequired();

        builder.Property(x => x.DcNumber)
            .HasMaxLength(100)
            .IsRequired()
            .HasDefaultValue("");

        builder.Property(x => x.VehicleNumber)
            .HasMaxLength(50);

        builder.Property(x => x.ContainerNumber)
            .HasMaxLength(50);

        builder.Property(x => x.SealNumber)
            .HasMaxLength(50);

        builder.Property(x => x.Remarks)
            .HasMaxLength(500);

        builder.Property(x => x.Status)
            .HasMaxLength(30)
            .IsRequired()
            .HasDefaultValue("Received");

        builder.Property(x => x.DeletedBy)
            .HasMaxLength(256);

        builder.Property(x => x.DeleteReason)
            .HasMaxLength(500);

        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.CreatedBy)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.UpdatedBy)
            .HasMaxLength(256);

        builder.Property(x => x.RowVersion)
            .IsRowVersion();

        builder.HasOne(x => x.PurchaseOrder)
            .WithMany(po => po.GoodsReceipts)
            .HasForeignKey(x => x.PurchaseOrderId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Vendor)
            .WithMany()
            .HasForeignKey(x => x.VendorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Warehouse)
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.ReceiptNumber).IsUnique();
        builder.HasIndex(x => x.PurchaseOrderId);
        builder.HasIndex(x => new { x.VendorId, x.DcNumber });

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
