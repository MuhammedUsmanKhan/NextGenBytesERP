using NextGenBytes.ERP.Application.Payroll.DTOs;

namespace NextGenBytes.ERP.Application.Payroll.Interfaces;

public interface IZkDeviceClient
{
    Task<bool> TestConnectionAsync(string ipAddress, int port = 4370, int commKey = 0, CancellationToken ct = default);
    Task<List<ParsedPunchDto>> PullAttendanceLogsAsync(string ipAddress, int port = 4370, int commKey = 0, string deviceModel = "ZKTeco K40", CancellationToken ct = default);
}
