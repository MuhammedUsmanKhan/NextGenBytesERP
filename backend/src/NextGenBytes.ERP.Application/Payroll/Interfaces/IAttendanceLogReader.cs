using NextGenBytes.ERP.Application.Payroll.DTOs;

namespace NextGenBytes.ERP.Application.Payroll.Interfaces;

public interface IAttendanceLogReader
{
    List<ParsedPunchDto> Parse(byte[] buffer);
}
