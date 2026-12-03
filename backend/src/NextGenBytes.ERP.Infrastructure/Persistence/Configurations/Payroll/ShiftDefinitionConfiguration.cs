using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Payroll;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations.Payroll;

public sealed class ShiftDefinitionConfiguration : IEntityTypeConfiguration<ShiftDefinition>
{
    public void Configure(EntityTypeBuilder<ShiftDefinition> builder)
    {
        builder.ToTable("ShiftDefinitions");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.ShiftDurationMinutes)
            .IsRequired()
            .HasDefaultValue(540);

        builder.Property(x => x.GraceLateMinutes)
            .IsRequired(false);

        builder.Property(x => x.GraceMode)
            .HasConversion<int>()
            .IsRequired(false);

        builder.Property(x => x.IsOvernightShift)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.EarlyArrivalMarginMinutes)
            .IsRequired()
            .HasDefaultValue(120);

        builder.Property(x => x.LateArrivalMarginMinutes)
            .IsRequired()
            .HasDefaultValue(120);

        builder.Property(x => x.EarlyDepartureMarginMinutes)
            .IsRequired()
            .HasDefaultValue(120);

        builder.Property(x => x.MaxOvertimeMarginMinutes)
            .IsRequired()
            .HasDefaultValue(360);

        builder.Property(x => x.BreakStart)
            .IsRequired(false);

        builder.Property(x => x.BreakEnd)
            .IsRequired(false);

        builder.Property(x => x.IsBreakPaid)
            .IsRequired(false);

        builder.Property(x => x.BreakByDayJson)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(x => x.IsActive)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.CreatedBy)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.UpdatedBy)
            .HasMaxLength(256);

        builder.HasOne(x => x.Department)
            .WithMany()
            .HasForeignKey(x => x.DepartmentId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

