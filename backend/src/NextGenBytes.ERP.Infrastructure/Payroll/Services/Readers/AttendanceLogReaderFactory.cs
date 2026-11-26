using Microsoft.Extensions.Logging;
using NextGenBytes.ERP.Application.Payroll.Interfaces;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services.Readers;

public static class AttendanceLogReaderFactory
{
    public static IAttendanceLogReader Create(string? deviceModel, ILogger? logger = null)
    {
        if (string.IsNullOrWhiteSpace(deviceModel))
        {
            return new K40TftReader(logger);
        }

        if (deviceModel.Contains("BW", StringComparison.OrdinalIgnoreCase) ||
            deviceModel.Contains("Legacy", StringComparison.OrdinalIgnoreCase) ||
            deviceModel.Contains("BlackWhite", StringComparison.OrdinalIgnoreCase))
        {
            return new LegacyCompactReader();
        }

        // Default: K40 / Modern TFT standard reader
        return new K40TftReader(logger);
    }
}
