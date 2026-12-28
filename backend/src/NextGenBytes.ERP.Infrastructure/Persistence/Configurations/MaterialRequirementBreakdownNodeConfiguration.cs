using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Production;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations;

public sealed class MaterialRequirementBreakdownNodeConfiguration : IEntityTypeConfiguration<MaterialRequirementBreakdownNode>
{
    public void Configure(EntityTypeBuilder<MaterialRequirementBreakdownNode> builder)
    {
        builder.ToTable("MaterialRequirementBreakdownNodes");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.RecipeCode)
            .HasMaxLength(50);

        builder.Property(x => x.DemandQty)
            .HasColumnType("decimal(33,15)")
            .IsRequired();

        builder.Property(x => x.StockUsedQty)
            .HasColumnType("decimal(33,15)")
            .IsRequired();

        builder.Property(x => x.ToProduceQty)
            .HasColumnType("decimal(33,15)")
            .IsRequired();

        builder.Property(x => x.Depth)
            .IsRequired();

        builder.Property(x => x.SortOrder)
            .IsRequired();

        builder.HasOne(x => x.MaterialRequirement)
            .WithMany(r => r.BreakdownNodes)
            .HasForeignKey(x => x.MaterialRequirementId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ParentNode)
            .WithMany(p => p.Children)
            .HasForeignKey(x => x.ParentNodeId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Recipe)
            .WithMany()
            .HasForeignKey(x => x.RecipeId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.MaterialRequirementId, x.Depth, x.SortOrder });
    }
}
