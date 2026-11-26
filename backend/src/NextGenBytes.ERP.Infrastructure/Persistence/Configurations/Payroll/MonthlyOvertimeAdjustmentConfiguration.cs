using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Payroll;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations.Payroll;

public sealed class MonthlyOvertimeAdjustmentConfiguration : IEntityTypeConfiguration<MonthlyOvertimeAdjustment>
{
    public void Configure(EntityTypeBuilder<MonthlyOvertimeAdjustment> builder)
    {
        builder.ToTable("MonthlyOvertimeAdjustments");

        builder.HasKey(x => x.Id);

        builder.HasOne(x => x.Employee)
            .WithMany(e => e.MonthlyOvertimeAdjustments)
            .HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.MonthYear)
            .IsRequired()
            .HasMaxLength(7);

        builder.Property(x => x.Type)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.OvertimeRateType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(x => x.CalculationBase)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(x => x.MultiplierSnapshot)
            .HasPrecision(4, 2);

        builder.Property(x => x.HourlyRateSnapshot)
            .HasPrecision(18, 4);

        builder.Property(x => x.AdjustmentAmount)
            .HasPrecision(18, 2);

        builder.Property(x => x.Reason)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(x => x.CreatedBy)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.ApprovedBy)
            .HasMaxLength(100);

        builder.HasQueryFilter(x => !x.Employee.IsDeleted);

        builder.HasIndex(x => new { x.EmployeeId, x.MonthYear });
        builder.HasIndex(x => new { x.MonthYear, x.Status });
        builder.HasIndex(x => x.Status);
    }
}
