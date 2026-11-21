import { useQuery, useMutation, useQueryClient } from "@tanstack/react-query"
import { toast } from "sonner"
import { getAttendanceRules, updateAttendanceRules } from "@/api/attendance-rules.api"
import type { UpdateAttendanceRulesRequest } from "@/types/biometric-attendance.types"

export const ATTENDANCE_RULES_KEY = "attendance-rules"

export function useAttendanceRules() {
  return useQuery({
    queryKey: [ATTENDANCE_RULES_KEY],
    queryFn: getAttendanceRules,
  })
}

export function useUpdateAttendanceRules() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (request: UpdateAttendanceRulesRequest) => updateAttendanceRules(request),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [ATTENDANCE_RULES_KEY] })
      toast.success("Attendance rules updated successfully.")
    },
    onError: (error: any) => {
      toast.error(error?.response?.data?.message ?? "Failed to update attendance rules.")
    },
  })
}

