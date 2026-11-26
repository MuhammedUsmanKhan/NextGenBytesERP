using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services.Readers;

public sealed class LegacyCompactReader : IAttendanceLogReader
{
    public List<ParsedPunchDto> Parse(byte[] buffer)
    {
        var punches = new List<ParsedPunchDto>();
        if (buffer == null || buffer.Length < 8)
            return punches;

        // Auto-detect 4-byte stream payload header
        int startOffset = 0;
        if ((buffer.Length - 4) % 8 == 0 && buffer.Length % 8 != 0)
        {
            startOffset = 4;
        }

        int recordSize = 8;
        if ((buffer.Length - startOffset) % 16 == 0 && (buffer.Length - startOffset) % 8 == 0 && buffer.Length >= startOffset + 16)
        {
            // Test if 16-byte format applies
            uint testTime16 = BitConverter.ToUInt32(buffer, startOffset + 4);
            var dt16 = ZkTimeHelper.DecodeZkTime(testTime16);
            if (dt16.Year >= 2020 && dt16.Year <= 2035)
            {
                recordSize = 16;
            }
        }

        for (int offset = startOffset; offset + recordSize <= buffer.Length; offset += recordSize)
        {
            try
            {
                if (recordSize == 8)
                {
                    // 8-byte layout: [UID: 2B ushort (0..1)] [Status: 1B (2)] [Timestamp: 4B (3..6)] [Punch: 1B (7)]
                    ushort numericId = BitConverter.ToUInt16(buffer, offset);
                    uint rawTime = BitConverter.ToUInt32(buffer, offset + 3);
                    var timestamp = ZkTimeHelper.DecodeZkTime(rawTime);

                    if (timestamp.Year >= 2020 && timestamp.Year <= 2035 && numericId > 0)
                    {
                        int punchState = buffer[offset + 7];
                        punches.Add(new ParsedPunchDto(
                            BiometricDeviceId: numericId.ToString(),
                            Timestamp: timestamp,
                            TerminalId: 1,
                            PunchState: punchState,
                            WorkCode: 0
                        ));
                    }
                }
                else if (recordSize == 16)
                {
                    // 16-byte layout: [Numeric ID: 4B uint32 or 2B ushort] [Timestamp: 4B (4..7)] [Status: 1B (8)] [Punch: 1B (9)]
                    uint numericId = BitConverter.ToUInt32(buffer, offset);
                    if (numericId == 0)
                        numericId = BitConverter.ToUInt16(buffer, offset);

                    uint rawTime = BitConverter.ToUInt32(buffer, offset + 4);
                    var timestamp = ZkTimeHelper.DecodeZkTime(rawTime);

                    if (timestamp.Year >= 2020 && timestamp.Year <= 2035 && numericId > 0)
                    {
                        int punchState = buffer[offset + 9];
                        punches.Add(new ParsedPunchDto(
                            BiometricDeviceId: numericId.ToString(),
                            Timestamp: timestamp,
                            TerminalId: 1,
                            PunchState: punchState,
                            WorkCode: 0
                        ));
                    }
                }
            }
            catch
            {
                // Skip malformed record
            }
        }

        return punches;
    }
}
