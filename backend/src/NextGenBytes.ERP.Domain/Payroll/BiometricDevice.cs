using NextGenBytes.ERP.Domain.Payroll.Enums;

namespace NextGenBytes.ERP.Domain.Payroll;

public sealed class BiometricDevice
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Main Gate K40";
    public string IpAddress { get; set; } = "192.168.1.201";
    public int Port { get; set; } = 4370;
    public int CommKey { get; set; } = 0;
    public string? SerialNumber { get; set; }
    public string DeviceModel { get; set; } = "ZKTeco K40";
    public string? FirmwareVersion { get; set; }
    public bool IsActive { get; set; } = true;
    public BiometricDeviceStatus Status { get; set; } = BiometricDeviceStatus.Offline;
    public DateTime? LastPingAt { get; set; }
    public DateTime? LastSyncAt { get; set; }
    public int SyncIntervalSeconds { get; set; } = 30;
    public string? LastError { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}
