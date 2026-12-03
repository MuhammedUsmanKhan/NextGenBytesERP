import { useState, useEffect, useMemo, lazy, Suspense } from "react"
import {
  CalendarCheck,
  Search,
  Save,
  RotateCcw,
  Clock,
  Moon,
  AlertCircle,
  CheckCircle2,
  Users,
  UploadCloud,
  RefreshCw,
  AlertTriangle,
  Calendar,
  Check,
  CheckCheck,
  Settings2,
  Sliders,
  ChevronLeft,
  ChevronRight,
  X,
  Lock,
  History,
  Sparkles,
  User,
  Info,
  Radio,
} from "lucide-react"
import { EmployeeCombobox } from "./EmployeeCombobox"
import { getMonthBounds } from "@/lib/time-format"
import { useDefinitionList } from "@/hooks"
import { useMonthAttendance, useBulkUpsertAttendance, useRevertBiometric, useForceRecalculate } from "../hooks/useAttendance"
import { useEmployeeList } from "../hooks/useEmployees"
import { usePayrollRuns } from "../hooks/usePayrollRuns"
import {
  useDailyAttendance,
  useAttendanceExceptions,
  useSyncBiometricSummary,
  useRecalculateAttendance,
} from "../hooks/useBiometricAttendance"
import { useOvertimeRequests } from "../hooks/useOvertime"
import { OvertimeRequestStatus } from "@/types/overtime.types"
import { PayType } from "@/types/employee.types"
import type { UpsertAttendanceItem, AttendanceSummaryDto } from "@/types/attendance.types"
import type { AttendanceExceptionDto } from "@/types/biometric-attendance.types"

const CompanyHolidayModal = lazy(() => import("./CompanyHolidayModal").then((m) => ({ default: m.CompanyHolidayModal })))
const EmployeeAttendanceCalendarDrawer = lazy(() => import("./EmployeeAttendanceCalendarDrawer").then((m) => ({ default: m.EmployeeAttendanceCalendarDrawer })))
const BiometricDevicesModal = lazy(() => import("./BiometricDevicesModal").then((m) => ({ default: m.BiometricDevicesModal })))
const AttendanceOverrideReasonModal = lazy(() => import("./AttendanceOverrideReasonModal").then((m) => ({ default: m.AttendanceOverrideReasonModal })))
const AttendanceAuditHistoryModal = lazy(() => import("./AttendanceAuditHistoryModal").then((m) => ({ default: m.AttendanceAuditHistoryModal })))
const AttendanceForceRecalculateModal = lazy(() => import("./AttendanceForceRecalculateModal").then((m) => ({ default: m.AttendanceForceRecalculateModal })))
const AttendanceRevertBiometricModal = lazy(() => import("./AttendanceRevertBiometricModal").then((m) => ({ default: m.AttendanceRevertBiometricModal })))
const BiometricUploadModal = lazy(() => import("./BiometricUploadModal"))
const ResolveExceptionModal = lazy(() => import("./ResolveExceptionModal"))
const BulkResolveModal = lazy(() => import("./BulkResolveModal").then((m) => ({ default: m.BulkResolveModal })))
const ShiftSchedulesTab = lazy(() => import("./ShiftSchedulesTab"))
const ShiftRosterTab = lazy(() => import("./ShiftRosterTab"))
const AttendanceRulesTab = lazy(() => import("./AttendanceRulesTab"))
const OvertimeApprovalsTab = lazy(() => import("./OvertimeApprovalsTab").then((m) => ({ default: m.OvertimeApprovalsTab })))
const OvertimePoliciesTab = lazy(() => import("./OvertimePoliciesTab").then((m) => ({ default: m.OvertimePoliciesTab })))
const OvertimeRateBreakdownDrawer = lazy(() => import("./OvertimeRateBreakdownDrawer").then((m) => ({ default: m.OvertimeRateBreakdownDrawer })))
const MonthlyOvertimeAdjustmentModal = lazy(() => import("./MonthlyOvertimeAdjustmentModal").then((m) => ({ default: m.MonthlyOvertimeAdjustmentModal })))

type ActiveTab = "roster" | "daily" | "exceptions" | "duty-roster" | "shifts" | "rules" | "overtime-approvals" | "overtime-policies"

interface EditableRow {
  summaryId?: string
  employeeId: string
  employeeCode: string
  employeeName: string
  category: string
  departmentName: string | null
  payType: PayType
  dailyShiftHours: number
  defaultNightShiftMinutes: number
  basicRate?: number

  // Editable values
  daysPresent: number
  pendingExceptionsCount: number
  absentDays: number
  weeklyOffDays?: number
  holidayDays?: number
  totalPayableDays?: number
  totalCalendarDays?: number
  lateMinutes: number
  unauthorizedAbsenceMinutes: number
  authorizedPaidAbsenceMinutes?: number
  totalPayableMinutes?: number
  nightShiftsCount: number
  overtimeMinutes: number
  overtimeHours?: number
  isDirty: boolean

  // Rate-Aware Overtime Breakdown & Adjustments
  overtimeRateBreakdownJson?: string | null
  approvedAdjustmentsOvertimeMinutes?: number
  approvedAdjustmentsOvertimeAmount?: number
  finalPayableOvertimeAmount?: number

  // Override & Concurrency tracking
  isManualOverride?: boolean
  overriddenFields?: string[]
  overrideReason?: string | null
  overriddenBy?: string | null
  overriddenAt?: string | null
  latestBiometricValues?: string | null
  originalBiometricValues?: string | null
  rowVersion?: string | null
}

