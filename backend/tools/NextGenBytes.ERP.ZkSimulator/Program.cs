using System.Net;
using System.Net.Sockets;
using System.Text;

namespace NextGenBytes.ERP.ZkSimulator;

public class Program
{
    private const ushort CMD_CONNECT = 1000;
    private const ushort CMD_EXIT = 1001;
    private const ushort CMD_ATTLOG_RRQ = 13;
    private const ushort CMD_ACK_OK = 2000;
    private const ushort CMD_ACK_ERROR = 2001;
    private const ushort CMD_PREPARE_DATA = 1500;
    private const ushort CMD_DATA = 1501;

    private static readonly List<MockPunchRecord> QueuedPunches = new();
    private static readonly object PunchLock = new();
    private static int _expectedCommKey = 0;
    private static int _port = 4370;

    public record MockPunchRecord(string UserId, DateTime Timestamp, byte PunchState = 0, ushort WorkCode = 0);

    public static async Task Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        if (args.Length > 0 && int.TryParse(args[0], out var customPort))
        {
            _port = customPort;
        }

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine(@"
╔══════════════════════════════════════════════════════════════════════════╗
║               ZKTeco K40 Virtual Biometric Terminal Simulator            ║
║                    NextGenBytes ERP - Port 4370 TCP Socket              ║
╚══════════════════════════════════════════════════════════════════════════╝");
        Console.ResetColor();

        TcpListener listener;
        try
        {
            listener = new TcpListener(IPAddress.Any, _port);
            listener.Start();
        }
        catch (SocketException ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"[ERROR] Could not bind to port {_port}: {ex.Message}");
            Console.WriteLine($"Hint: If port {_port} is already in use, run with another port: dotnet run -- 4371");
            Console.ResetColor();
            return;
        }

        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"[ONLINE] Simulator listening on TCP 0.0.0.0:{_port}");
        Console.WriteLine($"[STATUS] CommKey Authentication: {(_expectedCommKey == 0 ? "Disabled (0)" : _expectedCommKey.ToString())}");
        Console.WriteLine($"[INFO]   Add device in ERP UI with IP: 127.0.0.1 and Port: {_port}");
        Console.ResetColor();

        using var cts = new CancellationTokenSource();
        var serverTask = Task.Run(() => RunServerLoopAsync(listener, cts.Token));

        PrintMenu();

        while (!cts.Token.IsCancellationRequested)
        {
            Console.Write("\n[Select Scenario 1-8, C, or Q] > ");
            var key = Console.ReadLine()?.Trim().ToUpperInvariant();

            if (string.IsNullOrEmpty(key)) continue;

            if (key == "Q")
            {
                Console.WriteLine("Shutting down simulator...");
                cts.Cancel();
                break;
            }

            HandleScenario(key);
        }

        listener.Stop();
        try { await serverTask; } catch { }
    }

    private static void PrintMenu()
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine(@"
Available Test Scenarios:
  [1] Normal Day Shift             (08:00 In, 18:00 Out - EMP-001)
  [2] Day + Night Marathon Shift   (08:00, 18:00, 18:02, next-day 08:00 - Unscheduled Night Exception)
  [3] Post-Night Presence Gate     (Day 2 08:00 to 18:00 -> 4h Gate + 6h Overtime)
  [4] Rapid Duplicate Scans        (08:00:00 & 08:00:12 - Tests deduplication)
  [5] Single Punch Missing Out     (08:00 In only - Flags MISSING_CHECKOUT)
  [6] Unregistered Biometric ID    (User ID '9999' - Tests unmapped ID resilience)
  [7] Instant Live Punch           (Punches current time for EMP-001)
  [8] Toggle CommKey (Password)    (Current: " + (_expectedCommKey == 0 ? "0 / None" : _expectedCommKey.ToString()) + @")
  [C] Clear All Queued Punches     (Empties device buffer)
  [Q] Quit Simulator");
        Console.ResetColor();
    }

    private static void HandleScenario(string key)
    {
        var today = DateTime.Today;

        switch (key)
        {
            case "1":
                lock (PunchLock)
                {
                    QueuedPunches.Add(new MockPunchRecord("EMP-001", today.AddHours(8), 0));
                    QueuedPunches.Add(new MockPunchRecord("EMP-001", today.AddHours(18), 1));
                }
                LogSuccess("Injected Scenario A: Normal Day Shift (EMP-001 at 08:00 Check-In, 18:00 Check-Out).");
                break;

            case "2":
                lock (PunchLock)
                {
                    QueuedPunches.Add(new MockPunchRecord("EMP-001", today.AddHours(8), 0));
                    QueuedPunches.Add(new MockPunchRecord("EMP-001", today.AddHours(18), 1));
                    QueuedPunches.Add(new MockPunchRecord("EMP-001", today.AddHours(18).AddMinutes(2), 0));
                    QueuedPunches.Add(new MockPunchRecord("EMP-001", today.AddDays(1).AddHours(8), 1));
                }
                LogSuccess("Injected Scenario B: Day + Night Continuous Marathon (4 punches -> UNSCHEDULED_NIGHT_SHIFT).");
                break;

            case "3":
                lock (PunchLock)
                {
                    QueuedPunches.Add(new MockPunchRecord("EMP-001", today.AddDays(1).AddHours(8), 0));
                    QueuedPunches.Add(new MockPunchRecord("EMP-001", today.AddDays(1).AddHours(18), 1));
                }
                LogSuccess("Injected Scenario C: Day 2 Post-Night Shift (08:00 to 18:00 -> 4h Presence Gate + 6h OT).");
                break;

            case "4":
                lock (PunchLock)
                {
                    QueuedPunches.Add(new MockPunchRecord("EMP-001", today.AddHours(8), 0));
                    QueuedPunches.Add(new MockPunchRecord("EMP-001", today.AddHours(8).AddSeconds(12), 0));
                }
                LogSuccess("Injected Scenario D: Rapid Duplicate Scans (08:00:00 & 08:00:12).");
                break;

            case "5":
                lock (PunchLock)
                {
                    QueuedPunches.Add(new MockPunchRecord("EMP-001", today.AddHours(8), 0));
                }
                LogSuccess("Injected Scenario E: Single Punch (08:00 Check-In only -> MISSING_CHECKOUT).");
                break;

            case "6":
                lock (PunchLock)
                {
                    QueuedPunches.Add(new MockPunchRecord("9999", DateTime.Now, 0));
                }
                LogSuccess("Injected Scenario F: Unregistered Biometric ID '9999'.");
                break;

            case "7":
                lock (PunchLock)
                {
                    QueuedPunches.Add(new MockPunchRecord("EMP-001", DateTime.Now, 0));
                }
                LogSuccess($"Injected Live Punch right now for EMP-001 ({DateTime.Now:HH:mm:ss}).");
                break;

            case "8":
                _expectedCommKey = _expectedCommKey == 0 ? 123456 : 0;
                Console.ForegroundColor = ConsoleColor.Magenta;
                Console.WriteLine($"[SECURITY] CommKey changed to: {(_expectedCommKey == 0 ? "0 (None)" : _expectedCommKey.ToString())}");
                Console.ResetColor();
                break;

            case "C":
                lock (PunchLock)
                {
                    QueuedPunches.Clear();
                }
                Console.WriteLine("[BUFFER] Cleared all queued punches. Device memory is empty.");
                break;

            default:
                Console.WriteLine("Invalid option. Choose 1-8, C, or Q.");
                break;
        }

        lock (PunchLock)
        {
            Console.WriteLine($"[BUFFER STATUS] Currently holding {QueuedPunches.Count} punches ready for ERP sync.");
        }
    }

    private static void LogSuccess(string msg)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"[INJECTOR] {msg}");
        Console.ResetColor();
    }

    private static async Task RunServerLoopAsync(TcpListener listener, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(ct);
                _ = Task.Run(() => HandleClientAsync(client, ct), ct);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Console.WriteLine($"[SERVER ERROR] {ex.Message}");
        }
    }

    private static async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        var endpoint = client.Client.RemoteEndPoint?.ToString() ?? "Unknown";
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"\n[TCP] Connection established from {endpoint}");
        Console.ResetColor();

        using (client)
        await using (var stream = client.GetStream())
        {
            ushort sessionId = 0x4321;
            ushort replyId = 0;

            while (!ct.IsCancellationRequested && client.Connected)
            {
                var request = await ReadTcpPacketAsync(stream, ct);
                if (request == null || request.Length < 8) break;

                ushort cmd = BitConverter.ToUInt16(request, 0);
                byte[] payload = request.Length > 8 ? request[8..] : [];

                if (cmd == CMD_CONNECT)
                {
                    bool authOk = true;
                    if (_expectedCommKey != 0)
                    {
                        authOk = payload.Length >= 4 && BitConverter.ToInt32(payload, 0) == _expectedCommKey;
                    }

                    if (authOk)
                    {
                        Console.ForegroundColor = ConsoleColor.Green;
                        Console.WriteLine($"[TCP -> CMD_CONNECT] Auth Successful (CommKey verified). SessionId: 0x{sessionId:X4}");
                        Console.ResetColor();

                        var ok = BuildTcpPacket(CMD_ACK_OK, sessionId, replyId++);
                        await stream.WriteAsync(ok, ct);
                    }
                    else
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine($"[TCP -> CMD_CONNECT] Auth REJECTED: CommKey mismatch (Expected: {_expectedCommKey})");
                        Console.ResetColor();

                        var err = BuildTcpPacket(CMD_ACK_ERROR, 0, replyId++);
                        await stream.WriteAsync(err, ct);
                        break;
                    }
                }
                else if (cmd == CMD_ATTLOG_RRQ)
                {
                    byte[] recordsBytes;
                    int count;
                    lock (PunchLock)
                    {
                        count = QueuedPunches.Count;
                        recordsBytes = EncodeRecords(QueuedPunches);
                    }

                    Console.ForegroundColor = ConsoleColor.Blue;
                    Console.WriteLine($"[TCP -> CMD_ATTLOG_RRQ] ERP requested logs. Streaming {count} records ({recordsBytes.Length} bytes)...");
                    Console.ResetColor();

                    if (recordsBytes.Length == 0)
                    {
                        var emptyOk = BuildTcpPacket(CMD_ACK_OK, sessionId, replyId++);
                        await stream.WriteAsync(emptyOk, ct);
                        continue;
                    }

                    // 1. Send CMD_PREPARE_DATA (1500)
                    var prepPayload = BitConverter.GetBytes(recordsBytes.Length);
                    var prep = BuildTcpPacket(CMD_PREPARE_DATA, sessionId, replyId++, prepPayload);
                    await stream.WriteAsync(prep, ct);

                    // 2. Stream chunk packets
                    int offset = 0;
                    while (offset < recordsBytes.Length)
                    {
                        int chunkSize = Math.Min(1024, recordsBytes.Length - offset);
                        var chunk = new byte[chunkSize];
                        Array.Copy(recordsBytes, offset, chunk, 0, chunkSize);

                        var data = BuildTcpPacket(CMD_DATA, sessionId, replyId++, chunk);
                        await stream.WriteAsync(data, ct);
                        offset += chunkSize;
                    }

                    // 3. Final ACK
                    var done = BuildTcpPacket(CMD_ACK_OK, sessionId, replyId++);
                    await stream.WriteAsync(done, ct);

                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"[TCP -> CMD_ATTLOG_RRQ] Transfer completed successfully ({count} records delivered).");
                    Console.ResetColor();
                }
                else if (cmd == CMD_EXIT)
                {
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.WriteLine("[TCP -> CMD_EXIT] ERP closed session cleanly.");
                    Console.ResetColor();

                    var exitOk = BuildTcpPacket(CMD_ACK_OK, sessionId, replyId++);
                    await stream.WriteAsync(exitOk, ct);
                    break;
                }
            }
        }
    }

    private static byte[] EncodeRecords(List<MockPunchRecord> punches)
    {
        var buffer = new byte[punches.Count * 40];
        for (int i = 0; i < punches.Count; i++)
        {
            var p = punches[i];
            int offset = i * 40;

            var idBytes = Encoding.ASCII.GetBytes(p.UserId);
            Array.Copy(idBytes, 0, buffer, offset, Math.Min(idBytes.Length, 24));

            uint zkTime = EncodeZkTime(p.Timestamp);
            BitConverter.GetBytes(zkTime).CopyTo(buffer, offset + 24);

            buffer[offset + 28] = 1;
            buffer[offset + 29] = p.PunchState;
            BitConverter.GetBytes(p.WorkCode).CopyTo(buffer, offset + 30);
        }
        return buffer;
    }

    private static uint EncodeZkTime(DateTime dt)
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
}
