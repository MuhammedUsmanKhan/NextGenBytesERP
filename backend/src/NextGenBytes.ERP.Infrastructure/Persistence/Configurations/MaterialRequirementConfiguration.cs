using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Production;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations;

public sealed class MaterialRequirementConfiguration : IEntityTypeConfiguration<MaterialRequirement>
{
    public void Configure(EntityTypeBuilder<MaterialRequirement> builder)
    {
        builder.ToTable("MaterialRequirements");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.RequirementNumber)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.RequirementDate)
            .IsRequired();

        builder.Property(x => x.Reference)
            .HasMaxLength(250);

        builder.Property(x => x.Status)
            .HasMaxLength(20)
            .IsRequired()
            .HasDefaultValue("Draft");

        builder.Property(x => x.RowVersion)
            .IsRowVersion();

        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.CreatedBy)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.UpdatedBy)
            .HasMaxLength(256);

        builder.HasOne(x => x.SalesOrder)
            .WithMany()
            .HasForeignKey(x => x.SalesOrderId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Warehouse)
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.RequirementNumber).IsUnique();

        builder.HasIndex(x => x.SalesOrderId)
            .IsUnique()
            .HasDatabaseName("UX_MaterialRequirements_SalesOrderId_Confirmed")
            .HasFilter("[Status] = 'Confirmed' AND [IsDeleted] = 0");

        builder.HasIndex(x => new { x.Status, x.RequirementDate });

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
