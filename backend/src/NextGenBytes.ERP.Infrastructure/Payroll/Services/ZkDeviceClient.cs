using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Application.Payroll.Interfaces;
using NextGenBytes.ERP.Infrastructure.Payroll.Services.Readers;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services;

public sealed class ZkDeviceClient : IZkDeviceClient
{
    private const ushort CMD_CONNECT = 1000;
    private const ushort CMD_EXIT = 1001;
    private const ushort CMD_ENABLEDEVICE = 1002;
    private const ushort CMD_DISABLEDEVICE = 1003;
    private const ushort CMD_ATTLOG_RRQ = 13;
    private const ushort CMD_ACK_OK = 2000;
    private const ushort CMD_ACK_ERROR = 2001;
    private const ushort CMD_PREPARE_DATA = 1500;
    private const ushort CMD_DATA = 1501;
    private const ushort CMD_FREE_DATA = 1502;
    private const ushort CMD_DATA_WRRQ = 1503;
    private const ushort CMD_DATA_RDY = 1504;
    private const int MaxPayloadBytes = 16 * 1024 * 1024;
    private const int MaxChunkIterations = 2048;

    private readonly ILogger<ZkDeviceClient> _logger;
    private readonly bool _allowLoopback;

    public ZkDeviceClient(ILogger<ZkDeviceClient> logger, IHostEnvironment? hostEnvironment = null)
    {
        _logger = logger;
        _allowLoopback = hostEnvironment == null ||
                         hostEnvironment.IsDevelopment() ||
                         hostEnvironment.IsEnvironment("Testing");
    }

