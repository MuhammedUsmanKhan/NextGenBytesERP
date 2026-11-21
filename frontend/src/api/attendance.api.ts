import api from "./axios"
import type { ApiResponse } from "@/types"
import type {
  AttendanceSummaryDto,
  UpsertAttendanceRequest,
  BulkUpsertAttendanceRequest,
  RevertBiometricRequest,
  ForceRecalculateRequest,
  ManualDailyAttendanceRequest,
  AttendanceSummaryAuditDto,
  AttendanceFilterParams,
} from "@/types/attendance.types"
import type { DailyAttendanceDto } from "@/types/biometric-attendance.types"

export async function getMonthAttendance(params: AttendanceFilterParams) {
  const response = await api.get<ApiResponse<AttendanceSummaryDto[]>>("/api/v1/attendance", { params })
  return response.data.data
}

export async function upsertAttendance(data: UpsertAttendanceRequest) {
  const response = await api.post<ApiResponse<AttendanceSummaryDto>>("/api/v1/attendance/upsert", data)
  return response.data.data
}

export async function bulkUpsertAttendance(data: BulkUpsertAttendanceRequest) {
  const response = await api.post<ApiResponse<number>>("/api/v1/attendance/bulk-upsert", data)
  return response.data.data
}

export async function revertBiometric(id: string, request: RevertBiometricRequest) {
  const response = await api.post<ApiResponse<AttendanceSummaryDto>>(`/api/v1/attendance/${id}/revert-biometric`, request)
  return response.data.data
}

export async function forceRecalculate(request: ForceRecalculateRequest) {
  const response = await api.post<ApiResponse<boolean>>("/api/v1/attendance/force-recalculate", request)
  return response.data.data
}

export async function createOrUpdateManualDailyAttendance(request: ManualDailyAttendanceRequest) {
  const response = await api.post<ApiResponse<DailyAttendanceDto>>("/api/v1/attendance/daily/manual", request)
  return response.data.data
}

export async function getSummaryAuditHistory(id: string) {
  const response = await api.get<ApiResponse<AttendanceSummaryAuditDto[]>>(`/api/v1/attendance/${id}/audit-history`)
  return response.data.data
}

export interface ReconcileCalendarRequest {
  employeeId: string
  monthYear: string
  notes?: string
}

export interface ReconcileCalendarResponse {
  employeeId: string
  monthYear: string
  populatedDaysCount: number
  targetDaysPresent: number
  message: string
}

export async function reconcileCalendar(request: ReconcileCalendarRequest) {
  const response = await api.post<ApiResponse<ReconcileCalendarResponse>>("/api/v1/attendance/reconcile-calendar", request)
  return response.data.data
}
