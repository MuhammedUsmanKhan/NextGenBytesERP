using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Purchases;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations;

public sealed class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
{
    public void Configure(EntityTypeBuilder<PurchaseOrder> builder)
    {
        builder.ToTable("PurchaseOrders");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.PurchaseOrderNumber)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.VendorAddress)
            .HasMaxLength(500);

        builder.Property(x => x.OrderDate)
            .IsRequired();

        builder.Property(x => x.PaymentTerms)
            .HasMaxLength(100);

        builder.Property(x => x.Reference)
            .HasMaxLength(250);

        builder.Property(x => x.Remarks)
            .HasMaxLength(1000);

        builder.Property(x => x.Status)
            .HasMaxLength(30)
            .IsRequired()
            .HasDefaultValue("Draft");

        builder.Property(x => x.TotalAmount)
            .HasColumnType("decimal(18,4)")
            .IsRequired()
            .HasDefaultValue(0m);

        builder.Property(x => x.ShortCloseReason)
            .HasMaxLength(500);

        builder.Property(x => x.ShortClosedBy)
            .HasMaxLength(256);

        builder.Property(x => x.RowVersion)
            .IsRowVersion();

        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.CreatedBy)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.UpdatedBy)
            .HasMaxLength(256);

        builder.HasOne(x => x.Vendor)
            .WithMany()
            .HasForeignKey(x => x.VendorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Warehouse)
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.PurchaseOrderNumber).IsUnique();
        builder.HasIndex(x => new { x.Status, x.WarehouseId });
        builder.HasIndex(x => x.VendorId);

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
