import { useQuery, useMutation, useQueryClient } from "@tanstack/react-query"
import { toast } from "sonner"
import {
  uploadBiometricDatFile,
  getDailyAttendances,
  getAttendanceExceptions,
  resolveAttendanceException,
  getDailyTimeline,
  previewDailyTimeline,
  syncDailyToMonthlySummary,
  recalculateAttendance,
  getBulkResolvePreview,
  bulkResolveExceptions,
  getCompanyHolidays,
  createCompanyHoliday,
  deleteCompanyHoliday,
  getBiometricDevices,
  createBiometricDevice,
  updateBiometricDevice,
  deleteBiometricDevice,
  testBiometricDeviceConnection,
  syncBiometricDeviceNow,
} from "@/api/biometric-attendance.api"
import type {
  DailyAttendanceFilterParams,
  ResolveAttendanceExceptionRequest,
  TimelinePreviewRequest,
  BulkResolveExceptionsRequest,
  CreateCompanyCalendarHolidayRequest,
  CreateBiometricDeviceRequest,
  UpdateBiometricDeviceRequest,
} from "@/types/biometric-attendance.types"

const DAILY_ATTENDANCE_KEY = "daily-attendance"
const DAILY_TIMELINE_KEY = "daily-timeline"
const ATTENDANCE_EXCEPTIONS_KEY = "attendance-exceptions"
const MONTH_ATTENDANCE_KEY = "attendance"
const BULK_RESOLVE_PREVIEW_KEY = "bulk-resolve-preview"
const COMPANY_HOLIDAYS_KEY = "company-holidays"
const BIOMETRIC_DEVICES_KEY = "biometric-devices"

export function useDailyAttendance(params?: DailyAttendanceFilterParams, enabled = true) {
  return useQuery({
    queryKey: [DAILY_ATTENDANCE_KEY, params],
    queryFn: () => getDailyAttendances(params),
    enabled,
  })
}

export function useDailyTimeline(dailyId?: string | null, enabled = true) {
  return useQuery({
    queryKey: [DAILY_TIMELINE_KEY, dailyId],
    queryFn: () => getDailyTimeline(dailyId!),
    enabled: Boolean(dailyId) && enabled,
  })
}

export function usePreviewDailyTimeline() {
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: TimelinePreviewRequest }) =>
      previewDailyTimeline(id, data),
  })
}

export function useAttendanceExceptions(monthYear: string, departmentId?: string) {
  return useQuery({
    queryKey: [ATTENDANCE_EXCEPTIONS_KEY, monthYear, departmentId],
    queryFn: () => getAttendanceExceptions(monthYear, departmentId),
    enabled: Boolean(monthYear),
  })
}

export function useUploadBiometricDat() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (file: File) => uploadBiometricDatFile(file),
    onSuccess: (res) => {
      queryClient.invalidateQueries({ queryKey: [DAILY_ATTENDANCE_KEY] })
      queryClient.invalidateQueries({ queryKey: [ATTENDANCE_EXCEPTIONS_KEY] })
      queryClient.invalidateQueries({ queryKey: [MONTH_ATTENDANCE_KEY] })
      toast.success(
        `Biometric upload complete! ${res.validPunchesImported} punches recorded across ${res.dailyRecordsCreated} daily shifts.`
      )
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Failed to process biometric file"
      toast.error(msg)
    },
  })
}

export function useResolveAttendanceException() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: ResolveAttendanceExceptionRequest }) =>
      resolveAttendanceException(id, data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [DAILY_ATTENDANCE_KEY] })
      queryClient.invalidateQueries({ queryKey: [DAILY_TIMELINE_KEY] })
      queryClient.invalidateQueries({ queryKey: [ATTENDANCE_EXCEPTIONS_KEY] })
      queryClient.invalidateQueries({ queryKey: [MONTH_ATTENDANCE_KEY] })
      toast.success("Attendance timeline updated and resolved successfully")
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Failed to resolve exception"
      toast.error(msg)
    },
  })
}

export function useSyncBiometricSummary() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (monthYear: string) => syncDailyToMonthlySummary(monthYear),
    onSuccess: (count) => {
      queryClient.invalidateQueries({ queryKey: [MONTH_ATTENDANCE_KEY] })
      queryClient.invalidateQueries({ queryKey: [DAILY_ATTENDANCE_KEY] })
      toast.success(`Synced monthly roster! ${count} employee records updated from biometric punches.`)
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Failed to sync attendance summary"
      toast.error(msg)
    },
  })
}

export function useRecalculateAttendance() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ monthYear, employeeId }: { monthYear: string; employeeId?: string }) =>
      recalculateAttendance(monthYear, employeeId),
    onSuccess: (count) => {
      queryClient.invalidateQueries({ queryKey: [MONTH_ATTENDANCE_KEY] })
      queryClient.invalidateQueries({ queryKey: [DAILY_ATTENDANCE_KEY] })
      queryClient.invalidateQueries({ queryKey: [ATTENDANCE_EXCEPTIONS_KEY] })
      toast.success(`Recalculation complete! ${count} daily records refreshed from rosters and punches.`)
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Failed to recalculate attendance"
      toast.error(msg)
    },
  })
}