    public async Task<bool> TestConnectionAsync(string ipAddress, int port = 4370, int commKey = 0, CancellationToken ct = default)
    {
        if (!BiometricNetworkGuard.TryValidateEndpoint(ipAddress, port, _allowLoopback, out var parsedIp, out var error))
        {
            _logger.LogWarning("Rejected ZKTeco connection test to {Ip}:{Port}: {Error}", ipAddress, port, error);
            return false;
        }

        try
        {
            using var client = new TcpClient();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(5));

            await client.ConnectAsync(parsedIp!, port, cts.Token);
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

    public async Task<List<ParsedPunchDto>> PullAttendanceLogsAsync(
        string ipAddress,
        int port = 4370,
        int commKey = 0,
        string deviceModel = "ZKTeco K40",
        CancellationToken ct = default)
    {
        var punches = new List<ParsedPunchDto>();

        if (!BiometricNetworkGuard.TryValidateEndpoint(ipAddress, port, _allowLoopback, out var parsedIp, out var error))
        {
            _logger.LogWarning("Rejected ZKTeco log pull from {Ip}:{Port}: {Error}", ipAddress, port, error);
            return punches;
        }

        try
        {
            using var client = new TcpClient();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(60));

            await client.ConnectAsync(parsedIp!, port, cts.Token);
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

            try
            {
                // 2. Read Attendance Log Buffer (do NOT send CMD_DISABLEDEVICE — it locks the device UI
                // with the "PC <-> Device" arrow screen if a transfer stalls or polls frequently).
                // Prefer pyzk-style buffered read (CMD_DATA_WRRQ 1503 + CMD_DATA_RDY 1504 chunks),
                // falling back to direct CMD_ATTLOG_RRQ (13) for simulators/older firmware.
                byte[]? rawData = await TryReadWithBufferAsync(stream, sessionId, () => replyId++, cts.Token);
                if (rawData == null)
                {
                    rawData = await ReadDirectAttLogAsync(stream, sessionId, () => replyId++, cts.Token);
                }

                // 3. Decode Attendance Records using model-specific Reader
                if (rawData != null && rawData.Length > 0)
                {
                    string hexPreview = rawData.Length <= 256
                        ? Convert.ToHexString(rawData)
                        : $"{Convert.ToHexString(rawData, 0, 64)}...{Convert.ToHexString(rawData, rawData.Length - 120, 120)}";
                    _logger.LogInformation("[STAGE 1: RECEIVE] Received {Length} bytes from {Ip} (Hex sample: {Hex})",
                        rawData.Length, ipAddress, hexPreview);

                    var reader = AttendanceLogReaderFactory.Create(deviceModel, _logger);
                    punches = reader.Parse(rawData);
                    _logger.LogInformation("[STAGE 2: PARSE SUMMARY] Parsed {Count} punches from ZKTeco device at {Ip} (model: {Model}, rawBytes: {Bytes})",
                        punches.Count, ipAddress, deviceModel, rawData.Length);
                }
                else
                {
                    _logger.LogInformation("[STAGE 1: RECEIVE] 0 raw bytes received from {Ip} (log buffer empty)", ipAddress);
                }
            }
            finally
            {
                // 4. Clean disconnect
                try
                {
                    var exitPacket = BuildTcpPacket(CMD_EXIT, sessionId, replyId++);
                    await stream.WriteAsync(exitPacket, cts.Token);
                }
                catch { }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to pull attendance logs from ZKTeco {Ip}:{Port}", ipAddress, port);
        }

        return punches;
    }

    private async Task<byte[]?> TryReadWithBufferAsync(
        NetworkStream stream,
        ushort sessionId,
        Func<ushort> nextReplyId,
        CancellationToken ct)
    {
        try
        {
            // pyzk: pack('<bhii', 1, CMD_ATTLOG_RRQ, 0, 0)
            var rwbPayload = new byte[11];
            rwbPayload[0] = 1;
            BitConverter.GetBytes(CMD_ATTLOG_RRQ).CopyTo(rwbPayload, 1);

            var rwbPacket = BuildTcpPacket(CMD_DATA_WRRQ, sessionId, nextReplyId(), rwbPayload);
            await stream.WriteAsync(rwbPacket, ct);

            using var probeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            probeCts.CancelAfter(TimeSpan.FromSeconds(3));

            var resp = await ReadTcpResponseAsync(stream, probeCts.Token);
            if (resp == null || resp.Length < 8)
                return null;

            var (respCmd, _) = ParseResponse(resp);

            // Small payload returned inline inside CMD_DATA
            if (respCmd == CMD_DATA)
            {
                _logger.LogInformation("[STAGE 1: RWB] Buffered read returned inline CMD_DATA ({Bytes} bytes)", resp.Length - 8);
                return resp.Length > 8 ? resp[8..] : [];
            }

            if (respCmd != CMD_ACK_OK && respCmd != CMD_PREPARE_DATA)
            {
                // Device/simulator does not support CMD_DATA_WRRQ -> fallback to direct CMD_ATTLOG_RRQ
                return null;
            }

            int sizeOffset = respCmd == CMD_PREPARE_DATA ? 8 : 9;
            if (resp.Length < sizeOffset + 4)
                return [];

            int totalSize = BitConverter.ToInt32(resp, sizeOffset);
            if (totalSize <= 0 || totalSize > MaxPayloadBytes)
                return [];

            const int maxChunk = 16384; // 16 KB chunks avoid pyzk's 65KB TCP stall on K40 devices
            using var resultStream = new MemoryStream();
            int offset = 0;
            int chunkIterations = 0;

            while (offset < totalSize && !ct.IsCancellationRequested && chunkIterations++ < MaxChunkIterations)
            {
                int chunkSize = Math.Min(maxChunk, totalSize - offset);
                var chunkReqPayload = new byte[8];
                BitConverter.GetBytes(offset).CopyTo(chunkReqPayload, 0);
                BitConverter.GetBytes(chunkSize).CopyTo(chunkReqPayload, 4);

                var chunkPacket = BuildTcpPacket(CMD_DATA_RDY, sessionId, nextReplyId(), chunkReqPayload);
                await stream.WriteAsync(chunkPacket, ct);

                var chunkData = await ReadBufferedChunkAsync(stream, chunkSize, ct);
                if (chunkData == null || chunkData.Length == 0)
                    break;

                int remaining = totalSize - offset;
                int bytesToWrite = Math.Min(chunkData.Length, remaining);
                if (resultStream.Length + bytesToWrite > MaxPayloadBytes)
                    break;

                resultStream.Write(chunkData, 0, bytesToWrite);
                offset += bytesToWrite;
            }

            // Free buffered memory on device
            try
            {
                using var freeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                freeCts.CancelAfter(TimeSpan.FromSeconds(2));
                var freePacket = BuildTcpPacket(CMD_FREE_DATA, sessionId, nextReplyId());
                await stream.WriteAsync(freePacket, freeCts.Token);
                await ReadTcpResponseAsync(stream, freeCts.Token);
            }
            catch { }

            _logger.LogInformation("[STAGE 1: RWB] Buffered read downloaded {Bytes}/{Expected} bytes via CMD_DATA_WRRQ/RDY",
                resultStream.Length, totalSize);
            return resultStream.ToArray();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Probe timeout on CMD_DATA_WRRQ -> fallback to direct CMD_ATTLOG_RRQ
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "CMD_DATA_WRRQ buffered read unavailable, falling back to direct CMD_ATTLOG_RRQ");
            return null;
        }
    }

