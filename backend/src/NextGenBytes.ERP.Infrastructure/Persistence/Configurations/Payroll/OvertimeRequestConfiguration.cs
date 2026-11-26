using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Payroll;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations.Payroll;

public sealed class OvertimeRequestConfiguration : IEntityTypeConfiguration<OvertimeRequest>
{
    public void Configure(EntityTypeBuilder<OvertimeRequest> builder)
    {
        builder.ToTable("OvertimeRequests");

        builder.HasKey(x => x.Id);

        builder.HasOne(x => x.Employee)
            .WithMany(e => e.OvertimeRequests)
            .HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.DailyAttendance)
            .WithMany(d => d.OvertimeRequests)
            .HasForeignKey(x => x.DailyAttendanceId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Property(x => x.Status)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.AppliedMultiplier)
            .HasPrecision(4, 2);

        builder.Property(x => x.OvertimeRateType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(x => x.RequestReason)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(x => x.RequestedBy)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.ApprovedBy)
            .HasMaxLength(100);

        builder.Property(x => x.RejectionReason)
            .HasMaxLength(500);

        builder.HasQueryFilter(x => !x.Employee.IsDeleted);

        builder.HasIndex(x => new { x.EmployeeId, x.WorkDate });
        builder.HasIndex(x => new { x.WorkDate, x.Status });
        builder.HasIndex(x => x.Status);
    }
}
