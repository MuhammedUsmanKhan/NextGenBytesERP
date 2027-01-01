using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Purchases;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations;

public sealed class PurchaseOrderClaimConfiguration : IEntityTypeConfiguration<PurchaseOrderClaim>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderClaim> builder)
    {
        builder.ToTable("PurchaseOrderClaims");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ClaimedQuantity)
            .HasColumnType("decimal(33,15)")
            .IsRequired();

        builder.Property(x => x.ConvertedToReservationQty)
            .HasColumnType("decimal(33,15)")
            .IsRequired()
            .HasDefaultValue(0m);

        builder.Property(x => x.Status)
            .HasMaxLength(20)
            .IsRequired()
            .HasDefaultValue("Active");

        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.CreatedBy)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.UpdatedBy)
            .HasMaxLength(256);

        builder.Property(x => x.RowVersion)
            .IsRowVersion();

        builder.HasOne(x => x.PurchaseOrderItem)
            .WithMany(i => i.Claims)
            .HasForeignKey(x => x.PurchaseOrderItemId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.MaterialRequirement)
            .WithMany()
            .HasForeignKey(x => x.MaterialRequirementId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.MaterialRequirementItem)
            .WithMany()
            .HasForeignKey(x => x.MaterialRequirementItemId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PurchaseOrderItemId, x.Status });
        builder.HasIndex(x => new { x.MaterialRequirementId, x.Status });
    }
}
