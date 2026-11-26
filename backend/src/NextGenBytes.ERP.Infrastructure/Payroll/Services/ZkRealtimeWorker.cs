using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NextGenBytes.ERP.Application.Payroll.Interfaces;
using NextGenBytes.ERP.Domain.Payroll.Enums;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services;

public sealed class ZkRealtimeWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ZkRealtimeWorker> _logger;
    private readonly Dictionary<Guid, DateTime> _lastDeviceSync = new();

    public ZkRealtimeWorker(IServiceProvider serviceProvider, ILogger<ZkRealtimeWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ZKTeco Real-Time Attendance Background Worker started.");

        // Initial delay to allow API and database initialization
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var zkClient = scope.ServiceProvider.GetRequiredService<IZkDeviceClient>();
                var ingestionService = scope.ServiceProvider.GetRequiredService<IZkRealtimeIngestionService>();
                var syncLockProvider = scope.ServiceProvider.GetRequiredService<IBiometricSyncLockProvider>();

                var activeDevices = await context.BiometricDevices
                    .Where(d => d.IsActive)
                    .ToListAsync(stoppingToken);

                var activeIds = activeDevices.Select(d => d.Id).ToHashSet();
                foreach (var staleId in _lastDeviceSync.Keys.Where(id => !activeIds.Contains(id)).ToList())
                {
                    _lastDeviceSync.Remove(staleId);
                }

                var now = DateTime.UtcNow;
                bool hasAuditableDeviceStateChange = false;
                var heartbeatOnlyDeviceIds = new List<Guid>();

                foreach (var device in activeDevices)
                {
                    // Honor per-device configured SyncIntervalSeconds (default 30s, minimum 5s)
                    int interval = Math.Max(5, device.SyncIntervalSeconds);
                    if (_lastDeviceSync.TryGetValue(device.Id, out var lastSync) && (now - lastSync).TotalSeconds < interval)
                    {
                        continue; // Not yet time to poll this specific device
                    }

                    var deviceLock = syncLockProvider.GetLock(device.Id);
                    if (!await deviceLock.WaitAsync(0, stoppingToken))
                    {
                        continue; // Skip when manual SyncNow is currently running for this device
                    }

                    _lastDeviceSync[device.Id] = now;

                    try
                    {
                        var punches = await zkClient.PullAttendanceLogsAsync(device.IpAddress, device.Port, device.CommKey, device.DeviceModel, stoppingToken);
                        bool wasAlreadyCleanOnline = device.Status == BiometricDeviceStatus.Online && string.IsNullOrEmpty(device.LastError);

                        int ingested = 0;
                        if (punches.Count > 0)
                        {
                            ingested = await ingestionService.IngestPunchesAsync(punches, device.Name, stoppingToken);
                        }

                        var utcNow = DateTime.UtcNow;
                        if (ingested > 0 || !wasAlreadyCleanOnline)
                        {
                            device.Status = BiometricDeviceStatus.Online;
                            device.LastPingAt = utcNow;
                            device.LastError = null;
                            if (ingested > 0)
                            {
                                device.LastSyncAt = utcNow;
                                _logger.LogInformation("Synced {Count} new punches from {DeviceName} ({Ip})", ingested, device.Name, device.IpAddress);
                            }

                            device.UpdatedAt = utcNow;
                            hasAuditableDeviceStateChange = true;
                        }
                        else if (context.Database.IsRelational())
                        {
                            heartbeatOnlyDeviceIds.Add(device.Id);
                        }
                        else
                        {
                            device.LastPingAt = utcNow;
                            device.UpdatedAt = utcNow;
                            hasAuditableDeviceStateChange = true;
                        }
                    }
                    catch (Exception devEx)
                    {
                        device.Status = BiometricDeviceStatus.Error;
                        device.LastError = devEx.Message;
                        device.UpdatedAt = DateTime.UtcNow;
                        hasAuditableDeviceStateChange = true;
                        _logger.LogWarning("ZKTeco sync failed for device {DeviceName} ({Ip}): {Msg}", device.Name, device.IpAddress, devEx.Message);
                    }
                    finally
                    {
                        deviceLock.Release();
                    }
                }

                if (heartbeatOnlyDeviceIds.Count > 0 && context.Database.IsRelational())
                {
                    var pingTimestamp = DateTime.UtcNow;
                    await context.BiometricDevices
                        .Where(d => heartbeatOnlyDeviceIds.Contains(d.Id))
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(d => d.LastPingAt, pingTimestamp)
                            .SetProperty(d => d.UpdatedAt, pingTimestamp), stoppingToken);
                }

                if (hasAuditableDeviceStateChange)
                {
                    await context.SaveChangesAsync(stoppingToken);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Unhandled exception in ZKTeco Real-Time Worker loop.");
            }

            try
            {
                // Tick every 5 seconds to evaluate device schedule intervals
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("ZKTeco Real-Time Attendance Background Worker stopped.");
    }
}
