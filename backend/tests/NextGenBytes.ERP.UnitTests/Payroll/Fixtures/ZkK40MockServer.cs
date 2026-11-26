using System.Net;
using System.Net.Sockets;
using System.Text;

namespace NextGenBytes.ERP.UnitTests.Payroll.Fixtures;

public sealed class ZkK40MockServer : IAsyncDisposable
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

    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private Task? _listenTask;
    private readonly List<MockPunchRecord> _queuedPunches = new();
    private readonly object _lock = new();
    private byte[]? _bufferedSnapshot;

    public int Port { get; }
    public int ExpectedCommKey { get; set; }
    public bool SupportBufferedRead { get; set; }
    public int ConnectionCount { get; private set; }
    public int ReadLogsRequestCount { get; private set; }
    public int BufferedReadRequestCount { get; private set; }

    public record MockPunchRecord(string UserId, DateTime Timestamp, byte PunchState = 0, ushort WorkCode = 0);

    public ZkK40MockServer(int port = 0, int expectedCommKey = 0)
    {
        ExpectedCommKey = expectedCommKey;
        _listener = new TcpListener(IPAddress.Loopback, port);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _listenTask = Task.Run(ListenLoopAsync);
    }

    public void EnqueuePunch(string userId, DateTime timestamp, byte punchState = 0, ushort workCode = 0)
    {
        lock (_lock)
        {
            _queuedPunches.Add(new MockPunchRecord(userId, timestamp, punchState, workCode));
        }
    }

    public void ClearPunches()
    {
        lock (_lock)
        {
            _queuedPunches.Clear();
        }
    }

    private async Task ListenLoopAsync()
    {
        try
        {
            while (!_cts.Token.IsCancellationRequested)
            {
                var client = await _listener.AcceptTcpClientAsync(_cts.Token);
                _ = HandleClientAsync(client, _cts.Token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception) { }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        await using (var stream = client.GetStream())
        {
            ushort serverSessionId = 0x4321;
            ushort replyId = 0;

            while (!ct.IsCancellationRequested && client.Connected)
            {
                var request = await ReadTcpPacketAsync(stream, ct);
                if (request == null || request.Length < 8)
                    break;

                ushort cmd = BitConverter.ToUInt16(request, 0);
                ushort clientSessionId = BitConverter.ToUInt16(request, 4);
                byte[] payload = request.Length > 8 ? request[8..] : [];

                if (cmd == CMD_CONNECT)
                {
                    ConnectionCount++;
                    bool authOk = true;
                    if (ExpectedCommKey != 0)
                    {
                        authOk = payload.Length >= 4 && BitConverter.ToInt32(payload, 0) == ExpectedCommKey;
                    }

                    if (authOk)
                    {
                        var okPacket = BuildTcpPacket(CMD_ACK_OK, serverSessionId, replyId++);
                        await stream.WriteAsync(okPacket, ct);
                    }
                    else
                    {
                        var errPacket = BuildTcpPacket(CMD_ACK_ERROR, 0, replyId++);
                        await stream.WriteAsync(errPacket, ct);
                        break;
                    }
                }
                else if (cmd == CMD_DATA_WRRQ && SupportBufferedRead)
                {
                    BufferedReadRequestCount++;
                    lock (_lock)
                    {
                        _bufferedSnapshot = EncodeAttendanceRecords(_queuedPunches);
                    }

                    // pyzk protocol: CMD_ACK_OK with [1, int32 totalSize, ...]
                    var meta = new byte[12];
                    meta[0] = 1;
                    BitConverter.GetBytes(_bufferedSnapshot.Length).CopyTo(meta, 1);
                    var okPacket = BuildTcpPacket(CMD_ACK_OK, serverSessionId, replyId++, meta);
                    await stream.WriteAsync(okPacket, ct);
                }
                else if (cmd == CMD_DATA_RDY && SupportBufferedRead && _bufferedSnapshot != null)
                {
                    int reqOffset = payload.Length >= 4 ? BitConverter.ToInt32(payload, 0) : 0;
                    int reqSize = payload.Length >= 8 ? BitConverter.ToInt32(payload, 4) : 0;
                    int actualLen = Math.Max(0, Math.Min(reqSize, _bufferedSnapshot.Length - reqOffset));

                    var preparePacket = BuildTcpPacket(CMD_PREPARE_DATA, serverSessionId, replyId++, BitConverter.GetBytes(actualLen));
                    await stream.WriteAsync(preparePacket, ct);

                    int sent = 0;
                    while (sent < actualLen)
                    {
                        int partLen = Math.Min(1024, actualLen - sent);
                        var part = new byte[partLen];
                        Array.Copy(_bufferedSnapshot, reqOffset + sent, part, 0, partLen);
                        await stream.WriteAsync(BuildTcpPacket(CMD_DATA, serverSessionId, replyId++, part), ct);
                        sent += partLen;
                    }

                    await stream.WriteAsync(BuildTcpPacket(CMD_ACK_OK, serverSessionId, replyId++), ct);
                }
                else if (cmd == CMD_FREE_DATA && SupportBufferedRead)
                {
                    _bufferedSnapshot = null;
                    await stream.WriteAsync(BuildTcpPacket(CMD_ACK_OK, serverSessionId, replyId++), ct);
                }
                else if (cmd == CMD_ATTLOG_RRQ)
                {
                    ReadLogsRequestCount++;
                    byte[] recordsBytes;
                    lock (_lock)
                    {
                        recordsBytes = EncodeAttendanceRecords(_queuedPunches);
                    }

                    if (recordsBytes.Length == 0)
                    {
                        var emptyOk = BuildTcpPacket(CMD_ACK_OK, serverSessionId, replyId++);
                        await stream.WriteAsync(emptyOk, ct);
                        continue;
                    }

                    // 1. Send CMD_PREPARE_DATA (1500) with total bytes length in payload
                    var preparePayload = BitConverter.GetBytes(recordsBytes.Length);
                    var preparePacket = BuildTcpPacket(CMD_PREPARE_DATA, serverSessionId, replyId++, preparePayload);
                    await stream.WriteAsync(preparePacket, ct);

                    // 2. Stream data chunks
                    int offset = 0;
                    while (offset < recordsBytes.Length)
                    {
                        int chunkSize = Math.Min(1024, recordsBytes.Length - offset);
                        var chunkPayload = new byte[chunkSize];
                        Array.Copy(recordsBytes, offset, chunkPayload, 0, chunkSize);

                        var dataPacket = BuildTcpPacket(CMD_DATA, serverSessionId, replyId++, chunkPayload);
                        await stream.WriteAsync(dataPacket, ct);
                        offset += chunkSize;
                    }

                    // 3. Final ACK
                    var donePacket = BuildTcpPacket(CMD_ACK_OK, serverSessionId, replyId++);
                    await stream.WriteAsync(donePacket, ct);
                }
                else if (cmd == CMD_DISABLEDEVICE || cmd == CMD_ENABLEDEVICE)
                {
                    var okPacket = BuildTcpPacket(CMD_ACK_OK, serverSessionId, replyId++);
                    await stream.WriteAsync(okPacket, ct);
                }
                else if (cmd == CMD_EXIT)
                {
                    var exitOk = BuildTcpPacket(CMD_ACK_OK, serverSessionId, replyId++);
                    await stream.WriteAsync(exitOk, ct);
                    break;
                }
                else
                {
                    var errPacket = BuildTcpPacket(CMD_ACK_ERROR, serverSessionId, replyId++);
                    await stream.WriteAsync(errPacket, ct);
                }
            }
        }
    }

    private static byte[] EncodeAttendanceRecords(List<MockPunchRecord> punches)
    {
        // Real K40 wire format: 4-byte payload size header + sequential 40-byte TFT records
        var buffer = new byte[4 + (punches.Count * 40)];
        BitConverter.GetBytes(punches.Count * 40).CopyTo(buffer, 0);

        for (int i = 0; i < punches.Count; i++)
        {
            var p = punches[i];
            int offset = 4 + (i * 40);

            // UID: bytes 0-1 (ushort binary)
            BitConverter.GetBytes((ushort)(i + 1)).CopyTo(buffer, offset);

            // User ID: bytes 2-25 ASCII
            var idBytes = Encoding.ASCII.GetBytes(p.UserId);
            Array.Copy(idBytes, 0, buffer, offset + 2, Math.Min(idBytes.Length, 24));

            // Verify State: byte 26 (1 = Fingerprint)
            buffer[offset + 26] = 1;

            // Timestamp: bytes 27-30 packed uint32
            uint zkTime = EncodeZkTime(p.Timestamp);
            BitConverter.GetBytes(zkTime).CopyTo(buffer, offset + 27);

            // Punch State: byte 31 (0 = In, 1 = Out)
            buffer[offset + 31] = p.PunchState;

            // Work Code: bytes 32-33
            BitConverter.GetBytes(p.WorkCode).CopyTo(buffer, offset + 32);
        }
        return buffer;
    }

    public static uint EncodeZkTime(DateTime dt)
    {
        uint year = (uint)(dt.Year - 2000);
        uint month = (uint)(dt.Month - 1);
        uint day = (uint)(dt.Day - 1);
        uint hour = (uint)dt.Hour;
        uint minute = (uint)dt.Minute;
        uint second = (uint)dt.Second;

        uint t = year;
        t = t * 12 + month;
        t = t * 31 + day;
        t = t * 24 + hour;
        t = t * 60 + minute;
        t = t * 60 + second;
        return t;
    }

    private static byte[] BuildTcpPacket(ushort command, ushort sessionId, ushort replyId, byte[]? payload = null)
    {
        payload ??= [];
        int zkPayloadLen = 8 + payload.Length;

        var zkPacket = new byte[zkPayloadLen];
        BitConverter.GetBytes(command).CopyTo(zkPacket, 0);
        BitConverter.GetBytes((ushort)0).CopyTo(zkPacket, 2);
        BitConverter.GetBytes(sessionId).CopyTo(zkPacket, 4);
        BitConverter.GetBytes(replyId).CopyTo(zkPacket, 6);
        if (payload.Length > 0)
        {
            payload.CopyTo(zkPacket, 8);
        }

        ushort checksum = CalculateChecksum(zkPacket);
        BitConverter.GetBytes(checksum).CopyTo(zkPacket, 2);

        var tcpPacket = new byte[8 + zkPayloadLen];
        tcpPacket[0] = 0x50;
        tcpPacket[1] = 0x50;
        tcpPacket[2] = 0x82;
        tcpPacket[3] = 0x7D;
        BitConverter.GetBytes(zkPayloadLen).CopyTo(tcpPacket, 4);

        zkPacket.CopyTo(tcpPacket, 8);
        return tcpPacket;
    }

    private static async Task<byte[]?> ReadTcpPacketAsync(NetworkStream stream, CancellationToken ct)
    {
        var header = new byte[8];
        int read = 0;
        while (read < 8)
        {
            int r = await stream.ReadAsync(header.AsMemory(read, 8 - read), ct);
            if (r == 0) return null;
            read += r;
        }

        if (header[0] == 0x50 && header[1] == 0x50 && header[2] == 0x82 && header[3] == 0x7D)
        {
            int len = BitConverter.ToInt32(header, 4);
            if (len <= 0 || len > 65536) return null;

            var payload = new byte[len];
            int payloadRead = 0;
            while (payloadRead < len)
            {
                int r = await stream.ReadAsync(payload.AsMemory(payloadRead, len - payloadRead), ct);
                if (r == 0) break;
                payloadRead += r;
            }
            return payload;
        }

        return header;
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
        while (sum >> 16 != 0)
        {
            sum = (sum & 0xFFFF) + (sum >> 16);
        }
        return (ushort)~sum;
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _listener.Stop();
        if (_listenTask != null)
        {
            try
            {
                await _listenTask;
            }
            catch { }
        }
        _cts.Dispose();
    }
}
