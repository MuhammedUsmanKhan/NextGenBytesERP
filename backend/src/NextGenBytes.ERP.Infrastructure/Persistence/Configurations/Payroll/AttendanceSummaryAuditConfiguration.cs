using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Payroll;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations.Payroll;

public sealed class AttendanceSummaryAuditConfiguration : IEntityTypeConfiguration<AttendanceSummaryAudit>
{
    public void Configure(EntityTypeBuilder<AttendanceSummaryAudit> builder)
    {
        builder.ToTable("AttendanceSummaryAudits");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Action)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.Field)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.OldValue)
            .HasMaxLength(500);

        builder.Property(x => x.NewValue)
            .HasMaxLength(500);

        builder.Property(x => x.UserId)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.Reason)
            .HasMaxLength(1000);

        builder.Property(x => x.Timestamp)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.HasOne(x => x.Summary)
            .WithMany()
            .HasForeignKey(x => x.SummaryId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.SummaryId);
        builder.HasIndex(x => x.Timestamp);
    }
}

