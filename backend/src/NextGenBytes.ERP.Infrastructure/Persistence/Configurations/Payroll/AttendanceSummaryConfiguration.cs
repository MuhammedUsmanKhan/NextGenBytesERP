using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Payroll;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations.Payroll;

public sealed class AttendanceSummaryConfiguration : IEntityTypeConfiguration<AttendanceSummary>
{
    public void Configure(EntityTypeBuilder<AttendanceSummary> builder)
    {
        builder.ToTable("AttendanceSummaries");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.MonthYear)
            .HasMaxLength(7)
            .IsRequired();

        builder.Property(x => x.DaysPresent)
            .HasPrecision(5, 2)
            .HasDefaultValue(0m);

        builder.Property(x => x.AbsentDays)
            .HasPrecision(5, 2)
            .HasDefaultValue(0m);

        builder.Property(x => x.WeeklyOffDays)
            .HasDefaultValue(0);

        builder.Property(x => x.HolidayDays)
            .HasDefaultValue(0);

        builder.Property(x => x.TotalPayableDays)
            .HasPrecision(5, 2)
            .HasDefaultValue(0m);

        builder.Property(x => x.TotalCalendarDays)
            .HasDefaultValue(0);

        builder.Property(x => x.OvertimeHours)
            .HasPrecision(5, 2)
            .HasDefaultValue(0m);

        builder.Property(x => x.UnauthorizedAbsenceMinutes)
            .HasDefaultValue(0);

        builder.Property(x => x.AuthorizedPaidAbsenceMinutes)
            .HasDefaultValue(0);

        builder.Property(x => x.TotalPayableMinutes)
            .HasDefaultValue(0);

        // Rate-Aware Overtime Extensions
        builder.Property(x => x.OvertimeRateBreakdownJson)
            .HasColumnType("nvarchar(max)")
            .HasDefaultValue("[]");

        builder.Property(x => x.ApprovedAdjustmentsOvertimeMinutes)
            .HasDefaultValue(0);

        builder.Property(x => x.ApprovedAdjustmentsOvertimeAmount)
            .HasPrecision(18, 2)
            .HasDefaultValue(0m);

        builder.Property(x => x.FinalPayableOvertimeAmount)
            .HasPrecision(18, 2)
            .HasDefaultValue(0m);

        // Override & Concurrency configuration
        builder.Property(x => x.IsManualOverride)
            .HasDefaultValue(false);

        builder.Property(x => x.OverriddenFields)
            .HasMaxLength(1000)
            .HasDefaultValue("[]");

        builder.Property(x => x.OverrideReason)
            .HasMaxLength(1000);

        builder.Property(x => x.OverriddenBy)
            .HasMaxLength(256);

        builder.Property(x => x.OriginalBiometricValues)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.LatestBiometricValues)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.RowVersion)
            .IsRowVersion();

        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.CreatedBy)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.UpdatedBy)
            .HasMaxLength(256);

        builder.HasOne(x => x.Employee)
            .WithMany(e => e.AttendanceSummaries)
            .HasForeignKey(x => x.EmployeeId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.EmployeeId, x.MonthYear }).IsUnique();
        builder.HasIndex(x => new { x.MonthYear, x.IsManualOverride });
        builder.HasIndex(x => new { x.MonthYear, x.PendingOvertimeMinutes });
    }
}
