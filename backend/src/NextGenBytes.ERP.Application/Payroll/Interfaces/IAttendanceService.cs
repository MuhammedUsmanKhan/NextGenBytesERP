using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Payroll.DTOs;

namespace NextGenBytes.ERP.Application.Payroll.Interfaces;

public interface IAttendanceService
{
    Task<ApiResponse<List<AttendanceSummaryResponse>>> GetMonthAttendanceAsync(
        string monthYear,
        string? category = null,
        Guid? departmentId = null,
        string? search = null);

    Task<ApiResponse<AttendanceSummaryResponse>> UpsertAsync(
        UpsertAttendanceRequest request,
        string userId);

    Task<ApiResponse<int>> BulkUpsertAsync(
        BulkUpsertAttendanceRequest request,
        string userId);

    Task<ApiResponse<AttendanceSummaryResponse>> RevertBiometricAsync(
        Guid summaryId,
        RevertBiometricRequest request,
        string userId,
        CancellationToken ct = default);

    Task<ApiResponse<bool>> ForceRecalculateAsync(
        ForceRecalculateRequest request,
        string userId,
        CancellationToken ct = default);

    Task<ApiResponse<DailyAttendanceResponse>> CreateOrUpdateManualDailyAttendanceAsync(
        ManualDailyAttendanceRequest request,
        string userId,
        CancellationToken ct = default);

    Task<ApiResponse<ReconcileCalendarResponse>> ReconcileCalendarAsync(
        ReconcileCalendarRequest request,
        string userId,
        CancellationToken ct = default);

    Task<ApiResponse<List<AttendanceSummaryAuditDto>>> GetSummaryAuditHistoryAsync(
        Guid summaryId,
        CancellationToken ct = default);

    Task<ApiResponse<List<CompanyCalendarHolidayDto>>> GetHolidaysAsync(
        string? monthYear,
        CancellationToken ct = default);

    Task<ApiResponse<CompanyCalendarHolidayDto>> CreateHolidayAsync(
        CreateCompanyCalendarHolidayRequest request,
        string userId,
        CancellationToken ct = default);

    Task<ApiResponse<bool>> DeleteHolidayAsync(
        Guid id,
        string userId,
        CancellationToken ct = default);
}