export function useBulkResolvePreview(
  monthYear: string,
  departmentId?: string,
  employeeId?: string,
  enabled = true
) {
  return useQuery({
    queryKey: [BULK_RESOLVE_PREVIEW_KEY, monthYear, departmentId, employeeId],
    queryFn: () => getBulkResolvePreview(monthYear, departmentId, employeeId),
    enabled: enabled && !!monthYear,
  })
}

export function useBulkResolveExceptions() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: BulkResolveExceptionsRequest) => bulkResolveExceptions(request),
    onSuccess: (count) => {
      queryClient.invalidateQueries({ queryKey: [DAILY_ATTENDANCE_KEY] })
      queryClient.invalidateQueries({ queryKey: [ATTENDANCE_EXCEPTIONS_KEY] })
      queryClient.invalidateQueries({ queryKey: [MONTH_ATTENDANCE_KEY] })
      queryClient.invalidateQueries({ queryKey: [BULK_RESOLVE_PREVIEW_KEY] })
      toast.success(`Successfully resolved ${count} attendance exceptions! Monthly roster updated.`)
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Failed to bulk resolve exceptions"
      toast.error(msg)
    },
  })
}

export function useCompanyHolidays(monthYear?: string) {
  return useQuery({
    queryKey: [COMPANY_HOLIDAYS_KEY, monthYear],
    queryFn: () => getCompanyHolidays(monthYear),
  })
}

export function useCreateCompanyHoliday() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: CreateCompanyCalendarHolidayRequest) => createCompanyHoliday(request),
    onSuccess: (res) => {
      queryClient.invalidateQueries({ queryKey: [COMPANY_HOLIDAYS_KEY] })
      queryClient.invalidateQueries({ queryKey: [DAILY_ATTENDANCE_KEY] })
      queryClient.invalidateQueries({ queryKey: [MONTH_ATTENDANCE_KEY] })
      toast.success(`Holiday "${res.title}" added to company calendar.`)
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Failed to add company holiday"
      toast.error(msg)
    },
  })
}

export function useDeleteCompanyHoliday() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => deleteCompanyHoliday(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [COMPANY_HOLIDAYS_KEY] })
      queryClient.invalidateQueries({ queryKey: [DAILY_ATTENDANCE_KEY] })
      queryClient.invalidateQueries({ queryKey: [MONTH_ATTENDANCE_KEY] })
      toast.success("Holiday removed from company calendar.")
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Failed to remove holiday"
      toast.error(msg)
    },
  })
}

// Biometric Devices Hooks
export function useBiometricDevices(enabled = true) {
  return useQuery({
    queryKey: [BIOMETRIC_DEVICES_KEY],
    queryFn: () => getBiometricDevices(),
    enabled,
    refetchInterval: enabled ? 10000 : false, // Only poll when modal/view is active
  })
}

export function useCreateBiometricDevice() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: CreateBiometricDeviceRequest) => createBiometricDevice(request),
    onSuccess: (res) => {
      queryClient.invalidateQueries({ queryKey: [BIOMETRIC_DEVICES_KEY] })
      toast.success(`Device "${res.name}" (${res.ipAddress}) added successfully.`)
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Failed to add biometric device"
      toast.error(msg)
    },
  })
}

export function useUpdateBiometricDevice() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, request }: { id: string; request: UpdateBiometricDeviceRequest }) =>
      updateBiometricDevice(id, request),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [BIOMETRIC_DEVICES_KEY] })
      toast.success("Device configuration updated.")
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Failed to update device"
      toast.error(msg)
    },
  })
}

export function useDeleteBiometricDevice() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => deleteBiometricDevice(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [BIOMETRIC_DEVICES_KEY] })
      toast.success("Biometric device removed.")
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Failed to delete device"
      toast.error(msg)
    },
  })
}

export function useTestBiometricDevice() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => testBiometricDeviceConnection(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [BIOMETRIC_DEVICES_KEY] })
      toast.success("Connection test successful! Device is online.")
    },
    onError: (err: any) => {
      queryClient.invalidateQueries({ queryKey: [BIOMETRIC_DEVICES_KEY] })
      const msg = err.response?.data?.message || err.message || "Device connection failed"
      toast.error(msg)
    },
  })
}

export function useSyncBiometricDevice() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => syncBiometricDeviceNow(id),
    onSuccess: (count) => {
      queryClient.invalidateQueries({ queryKey: [BIOMETRIC_DEVICES_KEY] })
      queryClient.invalidateQueries({ queryKey: [DAILY_ATTENDANCE_KEY] })
      queryClient.invalidateQueries({ queryKey: [ATTENDANCE_EXCEPTIONS_KEY] })
      queryClient.invalidateQueries({ queryKey: [MONTH_ATTENDANCE_KEY] })
      toast.success(
        count > 0 ? `Synced ${count} new punches from device!` : "Device is up to date (no new punches)."
      )
    },
    onError: (err: any) => {
      const msg = err.response?.data?.message || err.message || "Device sync failed"
      toast.error(msg)
    },
  })
}
