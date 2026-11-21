using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NextGenBytes.ERP.Api.Authorization;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;
using NextGenBytes.ERP.Domain.Payroll;
using NextGenBytes.ERP.Domain.Payroll.Enums;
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

    public BiometricDevicesController(
        AppDbContext context,
        IZkDeviceClient zkClient,
        IZkRealtimeIngestionService ingestionService)
    {
        _context = context;
        _zkClient = zkClient;
        _ingestionService = ingestionService;
    }

    private string CurrentUser => User.Identity?.Name ?? "system";

    [HttpGet]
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
                CommKey = d.CommKey,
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
    [EndpointSummary("Add a new biometric device (e.g. ZKTeco K40)")]
    public async Task<IActionResult> CreateDevice([FromBody] CreateBiometricDeviceRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.IpAddress))
        {
            return BadRequest(ApiResponse<BiometricDeviceDto>.Fail("Device name and IP address are required."));
        }

        var device = new BiometricDevice
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            IpAddress = request.IpAddress.Trim(),
            Port = request.Port > 0 ? request.Port : 4370,
            CommKey = request.CommKey,
            DeviceModel = string.IsNullOrWhiteSpace(request.DeviceModel) ? "ZKTeco K40" : request.DeviceModel.Trim(),
            SyncIntervalSeconds = request.SyncIntervalSeconds > 0 ? request.SyncIntervalSeconds : 30,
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
            CommKey = device.CommKey,
            DeviceModel = device.DeviceModel,
            IsActive = device.IsActive,
            Status = device.Status,
            SyncIntervalSeconds = device.SyncIntervalSeconds
        }, "Biometric device configured successfully."));
    }

    [HttpPut("{id:guid}")]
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

        device.Name = request.Name.Trim();
        device.IpAddress = request.IpAddress.Trim();
        device.Port = request.Port > 0 ? request.Port : 4370;
        device.CommKey = request.CommKey;
        device.IsActive = request.IsActive;
        device.SyncIntervalSeconds = request.SyncIntervalSeconds > 0 ? request.SyncIntervalSeconds : 30;
        device.UpdatedAt = DateTime.UtcNow;
        device.UpdatedBy = CurrentUser;

        await _context.SaveChangesAsync(ct);
        return Ok(ApiResponse<bool>.Ok(true, "Biometric device updated."));
    }

    [HttpDelete("{id:guid}")]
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
    [EndpointSummary("Test network connectivity to biometric device")]
    public async Task<IActionResult> TestConnection(Guid id, CancellationToken ct)
    {
        var device = await _context.BiometricDevices.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device == null)
        {
            return NotFound(ApiResponse<bool>.Fail("Biometric device not found."));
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
    [EndpointSummary("Trigger on-demand manual sync of attendance logs from device")]
    public async Task<IActionResult> SyncNow(Guid id, CancellationToken ct)
    {
        var device = await _context.BiometricDevices.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device == null)
        {
            return NotFound(ApiResponse<int>.Fail("Biometric device not found."));
        }

        var punches = await _zkClient.PullAttendanceLogsAsync(device.IpAddress, device.Port, device.CommKey, ct);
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
}
