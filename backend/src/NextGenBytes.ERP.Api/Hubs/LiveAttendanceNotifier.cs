using Microsoft.AspNetCore.SignalR;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;

namespace NextGenBytes.ERP.Api.Hubs;

public sealed class LiveAttendanceNotifier : ILiveAttendanceNotifier
{
    private readonly IHubContext<LiveAttendanceHub> _hubContext;

    public LiveAttendanceNotifier(IHubContext<LiveAttendanceHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public async Task NotifyLivePunchAsync(LivePunchNotificationDto notification, CancellationToken ct = default)
    {
        await _hubContext.Clients.Group("LiveAttendance").SendAsync("ReceiveLivePunch", notification, ct);
    }
}
