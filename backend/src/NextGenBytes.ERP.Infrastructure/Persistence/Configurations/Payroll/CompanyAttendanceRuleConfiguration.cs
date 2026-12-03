using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations.Payroll;

public sealed class CompanyAttendanceRuleConfiguration : IEntityTypeConfiguration<CompanyAttendanceRule>
{
    public void Configure(EntityTypeBuilder<CompanyAttendanceRule> builder)
    {
        builder.ToTable("CompanyAttendanceRules");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.GraceLateMinutes)
            .IsRequired()
            .HasDefaultValue(10);

        builder.Property(x => x.GraceMode)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.DuplicateScanWindowSeconds)
            .HasDefaultValue(60);

        builder.Property(x => x.MaxShiftHours)
            .HasDefaultValue(14);

        builder.Property(x => x.OvertimeThresholdMinutes)
            .HasDefaultValue(15);

        builder.Property(x => x.MorningCutoffTime)
            .HasDefaultValue(new TimeOnly(12, 0));

        builder.Property(x => x.EveningCutoffTime)
            .HasDefaultValue(new TimeOnly(16, 0));

        builder.Property(x => x.DefaultEarlyArrivalMarginMinutes)
            .IsRequired()
            .HasDefaultValue(120);

        builder.Property(x => x.DefaultLateArrivalMarginMinutes)
            .IsRequired()
            .HasDefaultValue(120);

        builder.Property(x => x.DefaultEarlyDepartureMarginMinutes)
            .IsRequired()
            .HasDefaultValue(120);

        builder.Property(x => x.DefaultMaxOvertimeMarginMinutes)
            .IsRequired()
            .HasDefaultValue(360);

        builder.Property(x => x.DeviceGapThresholdPercentage)
            .HasPrecision(5, 2)
            .HasDefaultValue(50.0m);

        builder.Property(x => x.DefaultIsBreakPaid)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.DefaultBreakByDayJson)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(x => x.MidShiftAbsencePolicy)
            .HasConversion<int>()
            .IsRequired()
            .HasDefaultValue(AbsenceHandlingMode.RequireHrReview);

        builder.Property(x => x.EarlyLeavePolicy)
            .HasConversion<int>()
            .IsRequired()
            .HasDefaultValue(AbsenceHandlingMode.RequireHrReview);

        builder.Property(x => x.MinWorkSessionMinutes)
            .IsRequired()
            .HasDefaultValue(10);

        builder.Property(x => x.LivePollCurrentMonthOnly)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.LivePollLookbackDays)
            .IsRequired()
            .HasDefaultValue(3);

        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.CreatedBy)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.UpdatedBy)
            .HasMaxLength(256);
    }
}
