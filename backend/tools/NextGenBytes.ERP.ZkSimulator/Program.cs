using System.Net;
using System.Net.Sockets;
using System.Text;

namespace NextGenBytes.ERP.ZkSimulator;

public class Program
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

    private static readonly List<MockPunchRecord> QueuedPunches = new();
    private static readonly object PunchLock = new();
    private static int _expectedCommKey = 0;
    private static int _port = 4370;
    private static string _targetEmployeeId = "30"; // Defaults to MOOSA BALOCH (Biometric ID: 30, Code: EMP-LAB-017)
    private static DateTime _testShiftDate = new DateTime(2026, 11, 25); // Clean working days (Nov 25 Wed & Nov 26 Thu)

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
Active Target Employee : " + _targetEmployeeId + @" (Matches your DB Biometric ID / Code)
Active Test Shift Dates: " + _testShiftDate.ToString("yyyy-MM-dd") + @" (Day 1) -> " + _testShiftDate.AddDays(1).ToString("yyyy-MM-dd") + @" (Day 2)

Available Test Scenarios:
  [1] Normal Day Shift             (08:00 In, 18:00 Out on " + _testShiftDate.ToString("yyyy-MM-dd") + @")
  [2] Continuous 24h Marathon      (Day 1 08:00-18:00, Night 18:02-08:00 -> UNSCHEDULED_NIGHT_SHIFT)
  [3] Complete 34h Marathon + OT   (Day 1 + Night + Day 2 Full 10h -> 4h Gate + 6.0h Overtime at 1.5x)
  [4] Post-Night 4h Gate Pass      (Day 1 + Night + Day 2 Gate Pass until 12:00 -> Marked Present, 0h OT)
  [5] Rapid Duplicate Scans        (08:00:00 & 08:00:12 - Tests deduplication)
  [6] Single Punch Missing Out     (08:00 In only - Flags MISSING_CHECKOUT)
  [7] Unregistered Biometric ID    (User ID '9999' - Tests unmapped ID warning toast)
  [8] Instant Live Punch           (Punches current system time right now for " + _targetEmployeeId + @")
  [T] Change Target Employee ID    (Current: " + _targetEmployeeId + @")
  [D] Change Shift Test Date       (Current: " + _testShiftDate.ToString("yyyy-MM-dd") + @")
  [K] Toggle CommKey (Password)    (Current: " + (_expectedCommKey == 0 ? "0 / None" : _expectedCommKey.ToString()) + @")
  [C] Clear All Queued Punches     (Empties device buffer)
  [Q] Quit Simulator");
        Console.ResetColor();
    }

    private static void HandleScenario(string key)
    {
        switch (key.ToUpperInvariant())
        {
            case "1":
                lock (PunchLock)
                {
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddHours(8), 0));
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddHours(18), 1));
                }
                LogSuccess($"Injected Scenario 1: Normal Day Shift ({_targetEmployeeId} on {_testShiftDate:yyyy-MM-dd} at 08:00 In, 18:00 Out).");
                break;

            case "2":
                lock (PunchLock)
                {
                    // Day 1: 08:00 to 18:00
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddHours(8), 0));
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddHours(18), 1));
                    // Night: 18:02 to Day 2 08:00
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddHours(18).AddMinutes(2), 0));
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddDays(1).AddHours(8), 1));
                }
                LogSuccess($"Injected Scenario 2: Continuous 24h Marathon ({_targetEmployeeId} on {_testShiftDate:yyyy-MM-dd} -> 4 punches -> UNSCHEDULED_NIGHT_SHIFT).");
                break;

            case "3":
                lock (PunchLock)
                {
                    // Day 1: 08:00 to 18:00 (10h Day Shift)
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddHours(8), 0));
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddHours(18), 1));
                    // Night: 18:02 to Day 2 08:00 (Night Shift)
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddHours(18).AddMinutes(2), 0));
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddDays(1).AddHours(8), 1));
                    // Day 2: 08:05 to 18:05 (10h Duty -> 4h Base Presence Gate + 6.0h Overtime!)
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddDays(1).AddHours(8).AddMinutes(5), 0));
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddDays(1).AddHours(18).AddMinutes(5), 1));
                }
                LogSuccess($"Injected Scenario 3: Complete 34h Double-Duty ({_targetEmployeeId} on {_testShiftDate:yyyy-MM-dd} & {_testShiftDate.AddDays(1):yyyy-MM-dd} -> 6 punches -> Day 2: 4h Gate + 6.0h Overtime at 1.5x).");
                break;

            case "4":
                lock (PunchLock)
                {
                    // Day 1: 08:00 to 18:00 (10h Day Shift)
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddHours(8), 0));
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddHours(18), 1));
                    // Night: 18:02 to Day 2 08:00 (Night Shift)
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddHours(18).AddMinutes(2), 0));
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddDays(1).AddHours(8), 1));
                    // Day 2: 08:05 to 12:00 (4h Gate Pass completed -> Marked PRESENT, 0h Overtime, 0m Early Leave)
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddDays(1).AddHours(8).AddMinutes(5), 0));
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddDays(1).AddHours(12), 1));
                }
                LogSuccess($"Injected Scenario 4: Post-Night 4h Gate Pass ({_targetEmployeeId} on {_testShiftDate:yyyy-MM-dd} & {_testShiftDate.AddDays(1):yyyy-MM-dd} -> 6 punches -> Day 2: Marked PRESENT, 0h Overtime, 0m Early Leave).");
                break;

            case "5":
                lock (PunchLock)
                {
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddHours(8), 0));
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddHours(8).AddSeconds(12), 0));
                }
                LogSuccess($"Injected Scenario 5: Rapid Duplicate Scans ({_targetEmployeeId} at 08:00:00 & 08:00:12).");
                break;

            case "6":
                lock (PunchLock)
                {
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, _testShiftDate.AddHours(8), 0));
                }
                LogSuccess($"Injected Scenario 6: Single Punch ({_targetEmployeeId} 08:00 Check-In only -> MISSING_CHECKOUT).");
                break;

            case "7":
                lock (PunchLock)
                {
                    QueuedPunches.Add(new MockPunchRecord("9999", DateTime.Now, 0));
                }
                LogSuccess("Injected Scenario 7: Unregistered Biometric ID '9999' (will trigger Warning Toast).");
                break;

            case "8":
                lock (PunchLock)
                {
                    QueuedPunches.Add(new MockPunchRecord(_targetEmployeeId, DateTime.Now, 0));
                }
                LogSuccess($"Injected Live Punch right now for {_targetEmployeeId} ({DateTime.Now:HH:mm:ss}).");
                break;

            case "T":
                Console.Write("\nEnter Employee Biometric ID or Code (e.g. 30, 34, 27, 17, 14, EMP-LAB-017): ");
                var newId = Console.ReadLine()?.Trim();
                if (!string.IsNullOrWhiteSpace(newId))
                {
                    _targetEmployeeId = newId;
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"[CONFIG] Target Employee set to: {_targetEmployeeId}");
                    Console.ResetColor();
                }
                break;

            case "D":
                Console.Write($"\nEnter Start Date for Day 1 (yyyy-MM-dd) [Current: {_testShiftDate:yyyy-MM-dd}]: ");
                var dateInput = Console.ReadLine()?.Trim();
                if (DateTime.TryParse(dateInput, out var parsedDate))
                {
                    _testShiftDate = parsedDate.Date;
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"[CONFIG] Test Shift Start Date set to: {_testShiftDate:yyyy-MM-dd}");
                    Console.ResetColor();
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("[ERROR] Invalid date format. Please use yyyy-MM-dd.");
                    Console.ResetColor();
                }
                break;

            case "K":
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
                Console.WriteLine("Invalid option. Choose 1-8, T, D, K, C, or Q.");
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
                else if (cmd == CMD_DISABLEDEVICE || cmd == CMD_ENABLEDEVICE)
                {
                    var ok = BuildTcpPacket(CMD_ACK_OK, sessionId, replyId++);
                    await stream.WriteAsync(ok, ct);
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
                else
                {
                    var err = BuildTcpPacket(CMD_ACK_ERROR, sessionId, replyId++);
                    await stream.WriteAsync(err, ct);
                }
            }
        }
    }

    private static byte[] EncodeRecords(List<MockPunchRecord> punches)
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
