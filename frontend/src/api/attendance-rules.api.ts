import api from "./axios"
import type { ApiResponse } from "@/types"
import type {
  AttendanceRulesDto,
  UpdateAttendanceRulesRequest,
} from "@/types/biometric-attendance.types"

export async function getAttendanceRules(): Promise<AttendanceRulesDto> {
  const response = await api.get<ApiResponse<AttendanceRulesDto>>("/api/v1/attendance/rules")
  return response.data.data!
}

export async function updateAttendanceRules(
  request: UpdateAttendanceRulesRequest
): Promise<AttendanceRulesDto> {
  const response = await api.put<ApiResponse<AttendanceRulesDto>>("/api/v1/attendance/rules", request)
  return response.data.data!
}

