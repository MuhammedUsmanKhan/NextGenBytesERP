using System.Text;
using FluentAssertions;
using NextGenBytes.ERP.Infrastructure.Payroll.Services.Readers;

namespace NextGenBytes.ERP.UnitTests.Payroll;

public class K40TftReaderTests
{
    private readonly K40TftReader _reader = new();

    [Fact]
    public void Parse_ShouldExtractCleanEmployeeId_FromRealK40WireFormat()
    {
        // Real K40 wire layout:
        // [4-byte total size: 40]
        // [Record: UID (2B) = 1, User ID (24B) = "30", Status (1B) = 1, Timestamp (4B) = 2026-11-24 12:00:00, Punch (1B) = 0, WorkCode (8B)]
        var buffer = new byte[44];
        BitConverter.GetBytes(40).CopyTo(buffer, 0); // 4-byte prefix

        int offset = 4;
        BitConverter.GetBytes((ushort)1).CopyTo(buffer, offset); // UID: 1
        var idBytes = Encoding.ASCII.GetBytes("30");
        Array.Copy(idBytes, 0, buffer, offset + 2, idBytes.Length); // User ID at offset + 2

        buffer[offset + 26] = 1; // Fingerprint
        var testDt = new DateTime(2026, 11, 24, 12, 0, 0);
        uint zkTime = ZkTimeHelper.EncodeZkTime(testDt);
        BitConverter.GetBytes(zkTime).CopyTo(buffer, offset + 27); // Timestamp at offset + 27
        buffer[offset + 31] = 0; // Check-In

        var punches = _reader.Parse(buffer);

        punches.Should().HaveCount(1);
        punches[0].BiometricDeviceId.Should().Be("30");
        punches[0].Timestamp.Should().Be(testDt);
        punches[0].PunchState.Should().Be(0);
    }

    [Fact]
    public void Parse_ShouldExtractEmployeeCode_WithAlphanumericId()
    {
        var buffer = new byte[44];
        BitConverter.GetBytes(40).CopyTo(buffer, 0);

        int offset = 4;
        BitConverter.GetBytes((ushort)42).CopyTo(buffer, offset);
        var idBytes = Encoding.ASCII.GetBytes("EMP-LAB-017");
        Array.Copy(idBytes, 0, buffer, offset + 2, idBytes.Length);

        buffer[offset + 26] = 1;
        var testDt = new DateTime(2026, 11, 24, 18, 5, 0);
        uint zkTime = ZkTimeHelper.EncodeZkTime(testDt);
        BitConverter.GetBytes(zkTime).CopyTo(buffer, offset + 27);
        buffer[offset + 31] = 1; // Check-Out

        var punches = _reader.Parse(buffer);

        punches.Should().HaveCount(1);
        punches[0].BiometricDeviceId.Should().Be("EMP-LAB-017");
        punches[0].Timestamp.Should().Be(testDt);
        punches[0].PunchState.Should().Be(1);
    }

    [Fact]
    public void Parse_ShouldParseMultipleRecords_FromRealK40WireFormat()
    {
        var buffer = new byte[4 + (2 * 40)];
        BitConverter.GetBytes(80).CopyTo(buffer, 0);

        var dt1 = new DateTime(2026, 11, 24, 8, 0, 0);
        var dt2 = new DateTime(2026, 11, 24, 18, 0, 0);

        // Record 1
        int off1 = 4;
        BitConverter.GetBytes((ushort)1).CopyTo(buffer, off1);
        Array.Copy(Encoding.ASCII.GetBytes("30"), 0, buffer, off1 + 2, 2);
        BitConverter.GetBytes(ZkTimeHelper.EncodeZkTime(dt1)).CopyTo(buffer, off1 + 27);
        buffer[off1 + 31] = 0;

        // Record 2
        int off2 = 44;
        BitConverter.GetBytes((ushort)2).CopyTo(buffer, off2);
        Array.Copy(Encoding.ASCII.GetBytes("30"), 0, buffer, off2 + 2, 2);
        BitConverter.GetBytes(ZkTimeHelper.EncodeZkTime(dt2)).CopyTo(buffer, off2 + 27);
        buffer[off2 + 31] = 1;

        var punches = _reader.Parse(buffer);

        punches.Should().HaveCount(2);
        punches[0].BiometricDeviceId.Should().Be("30");
        punches[0].Timestamp.Should().Be(dt1);
        punches[0].PunchState.Should().Be(0);

        punches[1].BiometricDeviceId.Should().Be("30");
        punches[1].Timestamp.Should().Be(dt2);
        punches[1].PunchState.Should().Be(1);
    }

