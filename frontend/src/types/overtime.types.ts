export const OvertimeMode = {
  None: 0,
  Auto: 1,
  PostApproval: 2,
  PreApprovalOnly: 3,
} as const;
export type OvertimeMode = (typeof OvertimeMode)[keyof typeof OvertimeMode];

export const OvertimeRoundingMethod = {
  None: 0,
  RoundDown: 1,
  RoundUp: 2,
  Nearest: 3,
} as const;
export type OvertimeRoundingMethod = (typeof OvertimeRoundingMethod)[keyof typeof OvertimeRoundingMethod];

export const OvertimeCalculationBase = {
  BasicSalary: 0,
  GrossSalary: 1,
} as const;
export type OvertimeCalculationBase = (typeof OvertimeCalculationBase)[keyof typeof OvertimeCalculationBase];

export const OvertimeCompensationType = {
  Monetary: 0,
  CompensatoryTimeOff: 1,
} as const;
export type OvertimeCompensationType = (typeof OvertimeCompensationType)[keyof typeof OvertimeCompensationType];

export const OvertimeRequestStatus = {
  Pending: 0,
  Approved: 1,
  Rejected: 2,
  Cancelled: 3,
} as const;
export type OvertimeRequestStatus = (typeof OvertimeRequestStatus)[keyof typeof OvertimeRequestStatus];

export const AdjustmentType = {
  Addition: 0,
  Deduction: 1,
} as const;
export type AdjustmentType = (typeof AdjustmentType)[keyof typeof AdjustmentType];

export const OvertimeAdjustmentStatus = {
  Draft: 0,
  PendingApproval: 1,
  Approved: 2,
  Rejected: 3,
} as const;
export type OvertimeAdjustmentStatus = (typeof OvertimeAdjustmentStatus)[keyof typeof OvertimeAdjustmentStatus];

export interface OvertimePolicy {
  id: string
  name: string
  description?: string
  isOvertimeEligible: boolean
  overtimeMode: OvertimeMode
  normalMultiplier: number
  weekendMultiplier: number
  holidayMultiplier: number
  specialMultiplier: number
  dailyOvertimeThresholdMinutes: number
  minimumOvertimeMinutes: number
  dailyOvertimeCapMinutes?: number
  monthlyOvertimeCapMinutes?: number
  roundingMethod: OvertimeRoundingMethod
  roundingIntervalMinutes: number
  calculationBase: OvertimeCalculationBase
  defaultCompensationType: OvertimeCompensationType
  requireSupervisorApproval: boolean
  countRosterShiftAsPreAuthorized: boolean
  isActive: boolean
  isCompanyDefault: boolean
  targetCategory?: string
  createdAt: string
}

export interface CreateOvertimePolicyRequest {
  name: string
  description?: string
  isOvertimeEligible: boolean
  overtimeMode: OvertimeMode
  normalMultiplier: number
  weekendMultiplier: number
  holidayMultiplier: number
  specialMultiplier: number
  dailyOvertimeThresholdMinutes: number
  minimumOvertimeMinutes: number
  dailyOvertimeCapMinutes?: number
  monthlyOvertimeCapMinutes?: number
  roundingMethod: OvertimeRoundingMethod
  roundingIntervalMinutes: number
  calculationBase: OvertimeCalculationBase
  defaultCompensationType: OvertimeCompensationType
  requireSupervisorApproval: boolean
  countRosterShiftAsPreAuthorized: boolean
  isCompanyDefault: boolean
  targetCategory?: string
}

export interface UpdateOvertimePolicyRequest {
  name: string
  description?: string
  isOvertimeEligible: boolean
  overtimeMode: OvertimeMode
  normalMultiplier: number
  weekendMultiplier: number
  holidayMultiplier: number
  specialMultiplier: number
  dailyOvertimeThresholdMinutes: number
  minimumOvertimeMinutes: number
  dailyOvertimeCapMinutes?: number
  monthlyOvertimeCapMinutes?: number
  roundingMethod: OvertimeRoundingMethod
  roundingIntervalMinutes: number
  calculationBase: OvertimeCalculationBase
  defaultCompensationType: OvertimeCompensationType
  requireSupervisorApproval: boolean
  countRosterShiftAsPreAuthorized: boolean
  isActive: boolean
  isCompanyDefault: boolean
  targetCategory?: string
}

