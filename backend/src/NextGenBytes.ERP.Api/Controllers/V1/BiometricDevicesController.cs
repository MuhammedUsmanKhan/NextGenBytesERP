using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Api.Authorization;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;
using NextGenBytes.ERP.Infrastructure.Payroll.Services;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.Api.Controllers.V1;

[ApiController]
[Route("api/v1/attendance/biometric/devices")]
[Authorize]
[ModuleGate("Payroll")]
public sealed class BiometricDevicesController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IZkDeviceClient _zkClient;
    private readonly IZkRealtimeIngestionService _ingestionService;
    private readonly IBiometricSyncLockProvider _syncLockProvider;
    private readonly bool _allowLoopback;

    public BiometricDevicesController(
        AppDbContext context,
        IZkDeviceClient zkClient,
        IZkRealtimeIngestionService ingestionService,
        IBiometricSyncLockProvider syncLockProvider,
        IHostEnvironment hostEnvironment)
    {
        _context = context;
        _zkClient = zkClient;
        _ingestionService = ingestionService;
        _syncLockProvider = syncLockProvider;
        _allowLoopback = hostEnvironment.IsDevelopment() || hostEnvironment.IsEnvironment("Testing");
    }

    private string CurrentUser => User.Identity?.Name ?? "system";

    [HttpGet]
    [RequirePermission("Payroll.View")]
    [EndpointSummary("Get all configured biometric devices")]
    public async Task<IActionResult> GetDevices(CancellationToken ct)
    {
        var devices = await _context.BiometricDevices
            .AsNoTracking()
            .OrderBy(d => d.Name)
            .Select(d => new BiometricDeviceDto
            {
                Id = d.Id,
                Name = d.Name,
                IpAddress = d.IpAddress,
                Port = d.Port,
                HasCommKey = d.CommKey != 0,
                SerialNumber = d.SerialNumber,
                DeviceModel = d.DeviceModel,
                FirmwareVersion = d.FirmwareVersion,
                IsActive = d.IsActive,
                Status = d.Status,
                LastPingAt = d.LastPingAt,
                LastSyncAt = d.LastSyncAt,
                SyncIntervalSeconds = d.SyncIntervalSeconds,
                LastError = d.LastError
            })
            .ToListAsync(ct);

        return Ok(ApiResponse<List<BiometricDeviceDto>>.Ok(devices));
    }

    [HttpPost]
    [RequirePermission("Biometric.Manage")]
    [EndpointSummary("Add a new biometric device (e.g. ZKTeco K40)")]
    public async Task<IActionResult> CreateDevice([FromBody] CreateBiometricDeviceRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.IpAddress))
        {
            return BadRequest(ApiResponse<BiometricDeviceDto>.Fail("Device name and IP address are required."));
        }

        var port = request.Port > 0 ? request.Port : 4370;
        if (!BiometricNetworkGuard.TryValidateEndpoint(request.IpAddress, port, _allowLoopback, out var parsedIp, out var networkError))
        {
            return BadRequest(ApiResponse<BiometricDeviceDto>.Fail(networkError));
        }

        var device = new BiometricDevice
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            IpAddress = parsedIp!.ToString(),
            Port = port,
            CommKey = request.CommKey,
            DeviceModel = string.IsNullOrWhiteSpace(request.DeviceModel) ? "ZKTeco K40" : request.DeviceModel.Trim(),
            SyncIntervalSeconds = request.SyncIntervalSeconds > 0 ? Math.Clamp(request.SyncIntervalSeconds, 5, 3600) : 30,
            Status = BiometricDeviceStatus.Offline,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = CurrentUser
        };

        _context.BiometricDevices.Add(device);
        await _context.SaveChangesAsync(ct);

        return Ok(ApiResponse<BiometricDeviceDto>.Ok(new BiometricDeviceDto
        {
            Id = device.Id,
            Name = device.Name,
            IpAddress = device.IpAddress,
            Port = device.Port,
            HasCommKey = device.CommKey != 0,
            DeviceModel = device.DeviceModel,
            IsActive = device.IsActive,
            Status = device.Status,
            SyncIntervalSeconds = device.SyncIntervalSeconds
        }, "Biometric device configured successfully."));
    }

    [HttpPut("{id:guid}")]
    [RequirePermission("Biometric.Manage")]
    [EndpointSummary("Update biometric device configuration")]
    public async Task<IActionResult> UpdateDevice(Guid id, [FromBody] UpdateBiometricDeviceRequest request, CancellationToken ct)
    {
        var device = await _context.BiometricDevices.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device == null)
        {
            return NotFound(ApiResponse<bool>.Fail("Biometric device not found."));
        }

        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.IpAddress))
        {
            return BadRequest(ApiResponse<bool>.Fail("Device name and IP address are required."));
        }

        var port = request.Port > 0 ? request.Port : 4370;
        if (!BiometricNetworkGuard.TryValidateEndpoint(request.IpAddress, port, _allowLoopback, out var parsedIp, out var networkError))
        {
            return BadRequest(ApiResponse<bool>.Fail(networkError));
        }

        device.Name = request.Name.Trim();
        device.IpAddress = parsedIp!.ToString();
        device.Port = port;
        if (request.CommKey.HasValue)
        {
            device.CommKey = request.CommKey.Value;
        }
        device.IsActive = request.IsActive;
        device.SyncIntervalSeconds = request.SyncIntervalSeconds > 0 ? Math.Clamp(request.SyncIntervalSeconds, 5, 3600) : 30;
        device.UpdatedAt = DateTime.UtcNow;
        device.UpdatedBy = CurrentUser;

        await _context.SaveChangesAsync(ct);
        return Ok(ApiResponse<bool>.Ok(true, "Biometric device updated."));
    }

    [HttpDelete("{id:guid}")]
    [RequirePermission("Biometric.Manage")]
    [EndpointSummary("Delete biometric device configuration")]
    public async Task<IActionResult> DeleteDevice(Guid id, CancellationToken ct)
    {
        var device = await _context.BiometricDevices.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device == null)
        {
            return NotFound(ApiResponse<bool>.Fail("Biometric device not found."));
        }

        _context.BiometricDevices.Remove(device);
        await _context.SaveChangesAsync(ct);
        return Ok(ApiResponse<bool>.Ok(true, "Biometric device removed."));
    }

    [HttpPost("{id:guid}/test")]
    [RequirePermission("Biometric.Manage")]
    [EnableRateLimiting("biometric-ops")]
    [EndpointSummary("Test network connectivity to biometric device")]
    public async Task<IActionResult> TestConnection(Guid id, CancellationToken ct)
    {
        var device = await _context.BiometricDevices.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device == null)
        {
            return NotFound(ApiResponse<bool>.Fail("Biometric device not found."));
        }

        if (!BiometricNetworkGuard.TryValidateEndpoint(device.IpAddress, device.Port, _allowLoopback, out _, out var networkError))
        {
            return BadRequest(ApiResponse<bool>.Fail(networkError));
        }

        var isOnline = await _zkClient.TestConnectionAsync(device.IpAddress, device.Port, device.CommKey, ct);
        device.Status = isOnline ? BiometricDeviceStatus.Online : BiometricDeviceStatus.Error;
        device.LastPingAt = DateTime.UtcNow;
        device.LastError = isOnline ? null : "TCP connection timed out on Port 4370.";
        await _context.SaveChangesAsync(ct);

        if (!isOnline)
        {
            return BadRequest(ApiResponse<bool>.Fail($"Could not reach ZKTeco device at {device.IpAddress}:{device.Port}. Please ensure the network cable is plugged in."));
        }

        return Ok(ApiResponse<bool>.Ok(true, $"Successfully connected to {device.Name} at {device.IpAddress}:{device.Port}."));
    }

    [HttpPost("{id:guid}/sync")]
    [RequirePermission("Biometric.Manage")]
    [EnableRateLimiting("biometric-ops")]
    [EndpointSummary("Trigger on-demand manual sync of attendance logs from device")]
    public async Task<IActionResult> SyncNow(Guid id, CancellationToken ct)
    {
        var device = await _context.BiometricDevices.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device == null)
        {
            return NotFound(ApiResponse<int>.Fail("Biometric device not found."));
        }

        if (!BiometricNetworkGuard.TryValidateEndpoint(device.IpAddress, device.Port, _allowLoopback, out _, out var networkError))
        {
            return BadRequest(ApiResponse<int>.Fail(networkError));
        }

        var deviceLock = _syncLockProvider.GetLock(device.Id);
        if (!await deviceLock.WaitAsync(TimeSpan.FromSeconds(10), ct))
        {
            return Conflict(ApiResponse<int>.Fail("A biometric sync is already running for this device. Please retry in a moment."));
        }

        try
        {
            var punches = await _zkClient.PullAttendanceLogsAsync(device.IpAddress, device.Port, device.CommKey, device.DeviceModel, ct);
            if (punches.Count == 0)
            {
                device.LastPingAt = DateTime.UtcNow;
                await _context.SaveChangesAsync(ct);
                return Ok(ApiResponse<int>.Ok(0, "No new punches found on device."));
            }

            var ingested = await _ingestionService.IngestPunchesAsync(punches, device.Name, ct);
            device.LastSyncAt = DateTime.UtcNow;
            device.LastPingAt = DateTime.UtcNow;
            device.Status = BiometricDeviceStatus.Online;
            device.LastError = null;
            await _context.SaveChangesAsync(ct);

            return Ok(ApiResponse<int>.Ok(ingested, $"Successfully synced {ingested} new punches from {device.Name}."));
        }
        finally
        {
            deviceLock.Release();
        }
    }
}