    [Fact]
    public void Parse_ShouldFallbackGracefully_ToSimulatorLegacyLayout()
    {
        // Simulator layout: no 4-byte prefix, User ID at offset 0, timestamp at offset 24
        var buffer = new byte[40];
        Array.Copy(Encoding.ASCII.GetBytes("30"), 0, buffer, 0, 2);
        var testDt = new DateTime(2026, 11, 25, 8, 0, 0);
        BitConverter.GetBytes(ZkTimeHelper.EncodeZkTime(testDt)).CopyTo(buffer, 24);
        buffer[29] = 0; // Check-In

        var punches = _reader.Parse(buffer);

        punches.Should().HaveCount(1);
        punches[0].BiometricDeviceId.Should().Be("30");
        punches[0].Timestamp.Should().Be(testDt);
    }

    [Fact]
    public void Parse_ShouldReturnEmpty_WhenBufferIsEmptyOrTruncated()
    {
        _reader.Parse([]).Should().BeEmpty();
        _reader.Parse(new byte[10]).Should().BeEmpty();
    }

    [Fact]
    public void Parse_ShouldFallbackToUidInteger_WhenAsciiUserIdIsNullPaddedEmpty()
    {
        // Simulates real K40 device where bytes 2-25 and trailing reserved bytes are null-padded
        // and the 2-byte UID at offset 0-1 contains the internal device user ID (pyzk fallback).
        var buffer = new byte[44];
        BitConverter.GetBytes(40).CopyTo(buffer, 0); // 4-byte prefix

        int offset = 4;
        BitConverter.GetBytes((ushort)78).CopyTo(buffer, offset); // UID = 78

        buffer[offset + 26] = 4; // Status: card
        var testDt = new DateTime(2026, 11, 24, 9, 30, 0);
        uint zkTime = ZkTimeHelper.EncodeZkTime(testDt);
        BitConverter.GetBytes(zkTime).CopyTo(buffer, offset + 27); // Timestamp
        buffer[offset + 31] = 0; // Check-In

        var punches = _reader.Parse(buffer);

        punches.Should().HaveCount(1);
        punches[0].BiometricDeviceId.Should().Be("78");
        punches[0].Timestamp.Should().Be(testDt);
        punches[0].PunchState.Should().Be(0);
    }

    [Fact]
    public void Parse_ShouldRejectCorruptedBinaryNoise_EvenWhenUidAndTimestampRangeMatch()
    {
        // Simulates binary noise / flash corruption where bytes 2-25 contain non-zero garbage
        // and trailing bytes are non-zero — must NOT emit phantom numeric UIDs like 4585.
        var buffer = new byte[44];
        BitConverter.GetBytes(40).CopyTo(buffer, 0);

        int offset = 4;
        BitConverter.GetBytes((ushort)4585).CopyTo(buffer, offset);
        for (int i = 2; i < 26; i++)
            buffer[offset + i] = (byte)(0x80 + (i % 40));
        buffer[offset + 26] = 1;
        BitConverter.GetBytes(ZkTimeHelper.EncodeZkTime(new DateTime(2026, 11, 24, 9, 30, 0))).CopyTo(buffer, offset + 27);
        for (int i = 34; i < 40; i++)
            buffer[offset + i] = 0x99;

        var punches = _reader.Parse(buffer);

        punches.Should().BeEmpty();
    }

    [Fact]
    public void Parse_ShouldPreferAsciiUserId_OverUid_WhenAsciiIsValid()
    {
        // When the device stores a valid ASCII user ID (e.g. "EMP-001"), it should be preferred
        // over the raw integer UID.
        var buffer = new byte[44];
        BitConverter.GetBytes(40).CopyTo(buffer, 0);

        int offset = 4;
        BitConverter.GetBytes((ushort)5).CopyTo(buffer, offset); // UID = 5
        var idBytes = Encoding.ASCII.GetBytes("78"); // ASCII user ID
        Array.Copy(idBytes, 0, buffer, offset + 2, idBytes.Length);

        buffer[offset + 26] = 0;
        var testDt = new DateTime(2026, 11, 24, 10, 0, 0);
        BitConverter.GetBytes(ZkTimeHelper.EncodeZkTime(testDt)).CopyTo(buffer, offset + 27);
        buffer[offset + 31] = 0;

        var punches = _reader.Parse(buffer);

        punches.Should().HaveCount(1);
        punches[0].BiometricDeviceId.Should().Be("78"); // Prefers ASCII "78" over UID=5
    }

    [Fact]
    public void AttendanceLogReaderFactory_ShouldSelectCorrectReader()
    {
        var k40Reader = AttendanceLogReaderFactory.Create("ZKTeco K40");
        k40Reader.Should().BeOfType<K40TftReader>();

        var defaultReader = AttendanceLogReaderFactory.Create(null);
        defaultReader.Should().BeOfType<K40TftReader>();

        var legacyReader = AttendanceLogReaderFactory.Create("ZKTeco BW Legacy");
        legacyReader.Should().BeOfType<LegacyCompactReader>();
    }
}
