using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using NextGenBytes.ERP.Api.Authorization;

namespace NextGenBytes.ERP.Api.Hubs;

[Authorize]
[RequirePermission("Payroll.View")]
public sealed class LiveAttendanceHub : Hub
{
    public const string HubUrl = "/hubs/attendance";

    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, "LiveAttendance");
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, "LiveAttendance");
        await base.OnDisconnectedAsync(exception);
    }
}
