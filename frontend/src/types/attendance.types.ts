import type { PayType } from "./employee.types"

export interface AttendanceSummaryDto {
  id: string
  employeeId: string
  employeeCode: string
  employeeName: string
  category: string
  departmentName: string | null
  payType: PayType
  basicRate: number
  dailyShiftHours: number
  defaultNightShiftMinutes: number
  monthYear: string
  daysPresent: number
  absentDays: number
  weeklyOffDays?: number
  holidayDays?: number
  totalPayableDays?: number
  totalCalendarDays?: number
  lateMinutes: number
  unauthorizedAbsenceMinutes?: number
  authorizedPaidAbsenceMinutes?: number
  totalPayableMinutes?: number
  overtimeHours: number
  overtimeMinutes: number
  nightShiftsCount: number
  nightShiftMinutes: number
  pendingExceptionsCount: number
  pendingOvertimeMinutes: number

  // Rate-Aware Overtime Breakdown & Adjustments
  overtimeRateBreakdownJson?: string | null
  approvedAdjustmentsOvertimeMinutes?: number
  approvedAdjustmentsOvertimeAmount?: number
  finalPayableOvertimeAmount?: number

  // Manual Overrides & Biometric Tracking
  isManualOverride: boolean
  overriddenFields: string[]
  overrideReason?: string | null
  overriddenBy?: string | null
  overriddenAt?: string | null
  originalBiometricValues?: string | null
  latestBiometricValues?: string | null
  lastBiometricSyncAt?: string | null
  rowVersion?: string | null

  updatedAt: string | null
}

export interface UpsertAttendanceItem {
  employeeId: string
  daysPresent: number
  absentDays: number
  lateMinutes: number
  unauthorizedAbsenceMinutes?: number
  authorizedPaidAbsenceMinutes?: number
  totalPayableMinutes?: number
  overtimeMinutes: number
  overtimeHours: number
  nightShiftsCount: number
  nightShiftMinutes?: number
  rowVersion?: string | null
  overrideReason?: string | null
  overriddenFields?: string[]
}

export interface UpsertAttendanceRequest {
  monthYear: string
  item: UpsertAttendanceItem
}

export interface BulkUpsertAttendanceRequest {
  monthYear: string
  items: UpsertAttendanceItem[]
  overrideReason?: string | null
}

export interface RevertBiometricRequest {
  fields: string[]
  rowVersion?: string | null
}

export interface ForceRecalculateRequest {
  monthYear: string
  confirmationText: string
  reason: string
}

export interface ManualDailyAttendanceRequest {
  employeeId: string
  date: string // "YYYY-MM-DD"
  firstPunchIn?: string | null // "HH:mm"
  lastPunchOut?: string | null // "HH:mm"
  resolutionNotes?: string | null
}

export interface AttendanceSummaryAuditDto {
  id: string
  summaryId: string
  action: string // "OVERRIDE", "REVERT", "FORCE_RECALCULATE"
  field: string
  oldValue: string | null
  newValue: string | null
  userId: string
  reason: string | null
  timestamp: string
}

export interface AttendanceFilterParams {
  monthYear: string
  category?: string
  departmentId?: string
  search?: string
}
