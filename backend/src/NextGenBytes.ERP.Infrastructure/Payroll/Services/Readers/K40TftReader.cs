using System.Text;
using Microsoft.Extensions.Logging;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services.Readers;

public sealed class K40TftReader : IAttendanceLogReader
{
    private const int RecordSize = 40;
    private readonly ILogger? _logger;

    public K40TftReader(ILogger? logger = null)
    {
        _logger = logger;
    }

    public List<ParsedPunchDto> Parse(byte[] buffer)
    {
        var punches = new List<ParsedPunchDto>();
        if (buffer == null || buffer.Length < RecordSize)
            return punches;

        // Auto-detect 4-byte stream payload header
        int startOffset = 0;
        if ((buffer.Length - 4) % RecordSize == 0)
        {
            startOffset = 4;
        }
        else if (buffer.Length % RecordSize != 0 && buffer.Length >= 4 + RecordSize)
        {
            startOffset = 4;
        }

        int totalRecords = (buffer.Length - startOffset) / RecordSize;
        int failedCount = 0;

        for (int offset = startOffset; offset + RecordSize <= buffer.Length; offset += RecordSize)
        {
            if (IsFlashGarbage(buffer, offset))
                continue;

            bool isLastFew = (offset + (3 * RecordSize) >= buffer.Length);
            try
            {
                // ========================================================
                // Layout A: pyzk-compatible K40 TFT format
                // struct '<H24sB4sB8s':
                //   [UID:        2B  uint16-LE  (offset 0..1)]
                //   [User ID:   24B  ASCII      (offset 2..25)]
                //   [Status:     1B             (offset 26)]
                //   [Timestamp:  4B  uint32-LE  (offset 27..30)]
                //   [Punch:      1B             (offset 31)]
                //   [Space/WC:   8B             (offset 32..39)]
                // ========================================================
                ushort uid = BitConverter.ToUInt16(buffer, offset);

                var idBytes = new byte[24];
                Array.Copy(buffer, offset + 2, idBytes, 0, 24);
                var asciiUserId = SanitizeAscii(idBytes);

                uint rawTime = BitConverter.ToUInt32(buffer, offset + 27);
                var timestamp = ZkTimeHelper.DecodeZkTime(rawTime);

                if (IsValidTimestamp(timestamp))
                {
                    string? resolvedId = null;
                    if (IsValidUserId(asciiUserId))
                    {
                        resolvedId = asciiUserId;
                    }
                    else if (uid > 0 && uid <= 10000 && IsCleanNullPaddedUidRecord(buffer, offset, idBytes))
                    {
                        // pyzk fallback: only trust numeric UID when User ID and reserved trailing bytes are cleanly null-padded
                        resolvedId = uid.ToString();
                    }

                    if (resolvedId != null)
                    {
                        int punchState = buffer[offset + 31];
                        int workCode = BitConverter.ToUInt16(buffer, offset + 32);

                        if (isLastFew || punches.Count < 3)
                        {
                            _logger?.LogInformation("[STAGE 2: PARSE] Offset {Offset}: ID='{UserId}' (uid={Uid}, ascii='{AsciiId}'), Time='{Timestamp:yyyy-MM-dd HH:mm:ss}', PunchState={PunchState}, Hex={Hex}",
                                offset, resolvedId, uid, asciiUserId, timestamp, punchState, Convert.ToHexString(buffer, offset, RecordSize));
                        }

                        punches.Add(new ParsedPunchDto(
                            BiometricDeviceId: resolvedId,
                            Timestamp: timestamp,
                            TerminalId: 1,
                            PunchState: punchState,
                            WorkCode: workCode
                        ));
                        continue;
                    }
                }

                // ========================================================
                // Layout B: Fallback for simulator / legacy devices
                // [User ID: 24B ASCII (offset 0..23)]
                // [Timestamp: 4B uint32-LE (offset 24..27)]
                // [PunchState: 1B (offset 29)]
                // [WorkCode: 2B (offset 30..31)]
                // ========================================================
                var simIdBytes = new byte[24];
                Array.Copy(buffer, offset, simIdBytes, 0, 24);
                var simUserId = SanitizeAscii(simIdBytes);

                uint simRawTime = BitConverter.ToUInt32(buffer, offset + 24);
                var simTimestamp = ZkTimeHelper.DecodeZkTime(simRawTime);

                if (IsValidTimestamp(simTimestamp) && IsValidUserId(simUserId))
                {
                    int punchState = buffer[offset + 29];
                    int workCode = BitConverter.ToUInt16(buffer, offset + 30);

                    _logger?.LogInformation("[STAGE 2: PARSE (Layout B)] Offset {Offset}: ID='{UserId}', Time='{Timestamp:yyyy-MM-dd HH:mm:ss}', PunchState={PunchState}, Hex={Hex}",
                        offset, simUserId, simTimestamp, punchState, Convert.ToHexString(buffer, offset, RecordSize));

                    punches.Add(new ParsedPunchDto(
                        BiometricDeviceId: simUserId,
                        Timestamp: simTimestamp,
                        TerminalId: 1,
                        PunchState: punchState,
                        WorkCode: workCode
                    ));
                    continue;
                }

                failedCount++;
                if (isLastFew)
                {
                    var hex = Convert.ToHexString(buffer, offset, RecordSize);
                    _logger?.LogWarning("K40 record at offset {Offset} unparsed: Hex={Hex}, UID={Uid}, AsciiA='{UserA}', TimeA={TimeA:yyyy-MM-dd HH:mm:ss}, AsciiB='{UserB}', TimeB={TimeB:yyyy-MM-dd HH:mm:ss}",
                        offset, hex, uid, asciiUserId, timestamp, simUserId, simTimestamp);
                }
            }
            catch (Exception ex)
            {
                failedCount++;
                if (isLastFew)
                {
                    _logger?.LogWarning(ex, "Exception parsing K40 record at offset {Offset}", offset);
                }
            }
        }

        if (failedCount > 0)
        {
            _logger?.LogInformation("K40 parser summary: {Success}/{Total} parsed successfully ({Failed} skipped)",
                punches.Count, totalRecords, failedCount);
        }

        return punches;
    }

    private static bool IsCleanNullPaddedUidRecord(byte[] buffer, int offset, byte[] idBytes)
    {
        for (int i = 0; i < idBytes.Length; i++)
        {
            if (idBytes[i] != 0)
                return false;
        }

        // Trailing reserved bytes 34..39 in <H24sB4sB8s are 0x00 in valid records
        for (int i = 34; i < RecordSize; i++)
        {
            if (buffer[offset + i] != 0)
                return false;
        }

        return true;
    }

    private static bool IsFlashGarbage(byte[] buffer, int offset)
    {
        byte first = buffer[offset];
        if (first == 0xFF || first == 0x00)
        {
            for (int i = 1; i < RecordSize; i++)
            {
                if (buffer[offset + i] != first)
                    return false;
            }
            return true;
        }
        return false;
    }

    private static bool IsValidUserId(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId) || userId.Length > 24)
            return false;

        foreach (char c in userId)
        {
            if (char.IsLetterOrDigit(c))
                return true;
        }
        return false;
    }

    private static bool IsValidTimestamp(DateTime dt)
    {
        return dt.Year >= 2000 && dt.Year <= 2035;
    }

    private static string SanitizeAscii(byte[] bytes)
    {
        var sb = new StringBuilder(bytes.Length);
        foreach (byte b in bytes)
        {
            if (b == 0) break; // Null terminator
            if (b >= 32 && b <= 126) // Printable ASCII
            {
                sb.Append((char)b);
            }
        }
        return sb.ToString().Trim();
    }
}
