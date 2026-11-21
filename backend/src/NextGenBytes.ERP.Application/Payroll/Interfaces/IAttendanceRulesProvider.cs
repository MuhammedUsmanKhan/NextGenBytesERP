using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Payroll.DTOs;

namespace NextGenBytes.ERP.Application.Payroll.Interfaces;

public interface IAttendanceRulesProvider
{
    Task<AttendanceRulesDto> GetRulesAsync(CancellationToken ct = default);
    Task<ApiResponse<AttendanceRulesDto>> UpdateRulesAsync(UpdateAttendanceRulesRequest request, string userId, CancellationToken ct = default);
}
