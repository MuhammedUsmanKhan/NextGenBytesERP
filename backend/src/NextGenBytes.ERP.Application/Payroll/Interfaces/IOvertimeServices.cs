using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Payroll.DTOs;
using NextGenBytes.ERP.Domain.Payroll;

namespace NextGenBytes.ERP.Application.Payroll.Interfaces;

public interface IOvertimePolicyService
{
    Task<ApiResponse<List<OvertimePolicyResponse>>> GetAllPoliciesAsync(CancellationToken ct = default);
    Task<ApiResponse<OvertimePolicyResponse>> GetPolicyByIdAsync(Guid id, CancellationToken ct = default);
    Task<ApiResponse<OvertimePolicyResponse>> CreatePolicyAsync(CreateOvertimePolicyRequest request, string userId, CancellationToken ct = default);
    Task<ApiResponse<OvertimePolicyResponse>> UpdatePolicyAsync(Guid id, UpdateOvertimePolicyRequest request, string userId, CancellationToken ct = default);
    Task<ApiResponse<bool>> DeletePolicyAsync(Guid id, string userId, CancellationToken ct = default);
    Task<OvertimePolicyResolutionResult> ResolvePolicyAsync(Guid employeeId, DateOnly workDate, CancellationToken ct = default);
    Task<ApiResponse<bool>> AssignPolicyToEmployeeAsync(AssignEmployeeOvertimePolicyRequest request, string userId, CancellationToken ct = default);
    Task<ApiResponse<bool>> AssignPolicyToDepartmentAsync(Guid departmentId, Guid? policyId, string userId, CancellationToken ct = default);
}

public interface IOvertimeCalculationEngine
{
    Task ProcessDailyAttendanceOvertimeAsync(
        DailyAttendance dailyAttendance,
        Employee employee,
        EmployeeContract contract,
        ShiftDefinition? shift,
        CancellationToken ct = default);
}

public interface IOvertimeApprovalService
{
    Task<ApiResponse<List<OvertimeRequestResponse>>> GetRequestsAsync(OvertimeRequestFilter filter, CancellationToken ct = default);
    Task<ApiResponse<OvertimeRequestResponse>> CreatePreApprovalRequestAsync(CreatePreApprovalRequest request, string userId, CancellationToken ct = default);
    Task<ApiResponse<bool>> ApproveRequestAsync(Guid requestId, int? approvedMinutes, string userId, string? notes, CancellationToken ct = default);
    Task<ApiResponse<bool>> RejectRequestAsync(Guid requestId, string rejectionReason, string userId, CancellationToken ct = default);
    Task<ApiResponse<int>> BulkApproveRequestsAsync(BulkApproveOvertimeRequest request, string userId, CancellationToken ct = default);
    Task<ApiResponse<int>> BulkRejectRequestsAsync(BulkRejectOvertimeRequest request, string userId, CancellationToken ct = default);
}

public interface IMonthlyOvertimeAdjustmentService
{
    Task<ApiResponse<List<MonthlyOvertimeAdjustmentResponse>>> GetAdjustmentsAsync(string monthYear, Guid? employeeId, CancellationToken ct = default);
    Task<ApiResponse<MonthlyOvertimeAdjustmentResponse>> CreateAdjustmentAsync(CreateOvertimeAdjustmentRequest request, string userId, CancellationToken ct = default);
    Task<ApiResponse<bool>> ApproveAdjustmentAsync(Guid adjustmentId, string userId, CancellationToken ct = default);
    Task<ApiResponse<bool>> RejectAdjustmentAsync(Guid adjustmentId, string rejectionReason, string userId, CancellationToken ct = default);
}