export interface AssignEmployeeOvertimePolicyRequest {
  employeeId: string
  overtimePolicyId: string
  effectiveFrom: string // YYYY-MM-DD
  effectiveTo?: string
  notes?: string
}

export interface OvertimePolicyResolutionResult {
  isResolved: boolean
  resolvedFromLevel: string // "Employee", "Department", "Category", "CompanyDefault", "None"
  policyId?: string
  policyName: string
  isOvertimeEligible: boolean
  overtimeMode: OvertimeMode
  normalMultiplier: number
  weekendMultiplier: number
  holidayMultiplier: number
  specialMultiplier: number
  dailyOvertimeThresholdMinutes: number
  minimumOvertimeMinutes: number
  dailyOvertimeCapMinutes?: number
  monthlyOvertimeCapMinutes?: number
  roundingMethod: OvertimeRoundingMethod
  roundingIntervalMinutes: number
  calculationBase: OvertimeCalculationBase
  compensationType: OvertimeCompensationType
  requireSupervisorApproval: boolean
  countRosterShiftAsPreAuthorized: boolean
}

export interface OvertimeRequestFilter {
  monthYear?: string
  startDate?: string
  endDate?: string
  employeeId?: string
  departmentId?: string
  status?: OvertimeRequestStatus
  search?: string
}

export interface OvertimeRequestResponse {
  id: string
  employeeId: string
  employeeCode: string
  employeeName: string
  departmentName: string
  dailyAttendanceId?: string
  workDate: string
  authorizedStartTime?: string
  authorizedEndTime?: string
  authorizedMinutes: number
  actualWorkedMinutes: number
  approvedMinutes: number
  overtimeRateType: string
  appliedMultiplier: number
  hourlyRateSnapshot: number
  estimatedPayableAmount: number
  requestReason: string
  requestedBy: string
  approvedBy?: string
  approvalDate?: string
  rejectionReason?: string
  status: OvertimeRequestStatus
  createdAt: string
}

export interface ApproveOvertimeRequest {
  approvedMinutes?: number
  notes?: string
}

export interface RejectOvertimeRequest {
  rejectionReason: string
}

export interface BulkApproveOvertimeRequest {
  requestIds: string[]
  notes?: string
}

export interface BulkRejectOvertimeRequest {
  requestIds: string[]
  rejectionReason: string
}

export interface CreatePreApprovalRequest {
  employeeId: string
  workDate: string
  authorizedStartTime?: string
  authorizedEndTime?: string
  authorizedMinutes: number
  reason: string
}

export interface CreateOvertimeAdjustmentRequest {
  employeeId: string
  monthYear: string
  workDate?: string
  type: AdjustmentType
  adjustmentMinutes: number
  overtimeRateType: string
  multiplier: number
  customHourlyRate?: number
  calculationBase: OvertimeCalculationBase
  reason: string
}

export interface MonthlyOvertimeAdjustmentResponse {
  id: string
  employeeId: string
  employeeCode: string
  employeeName: string
  monthYear: string
  workDate?: string
  type: AdjustmentType
  adjustmentMinutes: number
  adjustmentHours: number
  overtimeRateType: string
  multiplierSnapshot: number
  hourlyRateSnapshot: number
  calculationBase: string
  adjustmentAmount: number
  reason: string
  status: OvertimeAdjustmentStatus
  createdBy: string
  createdAt: string
  approvedBy?: string
  approvedAt?: string
  rejectionReason?: string
}

export interface OvertimeRateBreakdownCategory {
  categoryKey: string
  label: string
  rateType: string
  multiplier: number
  totalMinutes: number
  totalHours: number
  effectiveHourlyRate: number
  totalAmount: number
}

export interface OvertimeMonthlySummaryBreakdown {
  categories: OvertimeRateBreakdownCategory[]
  totalApprovedMinutes: number
  totalApprovedHours: number
  totalDailyOvertimeAmount: number
  netAdjustmentMinutes: number
  netAdjustmentHours: number
  netAdjustmentAmount: number
  grandTotalOvertimeAmount: number
}
