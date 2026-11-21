import api from "./axios"
import type { ApiResponse } from "@/types"
import type {
  OvertimePolicy,
  CreateOvertimePolicyRequest,
  UpdateOvertimePolicyRequest,
  AssignEmployeeOvertimePolicyRequest,
  OvertimePolicyResolutionResult,
  OvertimeRequestResponse,
  OvertimeRequestFilter,
  ApproveOvertimeRequest,
  RejectOvertimeRequest,
  BulkApproveOvertimeRequest,
  BulkRejectOvertimeRequest,
  CreatePreApprovalRequest,
  MonthlyOvertimeAdjustmentResponse,
  CreateOvertimeAdjustmentRequest,
} from "@/types/overtime.types"

// --- Overtime Policies ---

export async function getAllOvertimePolicies() {
  const response = await api.get<ApiResponse<OvertimePolicy[]>>("/api/v1/overtime-policies")
  return response.data.data
}

export async function getOvertimePolicyById(id: string) {
  const response = await api.get<ApiResponse<OvertimePolicy>>(`/api/v1/overtime-policies/${id}`)
  return response.data.data
}

export async function createOvertimePolicy(data: CreateOvertimePolicyRequest) {
  const response = await api.post<ApiResponse<OvertimePolicy>>("/api/v1/overtime-policies", data)
  return response.data.data
}

export async function updateOvertimePolicy(id: string, data: UpdateOvertimePolicyRequest) {
  const response = await api.put<ApiResponse<OvertimePolicy>>(`/api/v1/overtime-policies/${id}`, data)
  return response.data.data
}

export async function deleteOvertimePolicy(id: string) {
  const response = await api.delete<ApiResponse<boolean>>(`/api/v1/overtime-policies/${id}`)
  return response.data.data
}

export async function resolveOvertimePolicy(employeeId: string, workDate: string) {
  const response = await api.get<ApiResponse<OvertimePolicyResolutionResult>>("/api/v1/overtime-policies/resolve", {
    params: { employeeId, workDate },
  })
  return response.data.data
}

export async function assignOvertimePolicyToEmployee(data: AssignEmployeeOvertimePolicyRequest) {
  const response = await api.post<ApiResponse<boolean>>("/api/v1/overtime-policies/assign-employee", data)
  return response.data.data
}

export async function assignOvertimePolicyToDepartment(departmentId: string, policyId?: string | null) {
  const response = await api.post<ApiResponse<boolean>>(
    `/api/v1/overtime-policies/assign-department/${departmentId}`,
    null,
    { params: { policyId: policyId ?? undefined } }
  )
  return response.data.data
}

// --- Overtime Approvals ---

export async function getOvertimeRequests(filter: OvertimeRequestFilter) {
  const response = await api.get<ApiResponse<OvertimeRequestResponse[]>>("/api/v1/overtime-approvals", {
    params: filter,
  })
  return response.data.data
}

export async function createPreApprovalRequest(data: CreatePreApprovalRequest) {
  const response = await api.post<ApiResponse<OvertimeRequestResponse>>("/api/v1/overtime-approvals/pre-approval", data)
  return response.data.data
}

export async function approveOvertimeRequest(id: string, data: ApproveOvertimeRequest) {
  const response = await api.post<ApiResponse<boolean>>(`/api/v1/overtime-approvals/${id}/approve`, data)
  return response.data.data
}

export async function rejectOvertimeRequest(id: string, data: RejectOvertimeRequest) {
  const response = await api.post<ApiResponse<boolean>>(`/api/v1/overtime-approvals/${id}/reject`, data)
  return response.data.data
}

export async function bulkApproveOvertimeRequests(data: BulkApproveOvertimeRequest) {
  const response = await api.post<ApiResponse<number>>("/api/v1/overtime-approvals/bulk-approve", data)
  return response.data.data
}

export async function bulkRejectOvertimeRequests(data: BulkRejectOvertimeRequest) {
  const response = await api.post<ApiResponse<number>>("/api/v1/overtime-approvals/bulk-reject", data)
  return response.data.data
}

// --- Monthly Manual Overtime Adjustments ---

export async function getOvertimeAdjustments(monthYear: string, employeeId?: string) {
  const response = await api.get<ApiResponse<MonthlyOvertimeAdjustmentResponse[]>>("/api/v1/overtime-adjustments", {
    params: { monthYear, employeeId: employeeId ?? undefined },
  })
  return response.data.data
}

export async function createOvertimeAdjustment(data: CreateOvertimeAdjustmentRequest) {
  const response = await api.post<ApiResponse<MonthlyOvertimeAdjustmentResponse>>("/api/v1/overtime-adjustments", data)
  return response.data.data
}

export async function approveOvertimeAdjustment(id: string) {
  const response = await api.post<ApiResponse<boolean>>(`/api/v1/overtime-adjustments/${id}/approve`)
  return response.data.data
}

export async function rejectOvertimeAdjustment(id: string, rejectionReason: string) {
  const response = await api.post<ApiResponse<boolean>>(`/api/v1/overtime-adjustments/${id}/reject`, {
    rejectionReason,
  })
  return response.data.data
}
