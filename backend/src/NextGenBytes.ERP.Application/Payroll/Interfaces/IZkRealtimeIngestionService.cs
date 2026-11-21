using NextGenBytes.ERP.Application.Payroll.DTOs;

namespace NextGenBytes.ERP.Application.Payroll.Interfaces;

public interface IZkRealtimeIngestionService
{
    Task<int> IngestPunchesAsync(List<ParsedPunchDto> punches, string deviceName, CancellationToken ct = default);
}
