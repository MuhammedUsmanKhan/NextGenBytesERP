using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services;

public sealed class ZkDeviceClient : IZkDeviceClient
{
    private const ushort CMD_CONNECT = 1000;
    private const ushort CMD_EXIT = 1001;
    private const ushort CMD_ENABLEDEVICE = 1002;
    private const ushort CMD_DISABLEDEVICE = 1003;
    private const ushort CMD_ATTLOG_RRQ = 13;
    private const ushort CMD_ACK_OK = 2000;
    private const ushort CMD_PREPARE_DATA = 1500;
    private const ushort CMD_DATA = 1501;

    private readonly ILogger<ZkDeviceClient> _logger;

    public ZkDeviceClient(ILogger<ZkDeviceClient> logger)
    {
        _logger = logger;
    }

    public async Task<bool> TestConnectionAsync(string ipAddress, int port = 4370, int commKey = 0, CancellationToken ct = default)
    {
        try
        {
            using var client = new TcpClient();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(5));

            await client.ConnectAsync(ipAddress, port, cts.Token);
            var stream = client.GetStream();

            ushort sessionId = 0;
            ushort replyId = 0;

            // Send CMD_CONNECT (with CommKey payload if configured)
            byte[]? commPayload = commKey != 0 ? BitConverter.GetBytes(commKey) : null;
            var connectPacket = BuildTcpPacket(CMD_CONNECT, sessionId, replyId, commPayload);
            await stream.WriteAsync(connectPacket, cts.Token);

            var response = await ReadTcpResponseAsync(stream, cts.Token);
            if (response == null || response.Length < 8)
                return false;

            var (cmd, respSessionId) = ParseResponse(response);
            if (cmd == CMD_ACK_OK)
            {
                // Disconnect cleanly
                try
                {
                    var exitPacket = BuildTcpPacket(CMD_EXIT, respSessionId, 1);
                    await stream.WriteAsync(exitPacket, cts.Token);
                }
                catch { }

                return true;
            }

            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("ZKTeco connection test to {Ip}:{Port} failed: {Message}", ipAddress, port, ex.Message);
            return false;
        }
    }

    public async Task<List<ParsedPunchDto>> PullAttendanceLogsAsync(string ipAddress, int port = 4370, int commKey = 0, CancellationToken ct = default)
    {
        var punches = new List<ParsedPunchDto>();

        try
        {
            using var client = new TcpClient();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(20));

            await client.ConnectAsync(ipAddress, port, cts.Token);
            var stream = client.GetStream();

            ushort sessionId = 0;
            ushort replyId = 0;

            // 1. Connect (with CommKey payload if configured)
            byte[]? commPayload = commKey != 0 ? BitConverter.GetBytes(commKey) : null;
            var connectPacket = BuildTcpPacket(CMD_CONNECT, sessionId, replyId, commPayload);
            await stream.WriteAsync(connectPacket, cts.Token);

            var connResp = await ReadTcpResponseAsync(stream, cts.Token);
            if (connResp == null || connResp.Length < 8)
                return punches;

            var (cmd, respSessionId) = ParseResponse(connResp);
            if (cmd != CMD_ACK_OK)
                return punches;

            sessionId = respSessionId;
            replyId = 1;

            // 2. Read Attendance Log Buffer (CMD_ATTLOG_RRQ = 13)
            var reqPacket = BuildTcpPacket(CMD_ATTLOG_RRQ, sessionId, replyId++);
            await stream.WriteAsync(reqPacket, cts.Token);

            using var logDataStream = new MemoryStream();
            int expectedTotalBytes = -1;

            while (!cts.Token.IsCancellationRequested)
            {
                var chunk = await ReadTcpResponseAsync(stream, cts.Token);
                if (chunk == null || chunk.Length == 0)
                    break;

                var (respCmd, _) = ParseResponse(chunk);

                // Handle CMD_PREPARE_DATA (1500) which announces the payload size
                if (respCmd == CMD_PREPARE_DATA && chunk.Length >= 12)
                {
                    expectedTotalBytes = BitConverter.ToInt32(chunk, 8);
                    continue;
                }

                if (respCmd == CMD_ACK_OK && logDataStream.Length > 0)
                {
                    // Transfer complete
                    break;
                }

                if (chunk.Length > 8)
                {
                    // Payload bytes start after 8-byte ZK header
                    logDataStream.Write(chunk, 8, chunk.Length - 8);
                }

                if (expectedTotalBytes > 0 && logDataStream.Length >= expectedTotalBytes)
                {
                    break;
                }

                if (chunk.Length < 1024 && expectedTotalBytes <= 0)
                {
                    // Last packet or acknowledgement
                    break;
                }
            }

            // 3. Disconnect
            try
            {
                var exitPacket = BuildTcpPacket(CMD_EXIT, sessionId, replyId++);
                await stream.WriteAsync(exitPacket, cts.Token);
            }
            catch { }

            // 4. Decode Attendance Records
            var rawData = logDataStream.ToArray();
            punches = ParseAttendanceBuffer(rawData);

            _logger.LogInformation("Successfully pulled {Count} punches from ZKTeco device at {Ip}", punches.Count, ipAddress);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to pull attendance logs from ZKTeco {Ip}:{Port}", ipAddress, port);
        }

        return punches;
    }

    private static List<ParsedPunchDto> ParseAttendanceBuffer(byte[] buffer)
    {
        var result = new List<ParsedPunchDto>();
        if (buffer.Length == 0)
            return result;

        // K40 / Modern ZK standard uses 40-byte records
        int recordSize = 40;
        if (buffer.Length % recordSize != 0 && buffer.Length % 16 == 0)
        {
            recordSize = 16; // Older 16-byte record format
        }

        for (int offset = 0; offset + recordSize <= buffer.Length; offset += recordSize)
        {
            try
            {
                if (recordSize == 40)
                {
                    // User ID: bytes 0-23 (ASCII string)
                    var idBytes = new byte[24];
                    Array.Copy(buffer, offset, idBytes, 0, 24);
                    var userId = Encoding.ASCII.GetString(idBytes).Trim('\0', ' ', '\r', '\n');

                    // Timestamp: bytes 24-27 (packed uint32)
                    uint rawTime = BitConverter.ToUInt32(buffer, offset + 24);
                    var timestamp = DecodeZkTime(rawTime);

                    if (timestamp > new DateTime(2020, 1, 1) && !string.IsNullOrWhiteSpace(userId))
                    {
                        int punchState = buffer[offset + 29];
                        int workCode = BitConverter.ToUInt16(buffer, offset + 30);

                        result.Add(new ParsedPunchDto(
                            BiometricDeviceId: userId,
                            Timestamp: timestamp,
                            TerminalId: 1,
                            PunchState: punchState,
                            WorkCode: workCode
                        ));
                    }
                }
                else if (recordSize == 16)
                {
                    // User ID: bytes 0-1 (ushort)
                    ushort numericId = BitConverter.ToUInt16(buffer, offset);
                    uint rawTime = BitConverter.ToUInt32(buffer, offset + 4);
                    var timestamp = DecodeZkTime(rawTime);

                    if (timestamp > new DateTime(2020, 1, 1) && numericId > 0)
                    {
                        int punchState = buffer[offset + 2];
                        result.Add(new ParsedPunchDto(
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

        return result;
    }

    public static DateTime DecodeZkTime(uint t)
    {
        uint second = t % 60;
        t /= 60;
        uint minute = t % 60;
        t /= 60;
        uint hour = t % 24;
        t /= 24;
        uint day = (t % 31) + 1;
        t /= 31;
        uint month = (t % 12) + 1;
        t /= 12;
        uint year = t + 2000;

        try
        {
            return new DateTime((int)year, (int)month, (int)day, (int)hour, (int)minute, (int)second);
        }
        catch
        {
            return DateTime.MinValue;
        }
    }

    private static byte[] BuildTcpPacket(ushort command, ushort sessionId, ushort replyId, byte[]? payload = null)
    {
        payload ??= [];
        int zkPayloadLen = 8 + payload.Length;

        // Base 8-byte ZK packet
        var zkPacket = new byte[zkPayloadLen];
        BitConverter.GetBytes(command).CopyTo(zkPacket, 0);
        BitConverter.GetBytes((ushort)0).CopyTo(zkPacket, 2); // Checksum placeholder
        BitConverter.GetBytes(sessionId).CopyTo(zkPacket, 4);
        BitConverter.GetBytes(replyId).CopyTo(zkPacket, 6);
        if (payload.Length > 0)
        {
            payload.CopyTo(zkPacket, 8);
        }

        ushort checksum = CalculateChecksum(zkPacket);
        BitConverter.GetBytes(checksum).CopyTo(zkPacket, 2);

        // Prefix 8-byte TCP header: [0x50, 0x50, 0x82, 0x7D, Length (4 bytes)]
        var tcpPacket = new byte[8 + zkPayloadLen];
        tcpPacket[0] = 0x50;
        tcpPacket[1] = 0x50;
        tcpPacket[2] = 0x82;
        tcpPacket[3] = 0x7D;
        BitConverter.GetBytes(zkPayloadLen).CopyTo(tcpPacket, 4);

        zkPacket.CopyTo(tcpPacket, 8);
        return tcpPacket;
    }

    private static async Task<byte[]?> ReadTcpResponseAsync(NetworkStream stream, CancellationToken ct)
    {
        var header = new byte[8];
        int read = 0;
        while (read < 8)
        {
            int r = await stream.ReadAsync(header.AsMemory(read, 8 - read), ct);
            if (r == 0) return null;
            read += r;
        }

        // Validate magic bytes
        if (header[0] == 0x50 && header[1] == 0x50 && header[2] == 0x82 && header[3] == 0x7D)
        {
            int payloadLength = BitConverter.ToInt32(header, 4);
            if (payloadLength <= 0 || payloadLength > 65536)
                return null;

            var payload = new byte[payloadLength];
            int payloadRead = 0;
            while (payloadRead < payloadLength)
            {
                int r = await stream.ReadAsync(payload.AsMemory(payloadRead, payloadLength - payloadRead), ct);
                if (r == 0) break;
                payloadRead += r;
            }

            return payload;
        }

        return header;
    }

    private static (ushort Command, ushort SessionId) ParseResponse(byte[] response)
    {
        if (response.Length < 8)
            return (0, 0);

        ushort command = BitConverter.ToUInt16(response, 0);
        ushort sessionId = BitConverter.ToUInt16(response, 4);
        return (command, sessionId);
    }

    private static ushort CalculateChecksum(byte[] buffer)
    {
        int sum = 0;
        for (int i = 0; i < buffer.Length - 1; i += 2)
        {
            sum += BitConverter.ToUInt16(buffer, i);
        }

        if (buffer.Length % 2 != 0)
        {
            sum += buffer[^1];
        }

        while ((sum >> 16) > 0)
        {
            sum = (sum & 0xFFFF) + (sum >> 16);
        }

        return (ushort)~sum;
    }
}
