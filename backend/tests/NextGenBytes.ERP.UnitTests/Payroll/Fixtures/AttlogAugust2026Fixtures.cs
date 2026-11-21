using NextGenBytes.ERP.Domain.Payroll;

namespace NextGenBytes.ERP.UnitTests.Payroll.Fixtures;

public static class AttlogAugust2026Fixtures
{
    public static List<RawPunchLog> GetNavaidShaikhPunches(Guid employeeId) =>
    [
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 1, 7, 58, 57) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 1, 18, 6, 26) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 3, 18, 16, 17) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 4, 18, 9, 51) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 7, 8, 8, 26) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 7, 18, 2, 43) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 8, 8, 4, 49) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 8, 19, 5, 57) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 10, 8, 0, 52) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 10, 18, 9, 41) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 11, 8, 5, 59) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 11, 18, 6, 51) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 11, 18, 6, 51) }, // Duplicate punch
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 12, 8, 4, 45) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 12, 18, 2, 24) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 15, 8, 13, 17) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 15, 18, 6, 26) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 17, 8, 8, 56) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 17, 18, 4, 50) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 18, 8, 9, 10) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 18, 18, 9, 39) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 19, 8, 2, 0) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 19, 18, 8, 3) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 21, 8, 1, 19) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 21, 18, 6, 26) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 22, 8, 2, 49) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 22, 18, 8, 35) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 24, 8, 5, 14) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 24, 18, 10, 0) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 25, 8, 3, 14) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 25, 18, 12, 59) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 27, 8, 6, 50) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 28, 8, 5, 9) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 28, 18, 6, 44) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 29, 7, 58, 58) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 29, 18, 17, 38) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 31, 7, 51, 44) }
    ];

    public static List<RawPunchLog> GetAbdulRasheedPunches(Guid employeeId) =>
    [
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 1, 8, 5, 8) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 1, 18, 5, 56) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 3, 18, 16, 1) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 4, 18, 10, 15) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 5, 18, 21, 16) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 7, 8, 4, 15) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 7, 18, 3, 19) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 8, 8, 0, 54) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 8, 18, 9, 47) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 10, 8, 8, 23) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 10, 18, 9, 17) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 11, 8, 6, 30) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 11, 18, 6, 41) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 12, 8, 13, 1) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 12, 18, 2, 4) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 13, 8, 3, 10) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 13, 18, 4, 27) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 15, 8, 6, 4) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 15, 18, 7, 13) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 17, 8, 10, 6) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 17, 18, 4, 42) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 18, 8, 3, 2) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 18, 18, 10, 32) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 19, 8, 11, 3) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 19, 18, 7, 8) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 21, 8, 5, 42) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 21, 18, 6, 34) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 22, 8, 4, 51) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 22, 18, 8, 28) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 25, 8, 6, 13) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 25, 18, 12, 32) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 27, 8, 2, 5) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 28, 7, 59, 51) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 28, 18, 7, 17) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 29, 8, 1, 17) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 29, 18, 6, 5) },
        new() { EmployeeId = employeeId, PunchTimestamp = new DateTime(2026, 8, 31, 8, 6, 19) }
    ];
}
