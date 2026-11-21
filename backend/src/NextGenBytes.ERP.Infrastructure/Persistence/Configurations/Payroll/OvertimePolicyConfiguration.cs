using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Payroll;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations.Payroll;

public sealed class OvertimePolicyConfiguration : IEntityTypeConfiguration<OvertimePolicy>
{
    public void Configure(EntityTypeBuilder<OvertimePolicy> builder)
    {
        builder.ToTable("OvertimePolicies");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.Description)
            .HasMaxLength(500);

        builder.Property(x => x.Mode)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.RoundingMethod)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.CalculationBase)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.CompensationType)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.DayTypeRulesJson)
            .IsRequired()
            .HasMaxLength(4000);

        builder.Property(x => x.TargetCategory)
            .HasMaxLength(50);

        builder.Property(x => x.NormalMultiplier)
            .HasPrecision(4, 2);

        builder.Property(x => x.WeekendMultiplier)
            .HasPrecision(4, 2);

        builder.Property(x => x.HolidayMultiplier)
            .HasPrecision(4, 2);

        builder.Property(x => x.SpecialMultiplier)
            .HasPrecision(4, 2);

        builder.Property(x => x.CreatedBy)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.UpdatedBy)
            .HasMaxLength(100);

        builder.HasIndex(x => x.Name).IsUnique();
        builder.HasIndex(x => x.IsActive);
        builder.HasIndex(x => x.IsCompanyDefault);
        builder.HasIndex(x => x.TargetCategory);
    }
}
