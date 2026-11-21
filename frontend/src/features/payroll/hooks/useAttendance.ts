import { useQuery, useMutation, useQueryClient } from "@tanstack/react-query"
import { toast } from "sonner"
import {
  getMonthAttendance,
  upsertAttendance,
  bulkUpsertAttendance,
  revertBiometric,
  forceRecalculate,
  createOrUpdateManualDailyAttendance,
  getSummaryAuditHistory,
  reconcileCalendar,
  type ReconcileCalendarRequest,
} from "@/api/attendance.api"
import type {
  UpsertAttendanceRequest,
  BulkUpsertAttendanceRequest,
  RevertBiometricRequest,
  ForceRecalculateRequest,
  ManualDailyAttendanceRequest,
  AttendanceFilterParams,
} from "@/types/attendance.types"

const QUERY_KEY = "attendance"

export function useMonthAttendance(params: AttendanceFilterParams) {
  return useQuery({
    queryKey: [QUERY_KEY, params],
    queryFn: () => getMonthAttendance(params),
    enabled: Boolean(params.monthYear),
  })
}

export function useUpsertAttendance() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (data: UpsertAttendanceRequest) => upsertAttendance(data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [QUERY_KEY] })
      queryClient.invalidateQueries({ queryKey: ["daily-attendance"] })
      toast.success("Attendance saved successfully")
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Failed to save attendance"
      toast.error(msg)
    },
  })
}

export function useBulkUpsertAttendance() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (data: BulkUpsertAttendanceRequest) => bulkUpsertAttendance(data),
    onSuccess: (count) => {
      queryClient.invalidateQueries({ queryKey: [QUERY_KEY] })
      queryClient.invalidateQueries({ queryKey: ["daily-attendance"] })
      toast.success(`${count} attendance record${count === 1 ? "" : "s"} saved successfully`)
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Failed to save attendance"
      toast.error(msg)
    },
  })
}

export function useRevertBiometric() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, request }: { id: string; request: RevertBiometricRequest }) =>
      revertBiometric(id, request),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [QUERY_KEY] })
      queryClient.invalidateQueries({ queryKey: ["daily-attendance"] })
      toast.success("Reverted to biometric calculation successfully")
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Failed to revert attendance"
      toast.error(msg)
    },
  })
}

export function useForceRecalculate() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: ForceRecalculateRequest) => forceRecalculate(request),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [QUERY_KEY] })
      queryClient.invalidateQueries({ queryKey: ["daily-attendance"] })
      toast.success("Forced recalculation completed. Overrides reset.")
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Failed to force recalculate attendance"
      toast.error(msg)
    },
  })
}

export function useManualDailyAttendance() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: ManualDailyAttendanceRequest) => createOrUpdateManualDailyAttendance(request),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [QUERY_KEY] })
      queryClient.invalidateQueries({ queryKey: ["daily-attendance"] })
      toast.success("Daily attendance updated successfully")
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Failed to save daily attendance"
      toast.error(msg)
    },
  })
}

export function useSummaryAuditHistory(summaryId: string | null) {
  return useQuery({
    queryKey: [QUERY_KEY, "audit-history", summaryId],
    queryFn: () => (summaryId ? getSummaryAuditHistory(summaryId) : []),
    enabled: Boolean(summaryId),
  })
}

export function useReconcileCalendar() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: ReconcileCalendarRequest) => reconcileCalendar(request),
    onSuccess: (data) => {
      queryClient.invalidateQueries({ queryKey: [QUERY_KEY] })
      queryClient.invalidateQueries({ queryKey: ["daily-attendance"] })
      toast.success(data?.message || "Calendar reconciled with monthly override successfully")
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Failed to reconcile calendar"
      toast.error(msg)
    },
  })
}