    private static async Task<byte[]?> ReadBufferedChunkAsync(NetworkStream stream, int expectedSize, CancellationToken ct)
    {
        var first = await ReadTcpResponseAsync(stream, ct);
        if (first == null || first.Length < 8)
            return null;

        var (firstCmd, _) = ParseResponse(first);
        if (firstCmd == CMD_DATA)
        {
            return first.Length > 8 ? first[8..] : [];
        }

        if (firstCmd != CMD_PREPARE_DATA)
            return null;

        int prepSize = first.Length >= 12 ? BitConverter.ToInt32(first, 8) : expectedSize;
        if (prepSize <= 0 || prepSize > 1048576)
            return null;

        using var chunkStream = new MemoryStream();
        int packetIterations = 0;

        // Device streams CMD_DATA (1501) packets followed by a final CMD_ACK_OK (2000).
        // Do NOT cancel mid-read waiting for CMD_ACK_OK, as cancelling NetworkStream.ReadAsync
        // desynchronizes subsequent chunks on the same TCP socket.
        while (!ct.IsCancellationRequested && packetIterations++ < MaxChunkIterations)
        {
            var pkt = await ReadTcpResponseAsync(stream, ct);
            if (pkt == null || pkt.Length < 8)
                break;

            var (pktCmd, _) = ParseResponse(pkt);
            if (pktCmd == CMD_ACK_OK)
                return chunkStream.ToArray();

            if (pktCmd == CMD_ACK_ERROR)
                return null;

            if (pkt.Length > 8)
            {
                int payloadBytes = pkt.Length - 8;
                if (chunkStream.Length + payloadBytes > 1048576)
                    return null;

                chunkStream.Write(pkt, 8, payloadBytes);
            }
        }

        return chunkStream.ToArray();
    }

    private static async Task<byte[]> ReadDirectAttLogAsync(
        NetworkStream stream,
        ushort sessionId,
        Func<ushort> nextReplyId,
        CancellationToken ct)
    {
        var reqPacket = BuildTcpPacket(CMD_ATTLOG_RRQ, sessionId, nextReplyId());
        await stream.WriteAsync(reqPacket, ct);

        using var logDataStream = new MemoryStream();
        int expectedTotalBytes = -1;
        int iterations = 0;
        int emptyFrameCount = 0;

        while (!ct.IsCancellationRequested && iterations++ < MaxChunkIterations)
        {
            var chunk = await ReadTcpResponseAsync(stream, ct);
            if (chunk == null || chunk.Length == 0)
                break;

            var (respCmd, _) = ParseResponse(chunk);

            // Handle CMD_PREPARE_DATA (1500) which announces the payload size
            if (respCmd == CMD_PREPARE_DATA && chunk.Length >= 12)
            {
                expectedTotalBytes = Math.Min(BitConverter.ToInt32(chunk, 8), MaxPayloadBytes);
                continue;
            }

            if (respCmd == CMD_ACK_OK && logDataStream.Length > 0)
            {
                // Transfer complete
                break;
            }

            if (chunk.Length > 8)
            {
                emptyFrameCount = 0;
                int payloadBytes = chunk.Length - 8;
                if (logDataStream.Length + payloadBytes > MaxPayloadBytes)
                    break;

                // Payload bytes start after 8-byte ZK header
                logDataStream.Write(chunk, 8, payloadBytes);
            }
            else if (++emptyFrameCount >= 16)
            {
                break;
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

        return logDataStream.ToArray();
    }

    public static DateTime DecodeZkTime(uint t) => ZkTimeHelper.DecodeZkTime(t);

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
            if (payloadLength <= 0 || payloadLength > 1048576)
                return null;

            var payload = new byte[payloadLength];
            int payloadRead = 0;
            while (payloadRead < payloadLength)
            {
                int r = await stream.ReadAsync(payload.AsMemory(payloadRead, payloadLength - payloadRead), ct);
                if (r == 0) return null;
                payloadRead += r;
            }

            return payload;
        }

        return null;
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