export default function AttendancePage() {
  const initialBounds = getMonthBounds()
  const [activeTab, setActiveTab] = useState<ActiveTab>("roster")
  const [monthYear, setMonthYear] = useState(initialBounds.monthYear)
  const [category, setCategory] = useState("")
  const [rows, setRows] = useState<Record<string, EditableRow>>({})

  // Modals & Calendar Drawer state
  const [isUploadModalOpen, setIsUploadModalOpen] = useState(false)
  const [isDevicesModalOpen, setIsDevicesModalOpen] = useState(false)
  const [isBulkResolveModalOpen, setIsBulkResolveModalOpen] = useState(false)
  const [isHolidayModalOpen, setIsHolidayModalOpen] = useState(false)
  const [isCalendarDrawerOpen, setIsCalendarDrawerOpen] = useState(false)
  const [selectedCalendarEmployeeId, setSelectedCalendarEmployeeId] = useState<string | null>(null)
  const [selectedException, setSelectedException] = useState<AttendanceExceptionDto | null>(null)
  const [selectedEmployeeId, setSelectedEmployeeId] = useState<string>("")

  // Daily punch filters & pagination
  const [dailyStartDate, setDailyStartDate] = useState(initialBounds.startDate)
  const [dailyEndDate, setDailyEndDate] = useState(initialBounds.endDate)
  const [dailyHasException, setDailyHasException] = useState<boolean | undefined>(undefined)
  const [dailyPage, setDailyPage] = useState(1)
  const [dailyPageSize, setDailyPageSize] = useState(50)

  // Exceptions filters & pagination
  const [exceptionFilterType, setExceptionFilterType] = useState<string>("ALL")
  const [exceptionSearch, setExceptionSearch] = useState("")
  const [exceptionPage, setExceptionPage] = useState(1)
  const [exceptionPageSize, setExceptionPageSize] = useState(25)

  // Handle global month change across all tabs
  const handleMonthChange = (newMonth: string) => {
    setMonthYear(newMonth)
    if (newMonth) {
      const [yearStr, monthStr] = newMonth.split("-")
      const year = Number(yearStr)
      const month = Number(monthStr)
      if (!isNaN(year) && !isNaN(month)) {
        const lastDay = new Date(year, month, 0).getDate()
        setDailyStartDate(`${newMonth}-01`)
        setDailyEndDate(`${newMonth}-${String(lastDay).padStart(2, "0")}`)
        setDailyPage(1)
        setExceptionPage(1)
      }
    }
  }

  // React Query hooks
  const { data: attendanceData, isLoading, refetch } = useMonthAttendance({
    monthYear,
    category: category || undefined,
  })

  const bulkMutation = useBulkUpsertAttendance()
  const syncMutation = useSyncBiometricSummary()
  const recalcMutation = useRecalculateAttendance()
  const revertMutation = useRevertBiometric()
  const forceRecalcMutation = useForceRecalculate()

  const { data: payrollRunsData } = usePayrollRuns({ page: 1, pageSize: 50 })
  const isPayrollLocked = useMemo(() => {
    const run = payrollRunsData?.items?.find((r: any) => r.monthYear === monthYear)
    return run ? (run.status === 2 || run.status === 3) : false
  }, [payrollRunsData, monthYear])

  const [isOverrideReasonModalOpen, setIsOverrideReasonModalOpen] = useState(false)
  const [isAuditModalOpen, setIsAuditModalOpen] = useState(false)
  const [selectedAuditSummary, setSelectedAuditSummary] = useState<AttendanceSummaryDto | null>(null)
  const [isForceRecalcModalOpen, setIsForceRecalcModalOpen] = useState(false)
  const [isRevertModalOpen, setIsRevertModalOpen] = useState(false)
  const [selectedRevertSummary, setSelectedRevertSummary] = useState<AttendanceSummaryDto | null>(null)

  // Overtime Modals & State
  const [selectedBreakdownSummary, setSelectedBreakdownSummary] = useState<AttendanceSummaryDto | null>(null)
  const [selectedAdjustSummary, setSelectedAdjustSummary] = useState<AttendanceSummaryDto | null>(null)

  const { data: deptData } = useDefinitionList("departments", { page: 1, pageSize: 100 })
  const departments = deptData?.items?.map((d: any) => ({ id: d.id, name: d.name })) || []

  const { data: exceptions = [], isLoading: isLoadingExceptions } = useAttendanceExceptions(monthYear)

  // Pending Overtime count for queue badge
  const { data: pendingRequests = [] } = useOvertimeRequests({
    monthYear,
    status: OvertimeRequestStatus.Pending,
  })
  const pendingOvertimeCount = pendingRequests.length

  const { data: allEmployeesData } = useEmployeeList({ pageSize: 1000, status: "Active" })
  const masterEmployees = useMemo(() => allEmployeesData?.items || [], [allEmployeesData])
  const sortedEmployees = useMemo(() => {
    return [...masterEmployees].sort((a, b) => (a.code || "").localeCompare(b.code || ""))
  }, [masterEmployees])
  const selectedEmployee = useMemo(() => {
    return masterEmployees.find((e) => e.id === selectedEmployeeId) || null
  }, [masterEmployees, selectedEmployeeId])

  const employees = useMemo(() => {
    if (!attendanceData) return []
    return attendanceData.map((a) => ({
      id: a.employeeId,
      fullName: a.employeeName,
      code: a.employeeCode,
      departmentName: a.departmentName,
    }))
  }, [attendanceData])

  const { data: dailyData, isLoading: isLoadingDaily } = useDailyAttendance({
    startDate: dailyStartDate || undefined,
    endDate: dailyEndDate || undefined,
    employeeId: selectedEmployeeId || undefined,
    hasException: dailyHasException,
    page: dailyPage,
    pageSize: dailyPageSize,
  }, activeTab === "daily")

  // Sync server data into local editable state for roster
  useEffect(() => {
    if (!attendanceData) return

    const initialMap: Record<string, EditableRow> = {}
    for (const item of attendanceData) {
      initialMap[item.employeeId] = {
        summaryId: item.id,
        employeeId: item.employeeId,
        employeeCode: item.employeeCode,
        employeeName: item.employeeName,
        category: item.category,
        departmentName: item.departmentName,
        payType: item.payType,
        dailyShiftHours: item.dailyShiftHours,
        defaultNightShiftMinutes: item.defaultNightShiftMinutes,
        basicRate: item.basicRate,
        daysPresent: item.daysPresent,
        pendingExceptionsCount: item.pendingExceptionsCount ?? 0,
        absentDays: item.absentDays,
        weeklyOffDays: item.weeklyOffDays ?? 0,
        holidayDays: item.holidayDays ?? 0,
        totalPayableDays: item.totalPayableDays ?? 0,
        totalCalendarDays: item.totalCalendarDays ?? 0,
        lateMinutes: item.lateMinutes,
        unauthorizedAbsenceMinutes: item.unauthorizedAbsenceMinutes ?? 0,
        authorizedPaidAbsenceMinutes: item.authorizedPaidAbsenceMinutes ?? 0,
        totalPayableMinutes: item.totalPayableMinutes ?? 0,
        nightShiftsCount: item.nightShiftsCount,
        overtimeMinutes: item.overtimeMinutes,
        overtimeHours: item.overtimeHours,
        isDirty: false,
        overtimeRateBreakdownJson: item.overtimeRateBreakdownJson,
        approvedAdjustmentsOvertimeMinutes: item.approvedAdjustmentsOvertimeMinutes,
        approvedAdjustmentsOvertimeAmount: item.approvedAdjustmentsOvertimeAmount,
        finalPayableOvertimeAmount: item.finalPayableOvertimeAmount,
        isManualOverride: item.isManualOverride,
        overriddenFields: item.overriddenFields || [],
        overrideReason: item.overrideReason,
        overriddenBy: item.overriddenBy,
        overriddenAt: item.overriddenAt,
        latestBiometricValues: item.latestBiometricValues,
        originalBiometricValues: item.originalBiometricValues,
        rowVersion: item.rowVersion,
      }
    }
    setRows(initialMap)
  }, [attendanceData])

  const handleCellChange = (
    employeeId: string,
    field: keyof EditableRow,
    value: number
  ) => {
    setRows((prev) => {
      const current = prev[employeeId]
      if (!current) return prev

      const updated = {
        ...current,
        [field]: value,
        isDirty: true,
      }

      // Smart Dual-Sync: When absentDays is edited on a monthly salaried employee
      if (field === "absentDays" && current.payType !== PayType.DailyWage) {
        const totalDays = current.totalCalendarDays || 30
        const offDays = (current.weeklyOffDays ?? 0) + (current.holidayDays ?? 0)
        const scheduledWorkdays = Math.max(0, totalDays - offDays)
        const newAbsent = Math.max(0, value)
        updated.daysPresent = Math.max(0, scheduledWorkdays - newAbsent)
        updated.totalPayableDays = Math.max(0, totalDays - newAbsent)
      } else if (field === "daysPresent" && current.payType !== PayType.DailyWage) {
        const totalDays = current.totalCalendarDays || 30
        updated.totalPayableDays = Math.max(0, totalDays - (current.absentDays ?? 0))
      }

      return {
        ...prev,
        [employeeId]: updated,
      }
    })
  }

  const dirtyCount = useMemo(() => {
    return Object.values(rows).filter((r) => r.isDirty).length
  }, [rows])

  const handleSaveAll = () => {
    if (isPayrollLocked) {
      alert("Attendance is locked for this period because payroll has been approved or paid.")
      return
    }
    const dirtyItems = Object.values(rows).filter((r) => r.isDirty)
    if (dirtyItems.length === 0) return
    setIsOverrideReasonModalOpen(true)
  }

  const handleConfirmOverrideReason = (reason: string) => {
    const dirtyItems = Object.values(rows).filter((r) => r.isDirty)
    if (dirtyItems.length === 0) return

    const items: UpsertAttendanceItem[] = dirtyItems.map((r) => ({
      employeeId: r.employeeId,
      daysPresent: Number(r.daysPresent) || 0,
      absentDays: Number(r.absentDays) || 0,
      lateMinutes: Number(r.lateMinutes) || 0,
      unauthorizedAbsenceMinutes: Number(r.unauthorizedAbsenceMinutes) || 0,
      overtimeMinutes: Number(r.overtimeMinutes) || 0,
      overtimeHours: Math.round(((Number(r.overtimeMinutes) || 0) / 60) * 100) / 100,
      nightShiftsCount: Number(r.nightShiftsCount) || 0,
      rowVersion: r.rowVersion,
      overrideReason: reason,
    }))

    bulkMutation.mutate(
      { monthYear, items, overrideReason: reason },
      {
        onSuccess: () => {
          setIsOverrideReasonModalOpen(false)
          setRows((prev) => {
            const next = { ...prev }
            for (const key of Object.keys(next)) {
              next[key] = { ...next[key], isDirty: false }
            }
            return next
          })
          refetch()
        },
      }
    )
  }

  const handleConfirmForceRecalculate = (reason: string) => {
    forceRecalcMutation.mutate(
      { monthYear, confirmationText: "CONFIRM", reason },
      {
        onSuccess: () => {
          setIsForceRecalcModalOpen(false)
          refetch()
        },
      }
    )
  }

  const monthCalendarContext = useMemo(() => {
    const firstEmp = attendanceData?.[0]
    const totalDays = firstEmp?.totalCalendarDays || 30
    const offDays = (firstEmp?.weeklyOffDays ?? 0) + (firstEmp?.holidayDays ?? 0)
    const workingDays = Math.max(0, totalDays - offDays)
    return {
      totalDays,
      workingDays,
      offDays,
      weeklyOffs: firstEmp?.weeklyOffDays ?? 0,
      holidays: firstEmp?.holidayDays ?? 0,
    }
  }, [attendanceData])

  const handleConfirmRevertBiometric = (fields: string[]) => {
    if (!selectedRevertSummary) return
    revertMutation.mutate(
      { id: selectedRevertSummary.id, request: { fields, rowVersion: selectedRevertSummary.rowVersion } },
      {
        onSuccess: () => {
          setIsRevertModalOpen(false)
          refetch()
        },
      }
    )
  }

  const handleReset = () => {
    if (confirm("Discard all unsaved edits?")) {
      refetch()
    }
  }

  const handleSyncFromBiometric = () => {
    if (confirm(`Aggregate and sync all biometric daily logs into the ${monthYear} Monthly Roster?`)) {
      syncMutation.mutate(monthYear, {
        onSuccess: () => {
          refetch()
        },
      })
    }
  }

  const handleRecalculateAttendance = () => {
    recalcMutation.mutate(
      { monthYear },
      {
        onSuccess: () => {
          refetch()
        },
      }
    )
  }

  // Summary Metrics calculations
  const stats = useMemo(() => {
    const items = Object.values(rows)
    return {
      totalEmployees: items.length,
      totalAbsentDays: items.reduce((acc, r) => acc + (Number(r.absentDays) || 0), 0),
      totalLateMinutes: items.reduce((acc, r) => acc + (Number(r.lateMinutes) || 0), 0),
      totalNightShifts: items.reduce((acc, r) => acc + (Number(r.nightShiftsCount) || 0), 0),
      totalOvertimeMinutes: items.reduce((acc, r) => acc + (Number(r.overtimeMinutes) || 0), 0),
    }
  }, [rows])

  // Exceptions breakdown and search filter
  const exceptionCounts = useMemo(() => {
    return {
      all: exceptions.length,
      singlePunch: exceptions.filter(
        (e) =>
          e.exceptionType === "MISSING_CHECKIN" ||
          e.exceptionType === "MISSING_CHECKOUT" ||
          e.exceptionType === "SINGLE_PUNCH_MISSING" ||
          (e.isSinglePunchMissing && (e.totalPunches ?? 1) <= 1)
      ).length,
      midShift: exceptions.filter(
        (e) => e.exceptionType === "MID_SHIFT_EXIT_REVIEW" || e.exceptionType === "EARLY_LEAVE_REVIEW"
      ).length,
      ambiguous: exceptions.filter(
        (e) => e.exceptionType === "AMBIGUOUS_PUNCH_SEQUENCE" || e.exceptionType === "ODD_PUNCH_SEQUENCE"
      ).length,
      night: exceptions.filter((e) => e.exceptionType === "UNSCHEDULED_NIGHT_SHIFT").length,
      overtime: exceptions.filter((e) => e.exceptionType === "EXTRA_HOURS_OVERTIME").length,
    }
  }, [exceptions])

  const filteredExceptions = useMemo(() => {
    return exceptions.filter((ex) => {
      if (selectedEmployeeId && ex.employeeId !== selectedEmployeeId) return false
      const isSingle =
        ex.exceptionType === "MISSING_CHECKIN" ||
        ex.exceptionType === "MISSING_CHECKOUT" ||
        ex.exceptionType === "SINGLE_PUNCH_MISSING" ||
        (ex.isSinglePunchMissing && (ex.totalPunches ?? 1) <= 1)
      const isMidShift = ex.exceptionType === "MID_SHIFT_EXIT_REVIEW" || ex.exceptionType === "EARLY_LEAVE_REVIEW"
      const isAmbiguous = ex.exceptionType === "AMBIGUOUS_PUNCH_SEQUENCE" || ex.exceptionType === "ODD_PUNCH_SEQUENCE"
      if (exceptionFilterType === "SINGLE_PUNCH" && !isSingle) return false
      if (exceptionFilterType === "MID_SHIFT" && !isMidShift) return false
      if (exceptionFilterType === "AMBIGUOUS" && !isAmbiguous) return false
      if (exceptionFilterType === "NIGHT" && ex.exceptionType !== "UNSCHEDULED_NIGHT_SHIFT") return false
      if (exceptionFilterType === "OVERTIME" && ex.exceptionType !== "EXTRA_HOURS_OVERTIME") return false

      if (exceptionSearch.trim()) {
        const query = exceptionSearch.toLowerCase().trim()
        const matchName = ex.employeeName.toLowerCase().includes(query)
        const matchCode = ex.employeeCode.toLowerCase().includes(query)
        if (!matchName && !matchCode) return false
      }

      return true
    })
  }, [exceptions, selectedEmployeeId, exceptionFilterType, exceptionSearch])

  const paginatedExceptions = useMemo(() => {
    const start = (exceptionPage - 1) * exceptionPageSize
    return filteredExceptions.slice(start, start + exceptionPageSize)
  }, [filteredExceptions, exceptionPage, exceptionPageSize])

  const renderPunchDetails = (ex: AttendanceExceptionDto) => {
    // Check if multi-session details are present in resolutionNotes
    const sessionMatch = ex.resolutionNotes?.match(/Day:\s*([0-9:]+\s*-\s*[0-9:]+)\s*\|\s*Night:\s*([0-9:]+\s*-\s*[0-9:]+)/i)
    if (sessionMatch) {
      return (
        <div className="flex items-center gap-1.5 flex-wrap">
          <span className="inline-flex items-center px-2 py-0.5 rounded-md text-[11px] font-mono font-medium bg-amber-50 text-amber-900 border border-amber-200/60">
            Day: {sessionMatch[1]}
          </span>
          <span className="inline-flex items-center px-2 py-0.5 rounded-md text-[11px] font-mono font-medium bg-indigo-50 text-indigo-900 border border-indigo-200/60">
            Night: {sessionMatch[2]}
          </span>
        </div>
      )
    }

    const pIn = ex.firstPunchIn || ex.recordedPunchIn
    const pOut = ex.lastPunchOut || ex.recordedPunchOut
    const isSingle =
      ex.isSinglePunchMissing ||
      ex.exceptionType === "SINGLE_PUNCH_MISSING" ||
      (!pOut && !!pIn) ||
      (pIn && pOut && pIn === pOut && !ex.isNightShift && (ex.totalPunches ?? 1) <= 1)

    if (pIn && isSingle) {
      return (
        <span className="text-slate-800 font-mono font-medium">
          In: {pIn.substring(0, 5)}{" "}
          <span className="text-amber-600 font-semibold font-sans text-xs">(No Out)</span>
        </span>
      )
    }
    if (!pIn && pOut) {
      return (
        <span className="text-slate-800 font-mono font-medium">
          Out: {pOut.substring(0, 5)}{" "}
          <span className="text-amber-600 font-semibold font-sans text-xs">(No In)</span>
        </span>
      )
    }
    if (pIn && pOut) {
      return (
        <span className="text-slate-800 font-mono font-medium">
          {pIn.substring(0, 5)} - {pOut.substring(0, 5)}
        </span>
      )
    }
    return <span className="text-slate-400 font-mono">--:--</span>
  }

  const rowList = useMemo(() => {
    let list = Object.values(rows)
    if (selectedEmployeeId) {
      list = list.filter((r) => r.employeeId === selectedEmployeeId)
    }
    return list
  }, [rows, selectedEmployeeId])

  const activeCalendarEmployee = useMemo(() => {
    if (!selectedCalendarEmployeeId) return null
    const row = rows[selectedCalendarEmployeeId]
    if (!row) return null
    const original = attendanceData?.find((a) => a.employeeId === selectedCalendarEmployeeId)
    return {
      ...(original || {}),
      employeeId: row.employeeId,
      employeeCode: row.employeeCode,
      employeeName: row.employeeName,
      category: row.category,
      departmentName: row.departmentName,
      payType: row.payType,
      daysPresent: row.daysPresent,
      absentDays: row.absentDays,
      lateMinutes: row.lateMinutes,
      nightShiftsCount: row.nightShiftsCount,
      overtimeHours: row.overtimeHours,
      overtimeMinutes: row.overtimeMinutes,
      pendingExceptionsCount: row.pendingExceptionsCount,
      weeklyOffDays: row.weeklyOffDays ?? original?.weeklyOffDays ?? 0,
      holidayDays: row.holidayDays ?? original?.holidayDays ?? 0,
      totalCalendarDays: row.totalCalendarDays ?? original?.totalCalendarDays ?? 30,
      totalPayableDays: row.totalPayableDays ?? original?.totalPayableDays ?? 0,
      isManualOverride: row.isDirty || (row.overriddenFields && row.overriddenFields.length > 0) || original?.isManualOverride,
      overriddenFields: row.overriddenFields || original?.overriddenFields || [],
      overrideReason: row.overrideReason || original?.overrideReason || "",
    } as AttendanceSummaryDto
  }, [selectedCalendarEmployeeId, rows, attendanceData])

  return (
    <div className="space-y-6">
      {/* Top Header with Global Month Selector */}
      <div className="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-4 pb-2">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 font-display tracking-tight flex items-center gap-2.5">
            <CalendarCheck className="w-7 h-7 text-blue-600" />
            <span>Attendance & Shift Management</span>
          </h1>
          <p className="text-sm text-slate-500 mt-1">
            Biometric punch logs, shift pairing, exception review, and monthly payroll rosters.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2.5">
          <button
            onClick={() => setIsHolidayModalOpen(true)}
            className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl border border-sky-200 bg-sky-50 hover:bg-sky-100 text-sky-700 font-medium text-xs shadow-2xs transition-colors cursor-pointer"
            title="Manage official paid company holidays and absence exemptions"
          >
            <Calendar className="w-3.5 h-3.5 text-sky-600" />
            <span>Company Holidays 📅</span>
          </button>

          <button
            onClick={() => setIsDevicesModalOpen(true)}
            className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl border border-blue-200 bg-blue-50 hover:bg-blue-100 text-blue-700 font-medium text-xs shadow-2xs transition-colors cursor-pointer"
            title="Configure real-time ZKTeco K40 devices and live TCP sync"
          >
            <Radio className="w-3.5 h-3.5 text-blue-600 animate-pulse" />
            <span>Biometric Devices (Live)</span>
          </button>

          <button
            onClick={() => setIsUploadModalOpen(true)}
            className="inline-flex items-center gap-2 px-3.5 py-2 rounded-xl bg-slate-900 hover:bg-slate-800 text-white font-medium text-xs shadow-sm transition-colors cursor-pointer"
          >
            <UploadCloud className="w-4 h-4 text-blue-400" />
            <span>Upload Biometric (.dat)</span>
          </button>

          <button
            onClick={handleRecalculateAttendance}
            disabled={recalcMutation.isPending || isPayrollLocked}
            className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl border border-indigo-200 bg-indigo-50 hover:bg-indigo-100 text-indigo-700 font-medium text-xs shadow-2xs transition-colors cursor-pointer disabled:opacity-50"
            title="Re-pair punches and recalculate late minutes and overtime from latest rosters"
          >
            <RefreshCw className={`w-3.5 h-3.5 text-indigo-600 ${recalcMutation.isPending ? "animate-spin" : ""}`} />
            <span>{recalcMutation.isPending ? "Recalculating..." : "Recalculate Attendance"}</span>
          </button>

          <button
            onClick={() => setIsForceRecalcModalOpen(true)}
            disabled={forceRecalcMutation.isPending || isPayrollLocked}
            className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl border border-rose-200 bg-rose-50 hover:bg-rose-100 text-rose-700 font-medium text-xs shadow-2xs transition-colors cursor-pointer disabled:opacity-50"
            title="Force recalculate attendance for this month, discarding all manual overrides"
          >
            <RotateCcw className={`w-3.5 h-3.5 text-rose-600 ${forceRecalcMutation.isPending ? "animate-spin" : ""}`} />
            <span>Force Recalculate</span>
          </button>

          <button
            onClick={handleSyncFromBiometric}
            disabled={syncMutation.isPending}
            className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl border border-slate-200 bg-white hover:bg-slate-50 text-slate-700 font-medium text-xs shadow-2xs transition-colors cursor-pointer disabled:opacity-50"
            title="Recalculate monthly totals from paired daily attendance punches"
          >
            <RefreshCw className={`w-3.5 h-3.5 text-blue-600 ${syncMutation.isPending ? "animate-spin" : ""}`} />
            <span>{syncMutation.isPending ? "Syncing..." : "Sync from Punches"}</span>
          </button>

          {exceptions.length > 0 && (
            <button
              onClick={() => setIsBulkResolveModalOpen(true)}
              className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl bg-amber-600 hover:bg-amber-700 text-white font-medium text-xs shadow-2xs transition-colors cursor-pointer"
              title="Bulk resolve single-punch missing checkouts with suggested shift end times"
            >
              <CheckCheck className="w-3.5 h-3.5" />
              <span>Bulk Resolve ({exceptions.length})</span>
            </button>
          )}

          {activeTab === "roster" && dirtyCount > 0 && (
            <button
              onClick={handleReset}
              className="inline-flex items-center gap-1.5 px-3 py-2 rounded-xl border border-slate-200 text-slate-600 hover:bg-slate-50 text-xs font-medium transition-colors cursor-pointer"
            >
              <RotateCcw className="w-3.5 h-3.5" />
              <span>Discard ({dirtyCount})</span>
            </button>
          )}

          {activeTab === "roster" && (
            <button
              onClick={handleSaveAll}
              disabled={dirtyCount === 0 || bulkMutation.isPending}
              className="inline-flex items-center gap-2 px-4 py-2 rounded-xl bg-blue-600 hover:bg-blue-700 text-white font-medium text-xs shadow-md shadow-blue-100 transition-all disabled:opacity-50 cursor-pointer"
            >
              <Save className="w-4 h-4" />
              <span>
                {bulkMutation.isPending
                  ? "Saving..."
                  : dirtyCount > 0
                  ? `Save ${dirtyCount} Changes`
                  : "All Saved"}
              </span>
            </button>
          )}
        </div>
      </div>

      {/* Unified Enterprise Filter Bar (SAP Fiori List-Report Pattern) */}
      <div className="bg-white rounded-2xl border border-slate-200/80 shadow-xs p-4 space-y-3">
        <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
          <div className="flex flex-wrap items-center gap-3">
            {/* 1. Global Payroll Month */}
            <div className="flex items-center gap-2 bg-slate-50 border border-slate-200 px-3 py-1.5 rounded-xl shadow-2xs">
              <Calendar className="w-4 h-4 text-blue-600 shrink-0" />
              <span className="text-xs font-semibold text-slate-700">Payroll Month:</span>
              <input
                type="month"
                value={monthYear}
                onChange={(e) => handleMonthChange(e.target.value)}
                className="text-xs font-bold text-slate-900 bg-transparent focus:outline-hidden font-mono cursor-pointer"
              />
            </div>

            {/* 2. Category Filter Tabs */}
            <div className="flex items-center gap-1 bg-slate-50 border border-slate-200 p-1 rounded-xl">
              {[
                { label: "All Categories", value: "" },
                { label: "Salaries Labor", value: "Salaries Labor" },
                { label: "Daily Wages", value: "Daily Wages" },
                { label: "Office Staff", value: "Office Staff" },
              ].map((tab) => (
                <button
                  key={tab.value}
                  onClick={() => {
                    setCategory(tab.value)
                    setDailyPage(1)
                    setExceptionPage(1)
                  }}
                  className={`px-2.5 py-1 rounded-lg text-xs font-semibold transition-all whitespace-nowrap cursor-pointer ${
                    category === tab.value
                      ? "bg-blue-600 text-white shadow-xs"
                      : "text-slate-600 hover:text-slate-900"
                  }`}
                >
                  {tab.label}
                </button>
              ))}
            </div>
          </div>

          {/* 3. Searchable Combobox for 900+ Employees (Instant Typeahead + Category-aware) */}
          <div className="w-full lg:w-96">
            <EmployeeCombobox
              employees={sortedEmployees}
              selectedId={selectedEmployeeId}
              onSelect={(id) => {
                setSelectedEmployeeId(id)
                setDailyPage(1)
                setExceptionPage(1)
              }}
              categoryFilter={category}
              placeholder="Search 900+ employees by name or code..."
            />
          </div>
        </div>

        {/* Active Investigation Context Pill */}
        {selectedEmployee && (
          <div className="flex items-center justify-between text-xs bg-blue-50/90 border border-blue-200 text-blue-950 px-3.5 py-2 rounded-xl animate-in fade-in duration-150">
            <div className="flex items-center gap-2 flex-wrap">
              <span className="font-semibold text-blue-700">Synchronized Employee Context:</span>
              <span className="font-mono font-bold text-blue-900 bg-blue-100/70 px-2 py-0.5 rounded-md">
                [{selectedEmployee.code}]
              </span>
              <span className="font-bold text-slate-900">{selectedEmployee.fullName}</span>
              <span className="text-[11px] px-2 py-0.5 rounded-full bg-slate-200/80 font-semibold text-slate-700">
                {selectedEmployee.departmentName || selectedEmployee.category}
              </span>
              <span className="text-slate-400">•</span>
              <span className="text-slate-500 text-[11px]">All operational tabs below are filtered to this worker</span>
            </div>
            <button
              type="button"
              onClick={() => setSelectedEmployeeId("")}
              className="inline-flex items-center gap-1 font-semibold text-blue-700 hover:text-blue-900 hover:underline cursor-pointer shrink-0 ml-2"
            >
              <span>Clear Filter</span>
              <X className="w-3.5 h-3.5" />
            </button>
          </div>
        )}

        {/* Notice for master configuration tabs */}
        {selectedEmployeeId && ["shifts", "rules"].includes(activeTab) && (
          <div className="rounded-xl border border-sky-200 bg-sky-50 px-3 py-2 text-xs text-sky-800 flex items-center gap-2 animate-in fade-in duration-150">
            <Info className="w-4 h-4 text-sky-600 shrink-0" />
            <span>Company-wide policy configuration — Employee filter is ignored for master policy settings.</span>
          </div>
        )}
      </div>

      {/* Main Tab Switcher */}
      <div className="flex border-b border-slate-200 gap-6 overflow-x-auto scrollbar-none">
        <button
          onClick={() => setActiveTab("roster")}
          className={`pb-3 text-sm font-semibold border-b-2 transition-all flex items-center gap-2 cursor-pointer whitespace-nowrap shrink-0 ${
            activeTab === "roster"
              ? "border-blue-600 text-blue-600"
              : "border-transparent text-slate-500 hover:text-slate-800"
          }`}
        >
          <Calendar className="w-4 h-4" />
          <span>Monthly Summary Roster</span>
        </button>

        <button
          onClick={() => setActiveTab("daily")}
          className={`pb-3 text-sm font-semibold border-b-2 transition-all flex items-center gap-2 cursor-pointer whitespace-nowrap shrink-0 ${
            activeTab === "daily"
              ? "border-blue-600 text-blue-600"
              : "border-transparent text-slate-500 hover:text-slate-800"
          }`}
        >
          <Clock className="w-4 h-4" />
          <span>Daily Punch Pairing</span>
          {dailyData?.totalCount !== undefined && (
            <span className="px-2 py-0.5 rounded-full text-[10px] font-bold bg-slate-100 text-slate-700 border border-slate-200">
              {dailyData.totalCount}
            </span>
          )}
        </button>

        <button
          onClick={() => setActiveTab("exceptions")}
          className={`pb-3 text-sm font-semibold border-b-2 transition-all flex items-center gap-2 cursor-pointer whitespace-nowrap shrink-0 ${
            activeTab === "exceptions"
              ? "border-blue-600 text-blue-600"
              : "border-transparent text-slate-500 hover:text-slate-800"
          }`}
        >
          <AlertTriangle className="w-4 h-4" />
          <span>Exceptions Review Queue</span>
          {exceptions.length > 0 && (
            <span className="px-2 py-0.5 rounded-full text-[10px] font-bold bg-amber-100 text-amber-700 border border-amber-200">
              {exceptions.length}
            </span>
          )}
        </button>

        <button
          onClick={() => setActiveTab("duty-roster")}
          className={`pb-3 text-sm font-semibold border-b-2 transition-all flex items-center gap-2 cursor-pointer whitespace-nowrap shrink-0 ${
            activeTab === "duty-roster"
              ? "border-blue-600 text-blue-600"
              : "border-transparent text-slate-500 hover:text-slate-800"
          }`}
        >
          <CalendarCheck className="w-4 h-4" />
          <span>Duty Roster & Scheduling</span>
        </button>

        <button
          onClick={() => setActiveTab("overtime-approvals")}
          className={`pb-3 text-sm font-semibold border-b-2 transition-all flex items-center gap-2 cursor-pointer whitespace-nowrap shrink-0 ${
            activeTab === "overtime-approvals"
              ? "border-blue-600 text-blue-600"
              : "border-transparent text-slate-500 hover:text-slate-800"
          }`}
        >
          <Clock className="w-4 h-4 text-amber-500" />
          <span>Overtime Approvals</span>
          {pendingOvertimeCount > 0 && (
            <span className="px-2 py-0.5 rounded-full text-[10px] font-bold bg-amber-100 text-amber-800 border border-amber-300">
              {pendingOvertimeCount} Pending
            </span>
          )}
        </button>

        <div className="h-5 w-px bg-slate-200 my-auto shrink-0" aria-hidden="true" />

        <button
          onClick={() => setActiveTab("shifts")}
          className={`pb-3 text-sm font-semibold border-b-2 transition-all flex items-center gap-2 cursor-pointer whitespace-nowrap shrink-0 ${
            activeTab === "shifts"
              ? "border-blue-600 text-blue-600"
              : "border-transparent text-slate-500 hover:text-slate-800"
          }`}
        >
          <Settings2 className="w-4 h-4" />
          <span>Shift Schedules & Policies</span>
        </button>

        <button
          onClick={() => setActiveTab("rules")}
          className={`pb-3 text-sm font-semibold border-b-2 transition-all flex items-center gap-2 cursor-pointer whitespace-nowrap shrink-0 ${
            activeTab === "rules"
              ? "border-blue-600 text-blue-600"
              : "border-transparent text-slate-500 hover:text-slate-800"
          }`}
        >
          <Sliders className="w-4 h-4" />
          <span>Attendance Rules</span>
        </button>
      </div>

      {/* Tab 1: Monthly Summary Roster */}
      {activeTab === "roster" && (
        <div className="space-y-6 animate-in fade-in duration-150">
          {/* Payroll Period Lock Warning Banner */}
          {isPayrollLocked && (
            <div className="rounded-2xl border border-amber-300 bg-amber-50 p-4 flex items-center justify-between shadow-xs">
              <div className="flex items-center gap-3">
                <div className="p-2.5 rounded-xl bg-amber-100 text-amber-800 shrink-0">
                  <Lock className="w-5 h-5" />
                </div>
                <div>
                  <h4 className="text-sm font-bold text-amber-950 flex items-center gap-2">
                    <span>Payroll Locked for {monthYear}</span>
                    <span className="px-2 py-0.5 rounded text-[10px] font-black uppercase tracking-wider bg-amber-200 text-amber-900 border border-amber-300">
                      Approved / Paid
                    </span>
                  </h4>
                  <p className="text-xs text-amber-800 mt-0.5">
                    Attendance records and salary calculations for this period are finalized and read-only. Unlocking requires salary approval reversal by an authorized payroll admin.
                  </p>
                </div>
              </div>
            </div>
          )}
          {/* Summary Stat Cards */}
          <div className="grid grid-cols-2 sm:grid-cols-5 gap-3">
            <div className="bg-white p-3.5 rounded-2xl border border-slate-100 shadow-xs">
              <div className="flex items-center gap-2 text-slate-500 text-xs font-medium mb-1">
                <Users className="w-4 h-4 text-blue-600" />
                <span>Active Staff</span>
              </div>
              <div className="text-xl font-bold font-mono text-slate-900">{stats.totalEmployees}</div>
            </div>

            <div className="bg-white p-3.5 rounded-2xl border border-slate-100 shadow-xs">
              <div className="flex items-center gap-2 text-slate-500 text-xs font-medium mb-1">
                <AlertCircle className="w-4 h-4 text-amber-500" />
                <span>Total Absents</span>
              </div>
              <div className="text-xl font-bold font-mono text-amber-600">{stats.totalAbsentDays} d</div>
            </div>

            <div className="bg-white p-3.5 rounded-2xl border border-slate-100 shadow-xs">
              <div className="flex items-center gap-2 text-slate-500 text-xs font-medium mb-1">
                <Clock className="w-4 h-4 text-rose-500" />
                <span>Late Arrivals</span>
              </div>
              <div className="text-xl font-bold font-mono text-rose-600">
                {stats.totalLateMinutes.toLocaleString()} m
              </div>
            </div>

            <div className="bg-white p-3.5 rounded-2xl border border-slate-100 shadow-xs">
              <div className="flex items-center gap-2 text-slate-500 text-xs font-medium mb-1">
                <Moon className="w-4 h-4 text-indigo-600" />
                <span>Night Shifts</span>
              </div>
              <div className="text-xl font-bold font-mono text-indigo-600">{stats.totalNightShifts}</div>
            </div>

            <div className="bg-white p-3.5 rounded-2xl border border-slate-100 shadow-xs">
              <div className="flex items-center gap-2 text-slate-500 text-xs font-medium mb-1">
                <Clock className="w-4 h-4 text-emerald-600" />
                <span>Overtime</span>
              </div>
              <div className="text-xl font-bold font-mono text-emerald-600">
                {stats.totalOvertimeMinutes.toLocaleString()} m{" "}
                <span className="text-xs font-normal text-slate-400">
                  ({(stats.totalOvertimeMinutes / 60).toFixed(1)}h)
                </span>
              </div>
            </div>
          </div>

          {/* Pre-Payroll Exception Alert Banner */}
          {exceptions.length > 0 && (
            <div className="bg-amber-50/90 border border-amber-200 rounded-2xl p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-3 shadow-xs animate-in fade-in duration-200">
              <div className="flex items-center gap-3">
                <div className="w-10 h-10 rounded-xl bg-amber-100 flex items-center justify-center text-amber-700 shrink-0">
                  <AlertTriangle className="w-5 h-5" />
                </div>
                <div>
                  <h4 className="text-sm font-bold text-amber-950 flex items-center gap-2">
                    <span>Action Required: {exceptions.length} Attendance Exceptions in {monthYear}</span>
                  </h4>
                  <p className="text-xs text-amber-700 mt-0.5">
                    Missing checkouts and unscheduled shifts must be resolved before monthly payroll calculations are finalized.
                  </p>
                </div>
              </div>
              <div className="flex items-center gap-2 shrink-0">
                <button
                  onClick={() => setIsBulkResolveModalOpen(true)}
                  className="px-3.5 py-2 rounded-xl bg-amber-600 hover:bg-amber-700 text-white font-semibold text-xs shadow-xs transition-colors cursor-pointer flex items-center gap-1.5"
                >
                  <CheckCheck className="w-4 h-4" />
                  <span>Bulk Resolve Missing Checkouts</span>
                </button>
              </div>
            </div>
          )}

          {/* Calendar Month Summary Metrics */}
          <div className="bg-white rounded-2xl border border-slate-100 shadow-xs p-3.5 flex flex-wrap items-center justify-between gap-3 text-xs text-slate-500">
            <div className="flex items-center gap-3">
              <span className="font-mono font-bold text-slate-900 text-sm">{monthYear} Roster Summary</span>
              <span className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-lg bg-slate-100 text-slate-700 font-mono font-medium">
                <strong>{monthCalendarContext.totalDays}</strong> Total Days • <strong>{monthCalendarContext.workingDays}</strong> Working Days • <strong>{monthCalendarContext.offDays}</strong> Off/Hols
              </span>
            </div>
            <span className="font-medium text-slate-600">Showing {rowList.length} employee(s)</span>
          </div>

          {/* Editable Attendance Table */}
          <div className="bg-white rounded-2xl border border-slate-100 shadow-xs overflow-hidden">
            <div className="overflow-x-auto">
              <table className="w-full text-left border-collapse text-xs">
                <thead>
                  <tr className="border-b border-slate-100 bg-slate-50/75 text-slate-600 font-semibold uppercase tracking-wider">
                    <th className="py-3.5 px-4">Code</th>
                    <th className="py-3.5 px-4 min-w-[160px]">Employee</th>
                    <th className="py-3.5 px-4">Category</th>
                    <th className="py-3.5 px-4 w-24">Attended</th>
                    <th className="py-3.5 px-4 w-24">Off / Hol</th>
                    <th className="py-3.5 px-4 w-28">Paid Days</th>
                    <th className="py-3.5 px-4 w-28">Pending Review</th>
                    <th className="py-3.5 px-4 w-24">Absent</th>
                    <th className="py-3.5 px-4 w-24">Late (Mins)</th>
                    <th className="py-3.5 px-4 w-24">Unauth Abs</th>
                    <th className="py-3.5 px-4 w-24">Payable</th>
                    <th className="py-3.5 px-4 w-32">Nights (Count)</th>
                    <th className="py-3.5 px-4 w-32">Overtime (Mins)</th>
                    <th className="py-3.5 px-4 text-center">Status</th>
                    <th className="py-3.5 px-4 text-center w-24">Actions</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {isLoading ? (
                    <tr>
                      <td colSpan={15} className="py-12 text-center text-slate-400">
                        <div className="inline-flex items-center gap-2">
                          <div className="w-4 h-4 border-2 border-blue-600 border-t-transparent rounded-full animate-spin" />
                          <span>Loading attendance roster for {monthYear}...</span>
                        </div>
                      </td>
                    </tr>
                  ) : rowList.length === 0 ? (
                    <tr>
                      <td colSpan={15} className="py-12 text-center text-slate-400">
                        No active employees found matching the filters.
                      </td>
                    </tr>
                  ) : (
                    rowList.map((r) => {
                      return (
                        <tr
                          key={r.employeeId}
                          className={`hover:bg-slate-50/80 transition-colors ${
                            r.isDirty ? "bg-blue-50/40" : ""
                          } ${selectedCalendarEmployeeId === r.employeeId ? "bg-sky-50/70 ring-1 ring-sky-300" : ""}`}
                        >
                          <td className="py-2.5 px-4 font-mono font-medium text-slate-700">
                            {r.employeeCode}
                          </td>
                          <td className="py-2.5 px-4">
                            <div className="flex items-center justify-between gap-2">
                              <div>
                                <button
                                  type="button"
                                  onClick={() => {
                                    setSelectedCalendarEmployeeId(r.employeeId)
                                    setIsCalendarDrawerOpen(true)
                                  }}
                                  className="font-semibold text-slate-900 hover:text-sky-700 hover:underline text-left cursor-pointer flex items-center gap-1.5 group"
                                  title="Click to view full monthly attendance calendar"
                                >
                                  <span>{r.employeeName}</span>
                                  <Calendar className="w-3.5 h-3.5 text-slate-400 group-hover:text-sky-600 transition" />
                                </button>
                                <div className="text-[10px] text-slate-400">
                                  {r.dailyShiftHours}h Day Shift · {r.departmentName || r.category}
                                </div>
                              </div>
                              <div className="flex items-center gap-1">
                                <button
                                  type="button"
                                  onClick={() => {
                                    setSelectedCalendarEmployeeId(r.employeeId)
                                    setIsCalendarDrawerOpen(true)
                                  }}
                                  className="p-1 rounded-md text-slate-400 hover:text-sky-600 hover:bg-sky-50 transition"
                                  title="Open Attendance Calendar Drawer"
                                >
                                  <Calendar className="w-3.5 h-3.5" />
                                </button>
                                <button
                                  type="button"
                                  onClick={() => {
                                    setSelectedEmployeeId(r.employeeId)
                                    setActiveTab("daily")
                                  }}
                                  className="p-1 rounded-md text-slate-400 hover:text-blue-600 hover:bg-blue-50 transition"
                                  title="View Daily Punches for this employee"
                                >
                                  <Clock className="w-3.5 h-3.5" />
                                </button>
                              </div>
                            </div>
                          </td>
                          <td className="py-2.5 px-4">
                            <span className="inline-flex items-center px-2 py-0.5 rounded-full text-[10px] font-medium bg-slate-100 text-slate-700">
                              {r.category}
                            </span>
                          </td>

                          <td className="py-2.5 px-4">
                            <div className="relative inline-block">
                              <input
                                type="number"
                                min="0"
                                max="31"
                                step="1"
                                disabled={isPayrollLocked}
                                value={r.daysPresent ?? ""}
                                onChange={(e) =>
                                  handleCellChange(
                                    r.employeeId,
                                    "daysPresent",
                                    Number(e.target.value)
                                  )
                                }
                                className={`w-16 text-xs font-semibold rounded-lg border px-2 py-1.5 font-mono text-center text-slate-900 focus:outline-hidden focus:ring-2 focus:ring-blue-500 disabled:bg-slate-100 disabled:opacity-60 ${
                                  r.overriddenFields?.includes("DaysPresent")
                                    ? "border-purple-400 bg-purple-50/60 font-bold"
                                    : "border-slate-300"
                                }`}
                                title={r.overriddenFields?.includes("DaysPresent") ? `Manually overridden (Reason: "${r.overrideReason || 'N/A'}")` : undefined}
                              />
                              {r.overriddenFields?.includes("DaysPresent") && (
                                <span className="absolute -top-1 -right-1 h-2 w-2 rounded-full bg-purple-600 ring-2 ring-white" title="Manual override active" />
                              )}
                            </div>
                          </td>

                          <td className="py-2.5 px-4">
                            <span
                              className="inline-flex items-center px-2 py-0.5 rounded-md text-[11px] font-mono font-medium bg-slate-100 text-slate-700"
                              title={`${r.weeklyOffDays ?? 0} Weekly Offs + ${r.holidayDays ?? 0} Holidays`}
                            >
                              {(r.weeklyOffDays ?? 0) + (r.holidayDays ?? 0)} Off
                            </span>
                          </td>

                          <td className="py-2.5 px-4">
                            {(() => {
                              const paidDays = r.payType === PayType.DailyWage
                                ? (r.daysPresent ?? 0)
                                : Math.max(0, (r.totalCalendarDays || 30) - (r.absentDays ?? 0))
                              return (
                                <span
                                  className="inline-flex items-center px-2.5 py-1 rounded-full text-xs font-bold font-mono bg-emerald-50 text-emerald-800 border border-emerald-200"
                                  title={`Total Paid Days for payroll: ${paidDays} Days`}
                                >
                                  {paidDays} Paid
                                </span>
                              )
                            })()}
                          </td>

                          <td className="py-2.5 px-4">
                            {r.pendingExceptionsCount > 0 ? (
                              <button
                                onClick={() => setIsBulkResolveModalOpen(true)}
                                className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-[11px] font-bold bg-amber-100 text-amber-800 border border-amber-200 hover:bg-amber-200 transition-colors cursor-pointer"
                                title="Click to bulk resolve single-punch exceptions"
                              >
                                <AlertTriangle className="w-3 h-3 text-amber-600" />
                                <span>{r.pendingExceptionsCount} Pending</span>
                              </button>
                            ) : (
                              <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-[10px] font-medium bg-emerald-50 text-emerald-700">
                                <Check className="w-3 h-3 text-emerald-600" />
                                <span>Clear</span>
                              </span>
                            )}
                          </td>

                          <td className="py-2.5 px-4">
                            <div className="relative inline-block">
                              <input
                                type="number"
                                min="0"
                                max="31"
                                step="1"
                                disabled={isPayrollLocked}
                                value={r.absentDays ?? ""}
                                onChange={(e) =>
                                  handleCellChange(
                                    r.employeeId,
                                    "absentDays",
                                    Number(e.target.value)
                                  )
                                }
                                className={`w-16 text-xs font-semibold rounded-lg border px-2 py-1.5 font-mono text-center focus:outline-hidden focus:ring-2 focus:ring-blue-500 disabled:bg-slate-100 disabled:opacity-60 ${
                                  r.overriddenFields?.includes("AbsentDays")
                                    ? "border-purple-400 bg-purple-50/60 font-bold"
                                    : r.absentDays > 0
                                    ? "border-rose-300 bg-rose-50/50 text-rose-700 font-bold"
                                    : "border-slate-300 text-slate-900"
                                }`}
                                title={r.overriddenFields?.includes("AbsentDays") ? `Manually overridden (Reason: "${r.overrideReason || 'N/A'}")` : undefined}
                              />
                              {r.overriddenFields?.includes("AbsentDays") && (
                                <span className="absolute -top-1 -right-1 h-2 w-2 rounded-full bg-purple-600 ring-2 ring-white" title="Manual override active" />
                              )}
                            </div>
                          </td>

                          <td className="py-2.5 px-4">
                            <div className="relative inline-block">
                              <input
                                type="number"
                                min="0"
                                step="1"
                                disabled={isPayrollLocked}
                                value={r.lateMinutes ?? ""}
                                onChange={(e) =>
                                  handleCellChange(
                                    r.employeeId,
                                    "lateMinutes",
                                    Number(e.target.value)
                                  )
                                }
                                className={`w-20 text-xs font-semibold rounded-lg border px-2 py-1.5 font-mono text-center text-slate-900 focus:outline-hidden focus:ring-2 focus:ring-blue-500 disabled:bg-slate-100 disabled:opacity-60 ${
                                  r.overriddenFields?.includes("LateMinutes")
                                    ? "border-purple-400 bg-purple-50/60 font-bold"
                                    : "border-slate-300"
                                }`}
                                title={r.overriddenFields?.includes("LateMinutes") ? `Manually overridden (Reason: "${r.overrideReason || 'N/A'}")` : undefined}
                              />
                              {r.overriddenFields?.includes("LateMinutes") && (
                                <span className="absolute -top-1 -right-1 h-2 w-2 rounded-full bg-purple-600 ring-2 ring-white" title="Manual override active" />
                              )}
                            </div>
                          </td>

                          <td className="py-2.5 px-4">
                            <div className="relative inline-block">
                              <input
                                type="number"
                                min="0"
                                step="1"
                                disabled={isPayrollLocked}
                                value={r.unauthorizedAbsenceMinutes ?? 0}
                                onChange={(e) =>
                                  handleCellChange(
                                    r.employeeId,
                                    "unauthorizedAbsenceMinutes",
                                    Number(e.target.value)
                                  )
                                }
                                className={`w-20 text-xs font-semibold rounded-lg border px-2 py-1.5 font-mono text-center focus:outline-hidden focus:ring-2 focus:ring-blue-500 disabled:bg-slate-100 disabled:opacity-60 ${
                                  r.overriddenFields?.includes("UnauthorizedAbsenceMinutes")
                                    ? "border-purple-400 bg-purple-50/60 font-bold text-slate-900"
                                    : (r.unauthorizedAbsenceMinutes ?? 0) > 0
                                    ? "border-rose-300 bg-rose-50/60 text-rose-700 font-bold"
                                    : "border-slate-300 text-slate-900"
                                }`}
                                title={
                                  r.overriddenFields?.includes("UnauthorizedAbsenceMinutes")
                                    ? `Manually overridden (Reason: "${r.overrideReason || 'N/A'}")`
                                    : "Unauthorized mid-shift / early-leave unpaid minutes"
                                }
                              />
                              {r.overriddenFields?.includes("UnauthorizedAbsenceMinutes") && (
                                <span className="absolute -top-1 -right-1 h-2 w-2 rounded-full bg-purple-600 ring-2 ring-white" title="Manual override active" />
                              )}
                            </div>
                          </td>

                          <td className="py-2.5 px-4">
                            <span
                              className="inline-flex items-center px-2 py-0.5 rounded-md text-[11px] font-mono font-semibold bg-sky-50 text-sky-800 border border-sky-200"
                              title={`Total Payable Minutes: ${r.totalPayableMinutes ?? 0}m | Authorized Paid Abs: ${r.authorizedPaidAbsenceMinutes ?? 0}m`}
                            >
                              {Math.round(((r.totalPayableMinutes ?? 0) / 60) * 10) / 10}h
                            </span>
                          </td>

                          <td className="py-2.5 px-4">
                            {r.category === "Office Staff" ? (
                              <span
                                className="inline-flex items-center px-2 py-1 rounded-md text-[11px] font-mono text-slate-400 bg-slate-50 border border-slate-200 cursor-not-allowed select-none"
                                title="Night shift allowance is not applicable for Office Staff"
                              >
                                —
                              </span>
                            ) : (
                              <div className="flex items-center gap-1.5 relative inline-block">
                                <input
                                  type="number"
                                  min="0"
                                  max="31"
                                  step="1"
                                  disabled={isPayrollLocked}
                                  value={r.nightShiftsCount ?? ""}
                                  onChange={(e) =>
                                    handleCellChange(
                                      r.employeeId,
                                      "nightShiftsCount",
                                      Number(e.target.value)
                                    )
                                  }
                                  className={`w-16 text-xs font-semibold rounded-lg border px-2 py-1.5 font-mono text-center text-slate-900 focus:outline-hidden focus:ring-2 focus:ring-blue-500 disabled:bg-slate-100 disabled:opacity-60 ${
                                    r.overriddenFields?.includes("NightShiftsCount")
                                      ? "border-purple-400 bg-purple-50/60 font-bold"
                                      : "border-slate-300"
                                  }`}
                                />
                                {r.overriddenFields?.includes("NightShiftsCount") && (
                                  <span className="absolute -top-1 -right-1 h-2 w-2 rounded-full bg-purple-600 ring-2 ring-white" title="Manual override active" />
                                )}
                                {r.nightShiftsCount > 0 && (
                                  <span className="text-[10px] text-slate-400 font-mono">
                                    ({r.nightShiftsCount * r.defaultNightShiftMinutes}m)
                                  </span>
                                )}
                              </div>
                            )}
                          </td>

                          <td className="py-2.5 px-4">
                            <div className="flex flex-col gap-1 items-start">
                              <div className="flex items-center gap-1.5">
                                <button
                                  type="button"
                                  onClick={() => {
                                    const summaryItem = attendanceData?.find((a) => a.employeeId === r.employeeId) || null
                                    setSelectedBreakdownSummary(summaryItem)
                                  }}
                                  className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-lg text-xs font-semibold bg-blue-50 hover:bg-blue-100 text-blue-700 border border-blue-200 shadow-2xs transition-colors cursor-pointer"
                                  title="Click to view Rate-Aware Overtime Breakdown"
                                >
                                  <Clock className="w-3.5 h-3.5 text-blue-600" />
                                  <span>{r.overtimeHours ?? Math.round((r.overtimeMinutes / 60) * 10) / 10}h</span>
                                  <span className="text-[10px] text-blue-500 font-normal">
                                    ▾
                                  </span>
                                </button>

                                {!isPayrollLocked && (
                                  <button
                                    type="button"
                                    onClick={() => {
                                      const summaryItem = attendanceData?.find((a) => a.employeeId === r.employeeId) || null
                                      setSelectedAdjustSummary(summaryItem)
                                    }}
                                    className="p-1.5 rounded-lg text-amber-700 hover:text-amber-900 bg-amber-50 hover:bg-amber-100 border border-amber-200 transition shadow-2xs cursor-pointer"
                                    title="Add Audited Overtime Adjustment"
                                  >
                                    <Sliders className="w-3.5 h-3.5" />
                                  </button>
                                )}
                              </div>

                              <div className="flex items-center gap-2">
                                {r.finalPayableOvertimeAmount !== undefined && r.finalPayableOvertimeAmount > 0 && (
                                  <span className="text-[10px] font-mono font-bold text-emerald-700">
                                    Rs. {r.finalPayableOvertimeAmount.toLocaleString()}
                                  </span>
                                )}
                                {r.approvedAdjustmentsOvertimeMinutes !== undefined && r.approvedAdjustmentsOvertimeMinutes !== 0 && (
                                  <span
                                    className={`text-[9px] font-mono font-medium px-1.5 py-0.2 rounded ${
                                      r.approvedAdjustmentsOvertimeMinutes > 0
                                        ? "bg-blue-50 text-blue-700 border border-blue-200"
                                        : "bg-rose-50 text-rose-700 border border-rose-200"
                                    }`}
                                    title="Approved adjustments included"
                                  >
                                    {r.approvedAdjustmentsOvertimeMinutes > 0
                                      ? `+${r.approvedAdjustmentsOvertimeMinutes}m`
                                      : `${r.approvedAdjustmentsOvertimeMinutes}m`}
                                  </span>
                                )}
                              </div>
                            </div>
                          </td>

                          <td className="py-2.5 px-4 text-center">
                            {r.isDirty ? (
                              <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-[10px] font-bold bg-amber-100 text-amber-800">
                                Edited
                              </span>
                            ) : r.isManualOverride ? (
                              <span
                                className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-[10px] font-bold bg-purple-100 text-purple-800 border border-purple-200"
                                title={`Manual Override Active: "${r.overrideReason || 'HR Adjustment'}"`}
                              >
                                <Sparkles className="w-3 h-3 text-purple-600" /> Overridden
                              </span>
                            ) : (
                              <CheckCircle2 className="w-4 h-4 text-emerald-500 mx-auto" />
                            )}
                          </td>

                          <td className="py-2.5 px-4 text-center">
                            <div className="flex items-center justify-center gap-1">
                              <button
                                type="button"
                                onClick={() => {
                                  const item = attendanceData?.find((a) => a.employeeId === r.employeeId) || null
                                  setSelectedAuditSummary(item)
                                  setIsAuditModalOpen(true)
                                }}
                                className="p-1.5 rounded-lg text-slate-400 hover:text-indigo-600 hover:bg-indigo-50 transition"
                                title="View Attendance Change History"
                              >
                                <History className="w-3.5 h-3.5" />
                              </button>
                              {r.isManualOverride && !isPayrollLocked && (
                                <button
                                  type="button"
                                  onClick={() => {
                                    const item = attendanceData?.find((a) => a.employeeId === r.employeeId) || null
                                    setSelectedRevertSummary(item)
                                    setIsRevertModalOpen(true)
                                  }}
                                  className="p-1.5 rounded-lg text-slate-400 hover:text-emerald-600 hover:bg-emerald-50 transition"
                                  title="Revert to Biometric Values"
                                >
                                  <RotateCcw className="w-3.5 h-3.5" />
                                </button>
                              )}
                            </div>
                          </td>
                        </tr>
                      )
                    })
                  )}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}

      {/* Tab 2: Daily Punch Pairing */}
      {activeTab === "daily" && (
        <div className="space-y-4 animate-in fade-in duration-150">
          {/* Daily Filter Bar */}
          <div className="bg-white rounded-2xl border border-slate-100 shadow-xs p-4 flex flex-wrap items-center justify-between gap-4 text-xs">
            <div className="flex flex-wrap items-center gap-4">
              <div className="flex items-center gap-2">
                <span className="font-semibold text-slate-600">From Date:</span>
                <input
                  type="date"
                  value={dailyStartDate}
                  onChange={(e) => {
                    setDailyStartDate(e.target.value)
                    setDailyPage(1)
                  }}
                  className="rounded-lg border border-slate-200 px-2.5 py-1 text-slate-800 font-mono"
                />
              </div>

              <div className="flex items-center gap-2">
                <span className="font-semibold text-slate-600">To Date:</span>
                <input
                  type="date"
                  value={dailyEndDate}
                  onChange={(e) => {
                    setDailyEndDate(e.target.value)
                    setDailyPage(1)
                  }}
                  className="rounded-lg border border-slate-200 px-2.5 py-1 text-slate-800 font-mono"
                />
              </div>

              {selectedEmployee ? (
                <div className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-lg bg-blue-50 border border-blue-200 text-blue-900 font-medium">
                  <User className="w-3.5 h-3.5 text-blue-600" />
                  <span>Viewing punches for: <strong>[{selectedEmployee.code}] {selectedEmployee.fullName}</strong></span>
                  <button
                    type="button"
                    onClick={() => setSelectedEmployeeId("")}
                    className="text-blue-600 hover:text-blue-800 ml-1 cursor-pointer"
                    title="Clear employee filter to view all punches"
                  >
                    <X className="w-3 h-3" />
                  </button>
                </div>
              ) : (
                <span className="text-slate-400 font-medium italic">Showing punches for all employees</span>
              )}

              <div className="flex items-center gap-2">
                <span className="font-semibold text-slate-600">Filter Status:</span>
                <select
                  value={dailyHasException === undefined ? "" : String(dailyHasException)}
                  onChange={(e) => {
                    const val = e.target.value
                    setDailyHasException(val === "" ? undefined : val === "true")
                    setDailyPage(1)
                  }}
                  className="rounded-lg border border-slate-200 px-2.5 py-1 text-slate-800"
                >
                  <option value="">All Daily Records</option>
                  <option value="true">Exceptions Only</option>
                  <option value="false">Clean Paired Shifts</option>
                </select>
              </div>
            </div>

            {/* Quick date presets */}
            <div className="flex items-center gap-2">
              <button
                type="button"
                onClick={() => {
                  const current = getMonthBounds()
                  setDailyStartDate(current.startDate)
                  setDailyEndDate(current.endDate)
                  setDailyPage(1)
                }}
                className="px-2.5 py-1 rounded-lg bg-blue-50 text-blue-700 border border-blue-200 font-semibold text-[11px] hover:bg-blue-100 cursor-pointer"
              >
                Current Month
              </button>
              <button
                type="button"
                onClick={() => {
                  setDailyStartDate("")
                  setDailyEndDate("")
                  setDailyPage(1)
                }}
                className="px-2.5 py-1 rounded-lg bg-slate-100 text-slate-700 border border-slate-200 font-semibold text-[11px] hover:bg-slate-200 cursor-pointer"
              >
                All Dates (Full File)
              </button>
            </div>
          </div>

          {/* Daily Table */}
          <div className="bg-white rounded-2xl border border-slate-100 shadow-xs overflow-hidden">
            <div className="overflow-x-auto">
              <table className="w-full text-left border-collapse text-xs">
                <thead>
                  <tr className="border-b border-slate-100 bg-slate-50/75 text-slate-600 font-semibold uppercase tracking-wider">
                    <th className="py-3 px-4">Date</th>
                    <th className="py-3 px-4">Employee</th>
                    <th className="py-3 px-4">Shift</th>
                    <th className="py-3 px-4">First In</th>
                    <th className="py-3 px-4">Last Out</th>
                    <th className="py-3 px-4 text-center">Punches</th>
                    <th className="py-3 px-4 text-right">Late</th>
                    <th className="py-3 px-4 text-right">Paid Brk / Payable</th>
                    <th className="py-3 px-4 text-right">Unauth Abs</th>
                    <th className="py-3 px-4 text-right">Overtime</th>
                    <th className="py-3 px-4 text-center">Flags</th>
                    <th className="py-3 px-4 text-center">Status</th>
                    <th className="py-3 px-4 text-right">Actions</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {isLoadingDaily ? (
                    <tr>
                      <td colSpan={13} className="py-12 text-center text-slate-400">
                        <div className="inline-flex items-center gap-2">
                          <div className="w-4 h-4 border-2 border-blue-600 border-t-transparent rounded-full animate-spin" />
                          <span>Loading paired punch records...</span>
                        </div>
                      </td>
                    </tr>
                  ) : !dailyData?.items || dailyData.items.length === 0 ? (
                    <tr>
                      <td colSpan={13} className="py-12 text-center text-slate-400">
                        <p className="font-medium text-slate-600">No daily records found</p>
                        <p className="text-xs text-slate-400 mt-1">
                          No shifts match the date range and filters. Try clicking "August 2026" or "All Dates".
                        </p>
                      </td>
                    </tr>
                  ) : (
                    dailyData.items.map((row) => (
                      <tr key={row.id} className="hover:bg-slate-50/60 transition-colors">
                        <td className="py-2.5 px-4 font-mono font-medium text-slate-700">{row.date}</td>
                        <td className="py-2.5 px-4">
                          <div className="font-semibold text-slate-900">{row.employeeName}</div>
                          <div className="text-[10px] text-slate-400 font-mono">{row.employeeCode}</div>
                        </td>
                        <td className="py-2.5 px-4">
                          <span className="text-slate-600">{row.shiftName || "Standard"}</span>
                        </td>
                        <td className="py-2.5 px-4 font-mono font-semibold text-slate-800">
                          {(() => {
                            const match = row.resolutionNotes?.match(/Day:\s*([0-9:]+\s*-\s*[0-9:]+)/i)
                            return (
                              <div className="flex flex-col">
                                <span>{row.firstPunchIn ? row.firstPunchIn.substring(0, 5) : "--:--"}</span>
                                {match && (
                                  <span className="text-[10px] font-normal text-amber-800 bg-amber-50 px-1.5 py-0.5 rounded border border-amber-200/50 mt-0.5 inline-block whitespace-nowrap">
                                    Day: {match[1]}
                                  </span>
                                )}
                              </div>
                            )
                          })()}
                        </td>
                        <td className="py-2.5 px-4 font-mono font-semibold text-slate-800">
                          {(() => {
                            const match = row.resolutionNotes?.match(/Night:\s*([0-9:]+\s*-\s*[0-9:]+)/i)
                            return (
                              <div className="flex flex-col">
                                <span>{row.lastPunchOut ? row.lastPunchOut.substring(0, 5) : "--:--"}</span>
                                {match && (
                                  <span className="text-[10px] font-normal text-indigo-800 bg-indigo-50 px-1.5 py-0.5 rounded border border-indigo-200/50 mt-0.5 inline-block whitespace-nowrap">
                                    Night: {match[1]}
                                  </span>
                                )}
                              </div>
                            )
                          })()}
                        </td>
                        <td className="py-2.5 px-4 text-center font-mono text-slate-500">
                          <span className={`px-2 py-0.5 rounded text-xs font-semibold ${row.totalPunches >= 4 ? "bg-purple-50 text-purple-700 border border-purple-200" : ""}`}>
                            {row.totalPunches}
                          </span>
                        </td>
                        <td className="py-2.5 px-4 text-right font-mono">
                          {row.lateMinutes > 0 ? (
                            <span className="text-rose-600 font-bold">+{row.lateMinutes}m</span>
                          ) : (
                            <span className="text-slate-400">0</span>
                          )}
                        </td>
                        <td className="py-2.5 px-4 text-right font-mono">
                          <div className="text-slate-800 font-semibold">
                            {row.payableMinutes ?? (row.workedMinutes + (row.paidBreakMinutes ?? 0))}m
                          </div>
                          {(row.paidBreakMinutes ?? 0) > 0 && (
                            <span className="text-[10px] text-emerald-700 font-medium">
                              +{row.paidBreakMinutes}m brk
                            </span>
                          )}
                        </td>
                        <td className="py-2.5 px-4 text-right font-mono">
                          {(row.unauthorizedAbsenceMinutes ?? 0) > 0 ? (
                            <span className="text-rose-600 font-bold">-{row.unauthorizedAbsenceMinutes}m</span>
                          ) : (row.authorizedPaidAbsenceMinutes ?? 0) > 0 ? (
                            <span className="text-emerald-700 text-[10px] font-semibold">
                              +{row.authorizedPaidAbsenceMinutes}m auth
                            </span>
                          ) : (
                            <span className="text-slate-400">0</span>
                          )}
                        </td>
                        <td className="py-2.5 px-4 text-right font-mono">
                          {row.overtimeMinutes > 0 ? (
                            <span className="text-emerald-600 font-bold">+{row.overtimeMinutes}m</span>
                          ) : (
                            <span className="text-slate-400">0</span>
                          )}
                        </td>
                        <td className="py-2.5 px-4 text-center">
                          <div className="flex items-center justify-center gap-1 flex-wrap">
                            {row.isNightShift && (
                              <span className="px-1.5 py-0.5 rounded text-[10px] font-bold bg-indigo-50 text-indigo-700 border border-indigo-200">
                                Night
                              </span>
                            )}
                            {row.hasManualTimelineOverride && (
                              <span className="px-1.5 py-0.5 rounded text-[10px] font-bold bg-purple-50 text-purple-700 border border-purple-200">
                                Edited
                              </span>
                            )}
                            {row.isWeekend && (
                              <span className="px-1.5 py-0.5 rounded text-[10px] font-medium bg-slate-100 text-slate-600">
                                Rest
                              </span>
                            )}
                            {row.isHoliday && (
                              <span className="px-1.5 py-0.5 rounded text-[10px] font-medium bg-amber-50 text-amber-700 border border-amber-200">
                                Holiday
                              </span>
                            )}
                          </div>
                        </td>
                        <td className="py-2.5 px-4 text-center">
                          {row.hasException ? (
                            <span
                              className={`px-2 py-0.5 rounded-full text-[10px] font-bold ${
                                row.isResolved
                                  ? "bg-emerald-50 text-emerald-700 border border-emerald-200"
                                  : "bg-amber-100 text-amber-800 border border-amber-300"
                              }`}
                            >
                              {row.isResolved ? "Resolved" : row.exceptionType || "Exception"}
                            </span>
                          ) : (
                            <Check className="w-4 h-4 text-emerald-500 mx-auto" />
                          )}
                        </td>
                        <td className="py-2.5 px-4 text-right">
                          <button
                            type="button"
                            onClick={() =>
                              setSelectedException({
                                dailyAttendanceId: row.id,
                                employeeId: row.employeeId,
                                employeeCode: row.employeeCode,
                                employeeName: row.employeeName,
                                departmentName: row.departmentName,
                                date: row.date,
                                firstPunchIn: row.firstPunchIn,
                                lastPunchOut: row.lastPunchOut,
                                recordedPunchIn: row.firstPunchIn,
                                recordedPunchOut: row.lastPunchOut,
                                totalPunches: row.totalPunches,
                                exceptionType: row.exceptionType,
                                isSinglePunchMissing: row.isSinglePunchMissing,
                                isNightShift: row.isNightShift,
                                isResolved: row.isResolved,
                                resolutionNotes: row.resolutionNotes,
                                lateMinutes: row.lateMinutes,
                                earlyLeaveMinutes: row.earlyLeaveMinutes,
                                workedMinutes: row.workedMinutes,
                                paidBreakMinutes: row.paidBreakMinutes,
                                unauthorizedAbsenceMinutes: row.unauthorizedAbsenceMinutes,
                                authorizedPaidAbsenceMinutes: row.authorizedPaidAbsenceMinutes,
                                payableMinutes: row.payableMinutes,
                                hasManualTimelineOverride: row.hasManualTimelineOverride,
                              })
                            }
                            className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg bg-slate-100 hover:bg-blue-50 text-slate-700 hover:text-blue-700 border border-slate-200 hover:border-blue-200 font-semibold text-[11px] transition-colors cursor-pointer"
                          >
                            <Clock className="w-3 h-3" />
                            <span>Timeline</span>
                          </button>
                        </td>
                      </tr>
                    ))
                  )}
                </tbody>
              </table>
            </div>
          </div>

          {/* Daily Pagination Footer */}
          {dailyData && dailyData.totalCount > 0 && (
            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 px-2 text-xs text-slate-500">
              <div>
                Showing{" "}
                <span className="font-semibold text-slate-800">
                  {(dailyPage - 1) * dailyPageSize + 1}
                </span>{" "}
                to{" "}
                <span className="font-semibold text-slate-800">
                  {Math.min(dailyPage * dailyPageSize, dailyData.totalCount)}
                </span>{" "}
                of <span className="font-semibold text-slate-800">{dailyData.totalCount}</span> daily records
              </div>

              <div className="flex items-center gap-3">
                <div className="flex items-center gap-1.5">
                  <span>Rows:</span>
                  <select
                    value={dailyPageSize}
                    onChange={(e) => {
                      setDailyPageSize(Number(e.target.value))
                      setDailyPage(1)
                    }}
                    className="rounded-lg border border-slate-200 px-2 py-1 text-slate-800 font-mono text-xs bg-white"
                  >
                    <option value={25}>25</option>
                    <option value={50}>50</option>
                    <option value={100}>100</option>
                  </select>
                </div>

                <div className="flex items-center gap-1">
                  <button
                    onClick={() => setDailyPage((p) => Math.max(1, p - 1))}
                    disabled={dailyPage <= 1}
                    className="p-1.5 rounded-lg border border-slate-200 bg-white hover:bg-slate-50 disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer"
                  >
                    <ChevronLeft className="w-4 h-4 text-slate-600" />
                  </button>
                  <span className="px-2 font-mono text-slate-700">
                    {dailyPage} / {Math.ceil(dailyData.totalCount / dailyPageSize) || 1}
                  </span>
                  <button
                    onClick={() =>
                      setDailyPage((p) =>
                        p < Math.ceil(dailyData.totalCount / dailyPageSize) ? p + 1 : p
                      )
                    }
                    disabled={dailyPage >= Math.ceil(dailyData.totalCount / dailyPageSize)}
                    className="p-1.5 rounded-lg border border-slate-200 bg-white hover:bg-slate-50 disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer"
                  >
                    <ChevronRight className="w-4 h-4 text-slate-600" />
                  </button>
                </div>
              </div>
            </div>
          )}
        </div>
      )}

      {/* Tab 3: Exceptions Review Queue */}
      {activeTab === "exceptions" && (
        <div className="space-y-4 animate-in fade-in duration-150">
          <div className="p-4 rounded-xl bg-amber-50 border border-amber-200 flex items-start justify-between gap-3">
            <div className="flex items-start gap-3">
              <AlertTriangle className="w-5 h-5 text-amber-600 shrink-0 mt-0.5" />
              <div className="text-xs text-amber-900 space-y-1">
                <p className="font-semibold">
                  Payroll Finalization Safety Gate Active ({monthYear})
                </p>
                <p className="text-amber-700">
                  Monthly payroll runs cannot be locked/approved while unresolved attendance exceptions remain.
                  Review the items below and provide missing check-out times or confirm attendance.
                </p>
              </div>
            </div>
            <div className="text-right shrink-0">
              <span className="text-xs font-mono font-bold px-2.5 py-1 rounded-lg bg-amber-200/80 text-amber-900">
                {exceptions.length} Total in {monthYear}
              </span>
            </div>
          </div>

          {/* Filter & Search Ribbon for Exceptions */}
          <div className="bg-white rounded-2xl border border-slate-100 shadow-xs p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-3 text-xs">
            <div className="flex items-center gap-1.5 overflow-x-auto pb-1 sm:pb-0">
              <button
                type="button"
                onClick={() => {
                  setExceptionFilterType("ALL")
                  setExceptionPage(1)
                }}
                className={`px-3 py-1.5 rounded-lg font-semibold transition-all cursor-pointer ${
                  exceptionFilterType === "ALL"
                    ? "bg-slate-900 text-white shadow-xs"
                    : "bg-slate-100 text-slate-600 hover:bg-slate-200"
                }`}
              >
                All Issues ({exceptionCounts.all})
              </button>
              <button
                type="button"
                onClick={() => {
                  setExceptionFilterType("SINGLE_PUNCH")
                  setExceptionPage(1)
                }}
                className={`px-3 py-1.5 rounded-lg font-semibold transition-all cursor-pointer ${
                  exceptionFilterType === "SINGLE_PUNCH"
                    ? "bg-amber-600 text-white shadow-xs"
                    : "bg-amber-50 text-amber-700 hover:bg-amber-100 border border-amber-200"
                }`}
              >
                Single Punch Only ({exceptionCounts.singlePunch})
              </button>
              <button
                type="button"
                onClick={() => {
                  setExceptionFilterType("MID_SHIFT")
                  setExceptionPage(1)
                }}
                className={`px-3 py-1.5 rounded-lg font-semibold transition-all cursor-pointer ${
                  exceptionFilterType === "MID_SHIFT"
                    ? "bg-rose-600 text-white shadow-xs"
                    : "bg-rose-50 text-rose-700 hover:bg-rose-100 border border-rose-200"
                }`}
              >
                Mid-Shift / Early Leave ({exceptionCounts.midShift})
              </button>
              <button
                type="button"
                onClick={() => {
                  setExceptionFilterType("AMBIGUOUS")
                  setExceptionPage(1)
                }}
                className={`px-3 py-1.5 rounded-lg font-semibold transition-all cursor-pointer ${
                  exceptionFilterType === "AMBIGUOUS"
                    ? "bg-purple-600 text-white shadow-xs"
                    : "bg-purple-50 text-purple-700 hover:bg-purple-100 border border-purple-200"
                }`}
              >
                Ambiguous / Odd ({exceptionCounts.ambiguous})
              </button>
              <button
                type="button"
                onClick={() => {
                  setExceptionFilterType("NIGHT")
                  setExceptionPage(1)
                }}
                className={`px-3 py-1.5 rounded-lg font-semibold transition-all cursor-pointer ${
                  exceptionFilterType === "NIGHT"
                    ? "bg-indigo-600 text-white shadow-xs"
                    : "bg-indigo-50 text-indigo-700 hover:bg-indigo-100 border border-indigo-200"
                }`}
              >
                Unscheduled Nights ({exceptionCounts.night})
              </button>
              <button
                type="button"
                onClick={() => {
                  setExceptionFilterType("OVERTIME")
                  setExceptionPage(1)
                }}
                className={`px-3 py-1.5 rounded-lg font-semibold transition-all cursor-pointer ${
                  exceptionFilterType === "OVERTIME"
                    ? "bg-emerald-600 text-white shadow-xs"
                    : "bg-emerald-50 text-emerald-700 hover:bg-emerald-100 border border-emerald-200"
                }`}
              >
                Extra OT ({exceptionCounts.overtime})
              </button>
            </div>

            <div className="relative min-w-[220px]">
              <Search className="w-3.5 h-3.5 absolute left-3 top-1/2 -translate-y-1/2 text-slate-400" />
              <input
                type="text"
                placeholder="Search employee name or code..."
                value={exceptionSearch}
                onChange={(e) => {
                  setExceptionSearch(e.target.value)
                  setExceptionPage(1)
                }}
                className="w-full pl-8 pr-3 py-1.5 rounded-xl border border-slate-200 text-slate-800 placeholder-slate-400 focus:outline-hidden focus:ring-2 focus:ring-blue-500 text-xs"
              />
            </div>
          </div>

          {/* Exceptions Table */}
          <div className="bg-white rounded-2xl border border-slate-100 shadow-xs overflow-hidden">
            <div className="overflow-x-auto">
              <table className="w-full text-left border-collapse text-xs">
                <thead>
                  <tr className="border-b border-slate-100 bg-slate-50/75 text-slate-600 font-semibold uppercase tracking-wider">
                    <th className="py-3 px-4">Date</th>
                    <th className="py-3 px-4">Employee</th>
                    <th className="py-3 px-4">Recorded Punch</th>
                    <th className="py-3 px-4">Issue Flagged</th>
                    <th className="py-3 px-4 text-right">Action</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {isLoadingExceptions ? (
                    <tr>
                      <td colSpan={5} className="py-12 text-center text-slate-400">
                        <div className="inline-flex items-center gap-2">
                          <div className="w-4 h-4 border-2 border-amber-500 border-t-transparent rounded-full animate-spin" />
                          <span>Loading unresolved exceptions for {monthYear}...</span>
                        </div>
                      </td>
                    </tr>
                  ) : filteredExceptions.length === 0 ? (
                    <tr>
                      <td colSpan={5} className="py-12 text-center text-emerald-600">
                        <CheckCircle2 className="w-8 h-8 mx-auto mb-2 text-emerald-500" />
                        <p className="font-bold text-sm">All Exceptions Resolved!</p>
                        <p className="text-xs text-slate-400 mt-1">
                          No pending punch errors matching your filters for {monthYear}.
                        </p>
                      </td>
                    </tr>
                  ) : (
                    paginatedExceptions.map((ex) => (
                      <tr key={ex.dailyAttendanceId} className="hover:bg-amber-50/30 transition-colors">
                        <td className="py-3 px-4 font-mono font-medium text-slate-800">{ex.date}</td>
                        <td className="py-3 px-4">
                          <div className="font-semibold text-slate-900">{ex.employeeName}</div>
                          <div className="text-[10px] text-slate-400 font-mono">
                            {ex.employeeCode} {ex.departmentName && `· ${ex.departmentName}`}
                          </div>
                        </td>
                        <td className="py-3 px-4 font-mono">
                          {renderPunchDetails(ex)}
                        </td>
                        <td className="py-3 px-4">
                          <span
                            className={`px-2 py-0.5 rounded-full text-[10px] font-bold ${
                              ex.exceptionType === "MID_SHIFT_EXIT_REVIEW" ||
                              ex.exceptionType === "EARLY_LEAVE_REVIEW"
                                ? "bg-rose-100 text-rose-800 border border-rose-200"
                                : ex.exceptionType === "AMBIGUOUS_PUNCH_SEQUENCE" ||
                                  ex.exceptionType === "ODD_PUNCH_SEQUENCE"
                                ? "bg-purple-100 text-purple-800 border border-purple-200"
                                : ex.isSinglePunchMissing ||
                                  ex.exceptionType === "SINGLE_PUNCH_MISSING" ||
                                  ex.exceptionType === "MISSING_CHECKIN" ||
                                  ex.exceptionType === "MISSING_CHECKOUT"
                                ? "bg-amber-100 text-amber-800 border border-amber-200"
                                : ex.exceptionType === "UNSCHEDULED_NIGHT_SHIFT"
                                ? "bg-indigo-100 text-indigo-800 border border-indigo-200"
                                : "bg-emerald-100 text-emerald-800 border border-emerald-200"
                            }`}
                          >
                            {ex.exceptionType === "MID_SHIFT_EXIT_REVIEW"
                              ? "Mid-Shift / Break Review"
                              : ex.exceptionType === "EARLY_LEAVE_REVIEW"
                              ? "Early Leave Review"
                              : ex.exceptionType === "AMBIGUOUS_PUNCH_SEQUENCE"
                              ? "Ambiguous Sequence"
                              : ex.exceptionType === "ODD_PUNCH_SEQUENCE"
                              ? `Odd Punches (${ex.totalPunches ?? 3})`
                              : ex.exceptionType === "UNSCHEDULED_NIGHT_SHIFT"
                              ? "Unscheduled Night Shift"
                              : ex.exceptionType === "MISSING_CHECKIN" || ex.exceptionType === "MISSING_CHECKOUT"
                              ? ex.exceptionType.replace("_", " ")
                              : ex.isSinglePunchMissing || ex.exceptionType === "SINGLE_PUNCH_MISSING"
                              ? "Single Punch Only"
                              : ex.exceptionType || "Review"}
                          </span>
                          {ex.description && (
                            <p className="text-[10px] text-slate-500 mt-1 max-w-[260px] truncate" title={ex.description}>
                              {ex.description}
                            </p>
                          )}
                        </td>
                        <td className="py-3 px-4 text-right">
                          <button
                            onClick={() => setSelectedException(ex)}
                            className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg bg-blue-600 hover:bg-blue-700 text-white font-medium text-xs shadow-xs transition-colors cursor-pointer"
                          >
                            <span>Timeline / Resolve</span>
                          </button>
                        </td>
                      </tr>
                    ))
                  )}
                </tbody>
              </table>
            </div>
          </div>

          {/* Exceptions Pagination */}
          {filteredExceptions.length > 0 && (
            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 px-2 text-xs text-slate-500">
              <div>
                Showing{" "}
                <span className="font-semibold text-slate-800">
                  {(exceptionPage - 1) * exceptionPageSize + 1}
                </span>{" "}
                to{" "}
                <span className="font-semibold text-slate-800">
                  {Math.min(exceptionPage * exceptionPageSize, filteredExceptions.length)}
                </span>{" "}
                of <span className="font-semibold text-slate-800">{filteredExceptions.length}</span> exceptions
              </div>

              <div className="flex items-center gap-3">
                <div className="flex items-center gap-1.5">
                  <span>Rows:</span>
                  <select
                    value={exceptionPageSize}
                    onChange={(e) => {
                      setExceptionPageSize(Number(e.target.value))
                      setExceptionPage(1)
                    }}
                    className="rounded-lg border border-slate-200 px-2 py-1 text-slate-800 font-mono text-xs bg-white"
                  >
                    <option value={25}>25</option>
                    <option value={50}>50</option>
                    <option value={100}>100</option>
                  </select>
                </div>

                <div className="flex items-center gap-1">
                  <button
                    onClick={() => setExceptionPage((p) => Math.max(1, p - 1))}
                    disabled={exceptionPage <= 1}
                    className="p-1.5 rounded-lg border border-slate-200 bg-white hover:bg-slate-50 disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer"
                  >
                    <ChevronLeft className="w-4 h-4 text-slate-600" />
                  </button>
                  <span className="px-2 font-mono text-slate-700">
                    {exceptionPage} / {Math.ceil(filteredExceptions.length / exceptionPageSize) || 1}
                  </span>
                  <button
                    onClick={() =>
                      setExceptionPage((p) =>
                        p < Math.ceil(filteredExceptions.length / exceptionPageSize) ? p + 1 : p
                      )
                    }
                    disabled={exceptionPage >= Math.ceil(filteredExceptions.length / exceptionPageSize)}
                    className="p-1.5 rounded-lg border border-slate-200 bg-white hover:bg-slate-50 disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer"
                  >
                    <ChevronRight className="w-4 h-4 text-slate-600" />
                  </button>
                </div>
              </div>
            </div>
          )}
        </div>
      )}

      {/* Tab 4: Duty Roster & Scheduling */}
      {activeTab === "duty-roster" && (
        <Suspense fallback={<div className="py-10 text-center text-xs text-slate-400">Loading Duty Roster...</div>}>
          <ShiftRosterTab monthYear={monthYear} selectedEmployeeId={selectedEmployeeId} />
        </Suspense>
      )}

      {/* Tab 5: Shift Schedules & Policies */}
      {activeTab === "shifts" && (
        <Suspense fallback={<div className="py-10 text-center text-xs text-slate-400">Loading Shift Schedules...</div>}>
          <ShiftSchedulesTab departments={departments} />
        </Suspense>
      )}

      {/* Tab 6: Attendance Rules & Policies */}
      {activeTab === "rules" && (
        <Suspense fallback={<div className="py-10 text-center text-xs text-slate-400">Loading Attendance Rules...</div>}>
          <AttendanceRulesTab />
        </Suspense>
      )}

      {/* Tab 7: Overtime Approvals Queue */}
      {activeTab === "overtime-approvals" && (
        <Suspense fallback={<div className="py-10 text-center text-xs text-slate-400">Loading Overtime Queue...</div>}>
          <OvertimeApprovalsTab
            currentMonthYear={monthYear}
            employees={masterEmployees}
            selectedEmployeeId={selectedEmployeeId}
          />
        </Suspense>
      )}

      {/* Tab 8: Overtime Policies */}
      {activeTab === "overtime-policies" && (
        <Suspense fallback={<div className="py-10 text-center text-xs text-slate-400">Loading Overtime Policies...</div>}>
          <OvertimePoliciesTab
            departments={departments}
            employees={employees}
          />
        </Suspense>
      )}

      <Suspense fallback={null}>
        {isUploadModalOpen && (
          <BiometricUploadModal
            isOpen={isUploadModalOpen}
            onClose={() => setIsUploadModalOpen(false)}
            onSuccess={() => {
              refetch()
            }}
          />
        )}

        {isDevicesModalOpen && (
          <BiometricDevicesModal
            isOpen={isDevicesModalOpen}
            onClose={() => setIsDevicesModalOpen(false)}
          />
        )}

        {selectedException && (
          <ResolveExceptionModal
            isOpen={Boolean(selectedException)}
            exception={selectedException}
            onClose={() => setSelectedException(null)}
          />
        )}

        {isBulkResolveModalOpen && (
          <BulkResolveModal
            isOpen={isBulkResolveModalOpen}
            onClose={() => setIsBulkResolveModalOpen(false)}
            monthYear={monthYear}
          />
        )}

        {isHolidayModalOpen && (
          <CompanyHolidayModal
            isOpen={isHolidayModalOpen}
            onClose={() => setIsHolidayModalOpen(false)}
            monthYear={monthYear}
          />
        )}

        {isCalendarDrawerOpen && (
          <EmployeeAttendanceCalendarDrawer
            isOpen={isCalendarDrawerOpen}
            onClose={() => {
              setIsCalendarDrawerOpen(false)
              setSelectedCalendarEmployeeId(null)
            }}
            employee={activeCalendarEmployee}
            monthYear={monthYear}
            onViewDailyPunches={(empId) => {
              setSelectedEmployeeId(empId)
              setActiveTab("daily")
              setIsCalendarDrawerOpen(false)
            }}
            onResolveException={(exc) => {
              setSelectedException(exc)
            }}
          />
        )}

        {isOverrideReasonModalOpen && (
          <AttendanceOverrideReasonModal
            isOpen={isOverrideReasonModalOpen}
            onClose={() => setIsOverrideReasonModalOpen(false)}
            onConfirm={handleConfirmOverrideReason}
            dirtyCount={dirtyCount}
            isSubmitting={bulkMutation.isPending}
          />
        )}

        {isAuditModalOpen && (
          <AttendanceAuditHistoryModal
            isOpen={isAuditModalOpen}
            onClose={() => setIsAuditModalOpen(false)}
            summary={selectedAuditSummary}
          />
        )}

        {isForceRecalcModalOpen && (
          <AttendanceForceRecalculateModal
            isOpen={isForceRecalcModalOpen}
            onClose={() => setIsForceRecalcModalOpen(false)}
            onConfirm={handleConfirmForceRecalculate}
            monthYear={monthYear}
            isSubmitting={forceRecalcMutation.isPending}
          />
        )}

        {isRevertModalOpen && (
          <AttendanceRevertBiometricModal
            isOpen={isRevertModalOpen}
            onClose={() => setIsRevertModalOpen(false)}
            onConfirm={handleConfirmRevertBiometric}
            summary={selectedRevertSummary}
            isSubmitting={revertMutation.isPending}
          />
        )}

        {selectedBreakdownSummary && (
          <OvertimeRateBreakdownDrawer
            isOpen={Boolean(selectedBreakdownSummary)}
            onClose={() => setSelectedBreakdownSummary(null)}
            employeeName={selectedBreakdownSummary?.employeeName || ""}
            employeeCode={selectedBreakdownSummary?.employeeCode || ""}
            monthYear={monthYear}
            breakdownJson={selectedBreakdownSummary?.overtimeRateBreakdownJson}
            overtimeMinutes={selectedBreakdownSummary?.overtimeMinutes || 0}
            overtimeHours={selectedBreakdownSummary?.overtimeHours}
            finalPayableAmount={selectedBreakdownSummary?.finalPayableOvertimeAmount}
            onOpenAdjustModal={() => {
              setSelectedAdjustSummary(selectedBreakdownSummary)
              setSelectedBreakdownSummary(null)
            }}
          />
        )}

        {selectedAdjustSummary && (
          <MonthlyOvertimeAdjustmentModal
            isOpen={Boolean(selectedAdjustSummary)}
            onClose={() => setSelectedAdjustSummary(null)}
            employeeId={selectedAdjustSummary.employeeId}
            employeeName={selectedAdjustSummary.employeeName}
            employeeCode={selectedAdjustSummary.employeeCode}
            monthYear={monthYear}
            basicRate={selectedAdjustSummary.basicRate}
            dailyShiftHours={selectedAdjustSummary.dailyShiftHours}
          />
        )}
      </Suspense>
    </div>
  )
}
