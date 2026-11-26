using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NextGenBytes.ERP.Infrastructure.Payroll.Services;
using NextGenBytes.ERP.UnitTests.Payroll.Fixtures;

namespace NextGenBytes.ERP.UnitTests.Payroll;

public class ZkDeviceClientIntegrationTests
{
    private readonly ZkDeviceClient _client;

    public ZkDeviceClientIntegrationTests()
    {
        _client = new ZkDeviceClient(NullLogger<ZkDeviceClient>.Instance);
    }

    [Fact]
    public async Task TestConnectionAsync_ShouldSucceed_WhenMockServerIsOnline()
    {
        await using var server = new ZkK40MockServer();

        var isConnected = await _client.TestConnectionAsync("127.0.0.1", server.Port, commKey: 0);

        isConnected.Should().BeTrue();
        server.ConnectionCount.Should().Be(1);
    }

    [Fact]
    public async Task TestConnectionAsync_ShouldSucceed_WhenCommKeyMatches()
    {
        const int expectedKey = 998877;
        await using var server = new ZkK40MockServer(expectedCommKey: expectedKey);

        var isConnected = await _client.TestConnectionAsync("127.0.0.1", server.Port, commKey: expectedKey);

        isConnected.Should().BeTrue();
        server.ConnectionCount.Should().Be(1);
    }

    [Fact]
    public async Task TestConnectionAsync_ShouldFail_WhenCommKeyIsWrong()
    {
        const int expectedKey = 998877;
        await using var server = new ZkK40MockServer(expectedCommKey: expectedKey);

        var isConnected = await _client.TestConnectionAsync("127.0.0.1", server.Port, commKey: 111111);

        isConnected.Should().BeFalse();
    }

    [Fact]
    public async Task PullAttendanceLogsAsync_ShouldReturnEmptyList_WhenNoLogsQueued()
    {
        await using var server = new ZkK40MockServer();

        var logs = await _client.PullAttendanceLogsAsync("127.0.0.1", server.Port);

        logs.Should().BeEmpty();
        server.ReadLogsRequestCount.Should().Be(1);
    }

    [Fact]
    public async Task PullAttendanceLogsAsync_ShouldParseNormalDayShiftPunches()
    {
        await using var server = new ZkK40MockServer();

        var tIn = new DateTime(2026, 11, 20, 8, 0, 0);
        var tOut = new DateTime(2026, 11, 20, 18, 0, 0);

        server.EnqueuePunch("EMP001", tIn, punchState: 0);
        server.EnqueuePunch("EMP001", tOut, punchState: 1);

        var logs = await _client.PullAttendanceLogsAsync("127.0.0.1", server.Port);

        logs.Should().HaveCount(2);
        logs[0].BiometricDeviceId.Should().Be("EMP001");
        logs[0].Timestamp.Should().Be(tIn);
        logs[0].PunchState.Should().Be(0);

        logs[1].BiometricDeviceId.Should().Be("EMP001");
        logs[1].Timestamp.Should().Be(tOut);
        logs[1].PunchState.Should().Be(1);
    }

    [Fact]
    public async Task PullAttendanceLogsAsync_ShouldParseContinuousMarathonDoubleShiftPunches()
    {
        await using var server = new ZkK40MockServer();

        // 4 Punches: Day In, Day Out, Night In, Next-day Night Out
        var p1 = new DateTime(2026, 11, 20, 8, 0, 0);
        var p2 = new DateTime(2026, 11, 20, 18, 0, 0);
        var p3 = new DateTime(2026, 11, 20, 18, 2, 0);
        var p4 = new DateTime(2026, 11, 21, 8, 0, 0);

        server.EnqueuePunch("EMP002", p1, punchState: 0);
        server.EnqueuePunch("EMP002", p2, punchState: 1);
        server.EnqueuePunch("EMP002", p3, punchState: 0);
        server.EnqueuePunch("EMP002", p4, punchState: 1);

        var logs = await _client.PullAttendanceLogsAsync("127.0.0.1", server.Port);

        logs.Should().HaveCount(4);
        logs.Select(l => l.Timestamp).Should().ContainInOrder(p1, p2, p3, p4);
    }

    [Fact]
    public async Task PullAttendanceLogsAsync_ShouldHandleLargeBufferWithChunking()
    {
        await using var server = new ZkK40MockServer();

        // Enqueue 100 punches (4,000 bytes > 1,024 byte chunk boundary, testing CMD_PREPARE_DATA 1500)
        var baseTime = new DateTime(2026, 11, 1, 8, 0, 0);
        for (int i = 0; i < 100; i++)
        {
            server.EnqueuePunch($"E{i:D4}", baseTime.AddHours(i), punchState: (byte)(i % 2));
        }

        var logs = await _client.PullAttendanceLogsAsync("127.0.0.1", server.Port);

        logs.Should().HaveCount(100);
        logs[0].BiometricDeviceId.Should().Be("E0000");
        logs[99].BiometricDeviceId.Should().Be("E0099");
    }

    [Fact]
    public async Task PullAttendanceLogsAsync_ShouldUseBufferedRead_WhenDeviceSupportsCmdDataWrrq()
    {
        await using var server = new ZkK40MockServer { SupportBufferedRead = true };

        var t1 = new DateTime(2026, 11, 24, 9, 0, 0);
        var t2 = new DateTime(2026, 11, 24, 18, 0, 0);
        server.EnqueuePunch("78", t1, punchState: 0);
        server.EnqueuePunch("78", t2, punchState: 1);

        var logs = await _client.PullAttendanceLogsAsync("127.0.0.1", server.Port);

        server.BufferedReadRequestCount.Should().Be(1);
        server.ReadLogsRequestCount.Should().Be(0);
        logs.Should().HaveCount(2);
        logs[0].BiometricDeviceId.Should().Be("78");
        logs[0].Timestamp.Should().Be(t1);
        logs[1].BiometricDeviceId.Should().Be("78");
        logs[1].Timestamp.Should().Be(t2);
    }

    [Theory]
    [InlineData(2026, 11, 20, 8, 0, 0)]
    [InlineData(2026, 1, 1, 0, 0, 0)]
    [InlineData(2026, 12, 31, 23, 59, 59)]
    [InlineData(2028, 2, 29, 12, 30, 45)] // Leap year
    public void TimestampEncoding_ShouldRoundtripAccurately(int year, int month, int day, int hour, int minute, int second)
    {
        var expected = new DateTime(year, month, day, hour, minute, second);
        uint raw = ZkK40MockServer.EncodeZkTime(expected);
        var decoded = ZkDeviceClient.DecodeZkTime(raw);

        decoded.Should().Be(expected);
    }
}
