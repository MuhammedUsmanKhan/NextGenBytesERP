using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Production;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations;

public sealed class MaterialRequirementItemConfiguration : IEntityTypeConfiguration<MaterialRequirementItem>
{
    public void Configure(EntityTypeBuilder<MaterialRequirementItem> builder)
    {
        builder.ToTable("MaterialRequirementItems");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ItemRole)
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(x => x.RequiredQty)
            .HasColumnType("decimal(33,15)")
            .IsRequired();

        builder.Property(x => x.RoundedRequiredQty)
            .HasColumnType("decimal(33,15)")
            .IsRequired();

        builder.Property(x => x.AvailableStockQty)
            .HasColumnType("decimal(33,15)")
            .IsRequired();

        builder.Property(x => x.ReservedFromStockQty)
            .HasColumnType("decimal(33,15)")
            .IsRequired();

        builder.Property(x => x.OnOrderFreeQty)
            .HasColumnType("decimal(33,15)")
            .IsRequired();

        builder.Property(x => x.ToBuyQty)
            .HasColumnType("decimal(33,15)")
            .IsRequired();

        builder.Property(x => x.SortOrder)
            .IsRequired();

        builder.HasOne(x => x.MaterialRequirement)
            .WithMany(r => r.Items)
            .HasForeignKey(x => x.MaterialRequirementId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.MaterialRequirementId, x.SortOrder });
    }
}
