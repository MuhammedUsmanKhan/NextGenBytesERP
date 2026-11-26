using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Infrastructure.Persistence.Configurations.Payroll;

public sealed class BiometricDeviceConfiguration : IEntityTypeConfiguration<BiometricDevice>
{
    public void Configure(EntityTypeBuilder<BiometricDevice> builder)
    {
        builder.ToTable("BiometricDevices");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.IpAddress)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.Port)
            .HasDefaultValue(4370);

        builder.Property(x => x.CommKey)
            .HasDefaultValue(0);

        builder.Property(x => x.SerialNumber)
            .HasMaxLength(100);

        builder.Property(x => x.DeviceModel)
            .HasMaxLength(100)
            .HasDefaultValue("ZKTeco K40");

        builder.Property(x => x.FirmwareVersion)
            .HasMaxLength(100);

        builder.Property(x => x.Status)
            .HasConversion<int>()
            .HasDefaultValue(BiometricDeviceStatus.Offline);

        builder.Property(x => x.IsActive)
            .HasDefaultValue(true);

        builder.Property(x => x.SyncIntervalSeconds)
            .HasDefaultValue(30);

        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.CreatedBy)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.UpdatedBy)
            .HasMaxLength(256);

        builder.HasIndex(x => new { x.IsActive, x.Status });
    }
}
