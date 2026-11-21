using NextGenBytes.ERP.Application.Payroll.DTOs;

namespace NextGenBytes.ERP.Application.Payroll.Interfaces;

public interface ILiveAttendanceNotifier
{
    Task NotifyLivePunchAsync(LivePunchNotificationDto notification, CancellationToken ct = default);
}
