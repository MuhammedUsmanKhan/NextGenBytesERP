import { useMemo, useState } from "react"
import {
  X,
  Moon,
  Clock,
  AlertTriangle,
  CheckCircle2,
  Sparkles,
  ArrowRight,
  Building2,
  UserCheck,
  Wand2,
} from "lucide-react"
import type { AttendanceSummaryDto } from "@/types/attendance.types"
import type { DailyAttendanceDto, AttendanceExceptionDto } from "@/types/biometric-attendance.types"
import { useDailyAttendance, useCompanyHolidays } from "../hooks/useBiometricAttendance"
import { useManualDailyAttendance, useReconcileCalendar } from "../hooks/useAttendance"
import { PayType } from "@/types/employee.types"
import dayjs from "dayjs"

interface EmployeeAttendanceCalendarDrawerProps {
  isOpen: boolean
  onClose: () => void
  employee: AttendanceSummaryDto | null
  monthYear: string // "YYYY-MM"
  onViewDailyPunches: (employeeId: string) => void
  onResolveException?: (exception: AttendanceExceptionDto) => void
}

interface CalendarCell {
  isPadding: boolean
  dayNumber: number
  dateKey: string
  dateObj?: Date
  isSunday?: boolean
  isHoliday?: boolean
  holidayTitle?: string
  daily?: DailyAttendanceDto
}

export function EmployeeAttendanceCalendarDrawer({
  isOpen,
  onClose,
  employee,
  monthYear,
  onViewDailyPunches,
  onResolveException,
}: EmployeeAttendanceCalendarDrawerProps) {
  const manualDailyMutation = useManualDailyAttendance()
  const reconcileMutation = useReconcileCalendar()

  const [selectedAbsentCell, setSelectedAbsentCell] = useState<CalendarCell | null>(null)
  const [punchIn, setPunchIn] = useState("08:00")
  const [punchOut, setPunchOut] = useState("17:00")
  const [notes, setNotes] = useState("")

  // Compute start/end dates for the entire month
  const { year, month, daysInMonth, startOffset, startDate, endDate, monthLabel } = useMemo(() => {
    if (!monthYear || !monthYear.includes("-")) {
      const now = new Date()
      return {
        year: now.getFullYear(),
        month: now.getMonth() + 1,
        daysInMonth: 31,
        startOffset: 0,
        startDate: "",
        endDate: "",
        monthLabel: "",
      }
    }
    const [y, m] = monthYear.split("-").map((s) => parseInt(s, 10))
    const totalDays = new Date(y, m, 0).getDate()
    const firstDay = new Date(y, m - 1, 1)
    const offset = (firstDay.getDay() + 6) % 7 // Monday = 0, Sunday = 6
    const sDate = `${y}-${String(m).padStart(2, "0")}-01`
    const eDate = `${y}-${String(m).padStart(2, "0")}-${String(totalDays).padStart(2, "0")}`
    const label = dayjs(firstDay).format("MMMM YYYY")

    return {
      year: y,
      month: m,
      daysInMonth: totalDays,
      startOffset: offset,
      startDate: sDate,
      endDate: eDate,
      monthLabel: label,
    }
  }, [monthYear])

  // Fetch daily attendance records for this specific employee
  const { data: dailyData, isLoading: isLoadingDailies, refetch: refetchDailies } = useDailyAttendance({
    employeeId: employee?.employeeId,
    startDate,
    endDate,
    pageSize: 100,
  })

  // Fetch holidays for the current month
  const { data: holidays = [] } = useCompanyHolidays(monthYear)
  const holidayMap = useMemo(() => {
    const map = new Map<string, string>()
    for (const h of holidays) {
      map.set(h.date, h.title)
    }
    return map
  }, [holidays])

  // Build daily lookup map by dateKey (YYYY-MM-DD)
  const dailyMap = useMemo(() => {
    const map = new Map<string, DailyAttendanceDto>()
    if (dailyData?.items) {
      for (const d of dailyData.items) {
        map.set(d.date, d)
      }
    }
    return map
  }, [dailyData])

  if (!isOpen || !employee) return null

  // Build calendar matrix
  const calendarCells: CalendarCell[] = []
  for (let i = 0; i < startOffset; i++) {
    calendarCells.push({
      isPadding: true,
      dayNumber: 0,
      dateKey: `pad-${i}`,
    })
  }

  for (let day = 1; day <= daysInMonth; day++) {
    const d = new Date(year, month - 1, day)
    const dateKey = `${year}-${String(month).padStart(2, "0")}-${String(day).padStart(2, "0")}`
    const isSunday = d.getDay() === 0
    const isHoliday = holidayMap.has(dateKey)
    const holidayTitle = holidayMap.get(dateKey)
    const daily = dailyMap.get(dateKey)

    calendarCells.push({
      isPadding: false,
      dayNumber: day,
      dateKey,
      dateObj: d,
      isSunday,
      isHoliday,
      holidayTitle,
      daily,
    })
  }

  const handleDayTileClick = (cell: CalendarCell) => {
    if (cell.daily && onResolveException && !cell.daily.isAbsent) {
      const exceptionDto: AttendanceExceptionDto = {
        dailyAttendanceId: cell.daily.id,
        employeeId: employee.employeeId,
        employeeCode: employee.employeeCode,
        employeeName: employee.employeeName,
        departmentName: employee.departmentName,
        date: cell.daily.date,
        firstPunchIn: cell.daily.firstPunchIn,
        lastPunchOut: cell.daily.lastPunchOut,
        recordedPunchIn: cell.daily.firstPunchIn,
        recordedPunchOut: cell.daily.lastPunchOut,
        totalPunches: cell.daily.totalPunches,
        exceptionType: cell.daily.exceptionType,
        isSinglePunchMissing: cell.daily.isSinglePunchMissing,
        isNightShift: cell.daily.isNightShift,
        isResolved: cell.daily.isResolved,
        resolutionNotes: cell.daily.resolutionNotes,
        lateMinutes: cell.daily.lateMinutes,
        earlyLeaveMinutes: cell.daily.earlyLeaveMinutes,
        workedMinutes: cell.daily.workedMinutes,
        paidBreakMinutes: cell.daily.paidBreakMinutes,
        unauthorizedAbsenceMinutes: cell.daily.unauthorizedAbsenceMinutes,
        authorizedPaidAbsenceMinutes: cell.daily.authorizedPaidAbsenceMinutes,
        payableMinutes: cell.daily.payableMinutes,
        hasManualTimelineOverride: cell.daily.hasManualTimelineOverride,
      }
      onResolveException(exceptionDto)
      return
    }

    const isAbsent = cell.daily?.isAbsent || (!cell.daily && !cell.isHoliday && !cell.isSunday)
    if (isAbsent) {
      setSelectedAbsentCell(cell)
      setPunchIn("08:00")
      setPunchOut("17:00")
      setNotes("")
    }
  }

  const handleConfirmMarkPresent = () => {
    if (!selectedAbsentCell) return

    manualDailyMutation.mutate(
      {
        employeeId: employee.employeeId,
        date: selectedAbsentCell.dateKey,
        firstPunchIn: punchIn,
        lastPunchOut: punchOut,
        resolutionNotes: notes.trim() || "Manual daily attendance correction by HR",
      },
      {
        onSuccess: () => {
          setSelectedAbsentCell(null)
          refetchDailies()
        },
      }
    )
  }

  const currentCalendarPresentCount = useMemo(() => {
    let count = 0
    if (dailyData?.items) {
      for (const d of dailyData.items) {
        if (d.workedMinutes > 0 || (d.isResolved && d.isBaseWageApproved) || (!d.isAbsent && d.totalPunches > 0)) {
          count++
        }
      }
    }
    return count
  }, [dailyData])

  const targetWorkingDays = useMemo(() => {
    if (!employee) return 0
    const validDays = calendarCells.filter((c: CalendarCell) => !c.isPadding)
    const sundays = validDays.filter((c: CalendarCell) => c.isSunday).length
    const companyHols = validDays.filter((c: CalendarCell) => c.isHoliday && !c.isSunday).length
    const scheduledWorkdays = daysInMonth - sundays - companyHols

    if (employee.payType === PayType.Monthly && employee.absentDays > 0) {
      if (employee.daysPresent + employee.absentDays > scheduledWorkdays) {
        return Math.max(0, scheduledWorkdays - employee.absentDays)
      }
    }
    return employee.daysPresent
  }, [employee, calendarCells, daysInMonth])

  const payableDays = useMemo(() => {
    if (!employee) return 0
    if (employee.payType === PayType.DailyWage) {
      return currentCalendarPresentCount
    }
    return Math.max(0, daysInMonth - employee.absentDays)
  }, [employee, daysInMonth, currentCalendarPresentCount])

  const handleReconcileCalendar = () => {
    if (!employee) return
    reconcileMutation.mutate(
      {
        employeeId: employee.employeeId,
        monthYear,
        notes: `Reconciled calendar working days to match monthly override (${targetWorkingDays} Present)`,
      },
      {
        onSuccess: () => {
          refetchDailies()
        },
      }
    )
  }

  const isOverridden = Boolean(
    employee?.isManualOverride ||
    (employee?.overriddenFields && employee.overriddenFields.length > 0)
  )

  return (
    <div className="fixed inset-0 z-50 overflow-hidden bg-slate-900/60 backdrop-blur-sm animate-in fade-in duration-200">
      <div className="absolute inset-y-0 right-0 flex max-w-full pl-10">
        <div className="w-screen max-w-3xl transform bg-white shadow-2xl border-l border-slate-200 flex flex-col h-full animate-in slide-in-from-right duration-300">
          {/* Drawer Header */}
          <div className="border-b border-slate-200 px-6 py-5 bg-slate-50">
            <div className="flex items-start justify-between">
              <div className="space-y-1">
                <div className="flex items-center gap-2">
                  <span className="inline-flex items-center px-2 py-0.5 rounded text-xs font-mono font-bold bg-slate-200 text-slate-800">
                    {employee.employeeCode}
                  </span>
                  <span className="inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-semibold bg-sky-100 text-sky-800 border border-sky-200">
                    {monthLabel}
                  </span>
                  <span className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-bold bg-emerald-50 text-emerald-800 border border-emerald-200 font-mono">
                    <Sparkles className="w-3 h-3 text-emerald-600" />
                    {payableDays} Paid / {daysInMonth} Days
                  </span>
                </div>
                <h2 className="text-xl font-black text-slate-900">{employee.employeeName}</h2>
                <div className="flex items-center gap-3 text-xs text-slate-600">
                  <span className="flex items-center gap-1">
                    <Building2 className="h-3.5 w-3.5 text-slate-400" />
                    {employee.departmentName || "General Dept"}
                  </span>
                  <span>•</span>
                  <span>{employee.category}</span>
                </div>
              </div>

              <div className="flex items-center gap-2">
                <button
                  type="button"
                  onClick={() => onViewDailyPunches(employee.employeeId)}
                  className="flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-xs font-semibold text-slate-700 bg-white border border-slate-300 hover:bg-slate-100 transition shadow-sm"
                >
                  Daily Punch Log <ArrowRight className="h-3.5 w-3.5" />
                </button>
                <button
                  type="button"
                  onClick={onClose}
                  className="p-1.5 rounded-lg text-slate-400 hover:text-slate-600 hover:bg-slate-200 transition"
                >
                  <X className="h-5 w-5" />
                </button>
              </div>
            </div>

            {/* Quick Metrics Bar (Unified 7-Col Clean Theme) */}
            <div className="grid grid-cols-7 gap-2 mt-4">
              <div className="bg-emerald-50 border border-emerald-200 rounded-xl p-2.5 text-center">
                <span className="text-[10px] font-bold uppercase tracking-wider text-emerald-800 block">
                  Present
                </span>
                <span className="text-lg font-black text-emerald-950 font-mono">
                  {employee.daysPresent}
                </span>
              </div>
              <div className="bg-rose-50 border border-rose-200 rounded-xl p-2.5 text-center">
                <span className="text-[10px] font-bold uppercase tracking-wider text-rose-800 block">
                  Absent
                </span>
                <span className="text-lg font-black text-rose-950 font-mono">
                  {employee.absentDays}
                </span>
              </div>
              <div className="bg-slate-100 border border-slate-200 rounded-xl p-2.5 text-center">
                <span className="text-[10px] font-bold uppercase tracking-wider text-slate-700 block">
                  Weekly Off
                </span>
                <span className="text-lg font-black text-slate-900 font-mono">
                  {calendarCells.filter((c: CalendarCell) => !c.isPadding && c.isSunday).length}
                </span>
              </div>
              <div className="bg-sky-50 border border-sky-200 rounded-xl p-2.5 text-center">
                <span className="text-[10px] font-bold uppercase tracking-wider text-sky-800 block flex items-center justify-center gap-1">
                  <Sparkles className="h-3 w-3" /> Holidays
                </span>
                <span className="text-lg font-black text-sky-950 font-mono">
                  {calendarCells.filter((c: CalendarCell) => !c.isPadding && c.isHoliday && !c.isSunday).length}
                </span>
              </div>
              <div className="bg-indigo-50 border border-indigo-200 rounded-xl p-2.5 text-center">
                <span className="text-[10px] font-bold uppercase tracking-wider text-indigo-800 block flex items-center justify-center gap-1">
                  <Moon className="h-3 w-3" /> Nights
                </span>
                <span className="text-lg font-black text-indigo-950 font-mono">
                  {employee.category === "Office Staff" ? "—" : employee.nightShiftsCount}
                </span>
              </div>
              <div className="bg-amber-50 border border-amber-200 rounded-xl p-2.5 text-center">
                <span className="text-[10px] font-bold uppercase tracking-wider text-amber-800 block flex items-center justify-center gap-1">
                  <Clock className="h-3 w-3" /> Late Mins
                </span>
                <span className="text-lg font-black text-amber-950 font-mono">
                  {employee.lateMinutes}m
                </span>
              </div>
              <div className="bg-orange-50 border border-orange-200 rounded-xl p-2.5 text-center">
                <span className="text-[10px] font-bold uppercase tracking-wider text-orange-800 block flex items-center justify-center gap-1">
                  <AlertTriangle className="h-3 w-3" /> Exceptions
                </span>
                <span className="text-lg font-black text-orange-950 font-mono">
                  {employee.pendingExceptionsCount}
                </span>
              </div>
            </div>

            {/* Override Transparency Banner & Reconcile Action */}
            {isOverridden && (
              currentCalendarPresentCount !== targetWorkingDays ? (
                <div className="mt-4 p-3.5 rounded-xl border border-amber-200 bg-amber-50/90 flex flex-col sm:flex-row sm:items-center justify-between gap-3 shadow-xs animate-in fade-in duration-200">
                  <div className="flex items-start gap-2.5">
                    <div className="p-1.5 rounded-lg bg-amber-100 text-amber-700 shrink-0 mt-0.5">
                      <Sparkles className="w-4 h-4" />
                    </div>
                    <div>
                      <div className="flex items-center gap-2">
                        <span className="text-xs font-bold text-amber-950">
                          Monthly Payroll Override Active
                        </span>
                        <span className="text-[10px] font-bold px-2 py-0.5 rounded-full bg-amber-200 text-amber-900 font-mono">
                          {targetWorkingDays} Present • {employee.absentDays} Absent
                        </span>
                      </div>
                      <p className="text-[11px] text-amber-800 leading-relaxed mt-0.5">
                        Payroll is calculated using {payableDays} Paid Days ({targetWorkingDays} physical workdays). The calendar grid below currently reflects {currentCalendarPresentCount} days.
                      </p>
                    </div>
                  </div>

                  <button
                    type="button"
                    onClick={handleReconcileCalendar}
                    disabled={reconcileMutation.isPending}
                    className="px-3 py-1.5 rounded-lg text-xs font-bold text-white bg-amber-600 hover:bg-amber-700 shadow-xs flex items-center justify-center gap-1.5 cursor-pointer shrink-0 transition-colors disabled:opacity-50"
                    title="Populate or adjust scheduled working days on the calendar to match the monthly override"
                  >
                    <Wand2 className="w-3.5 h-3.5" />
                    <span>
                      {reconcileMutation.isPending
                        ? "Adjusting..."
                        : currentCalendarPresentCount < targetWorkingDays
                        ? `Populate ${targetWorkingDays} Working Days`
                        : `Adjust Calendar to ${targetWorkingDays} Days`}
                    </span>
                  </button>
                </div>
              ) : (
                <div className="mt-4 p-2.5 rounded-xl border border-emerald-200 bg-emerald-50/90 flex items-center justify-between gap-2 text-xs text-emerald-950 animate-in fade-in duration-200">
                  <div className="flex items-center gap-2">
                    <CheckCircle2 className="w-4 h-4 text-emerald-600 shrink-0" />
                    <span>
                      <strong>Calendar Reconciled:</strong> Daily calendar records match the monthly payroll override ({targetWorkingDays} Present days, {payableDays} Total Paid Days).
                    </span>
                  </div>
                  <span className="text-[10px] font-bold px-2 py-0.5 rounded-full bg-emerald-200 text-emerald-800 font-mono shrink-0">
                    {currentCalendarPresentCount} Days Present
                  </span>
                </div>
              )
            )}
          </div>

          {/* Drawer Body: Calendar Grid */}
          <div className="flex-1 overflow-y-auto p-6 space-y-4">
            {isLoadingDailies ? (
              <div className="py-24 text-center text-slate-500 flex items-center justify-center gap-2">
                <div className="h-5 w-5 border-2 border-slate-400 border-t-transparent rounded-full animate-spin" />
                Loading calendar days...
              </div>
            ) : (
              <div>
                {/* Weekday Labels Header (Mon -> Sun) */}
                <div className="grid grid-cols-7 gap-1.5 text-center mb-1.5">
                  {["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"].map((dayName, idx) => (
                    <div
                      key={dayName}
                      className={`text-xs font-black uppercase tracking-wider py-1.5 rounded-lg ${
                        idx === 6 ? "bg-rose-100 text-rose-800" : "bg-slate-100 text-slate-700"
                      }`}
                    >
                      {dayName}
                    </div>
                  ))}
                </div>

                {/* Day Grid (7 Columns) */}
                <div className="grid grid-cols-7 gap-1.5">
                  {calendarCells.map((cell) => {
                    if (cell.isPadding) {
                      return (
                        <div
                          key={cell.dateKey}
                          className="min-h-[96px] rounded-xl border border-dashed border-slate-100 bg-slate-50/40 opacity-40"
                        />
                      )
                    }

                    const daily = cell.daily
                    const isSunday = cell.isSunday
                    const isHoliday = cell.isHoliday
                    const hasException = daily?.hasException && !daily.isResolved
                    const isNight = daily?.isNightShift
                    const isPresent = Boolean(
                      daily && (daily.workedMinutes > 0 || (daily.isResolved && daily.isBaseWageApproved))
                    )
                    const isAbsent = Boolean(
                      (daily && daily.isAbsent && !daily.isExcusedPostNightRest) ||
                      (!daily && !isHoliday && !isSunday)
                    )
                    const isManual = daily?.source === "MANUAL"

                    let cardClasses = "border-slate-200 bg-white hover:border-slate-300"
                    let statusBadge = null

                    if (isHoliday) {
                      cardClasses = "border-sky-300 bg-sky-50/90 text-sky-950 shadow-sm"
                      statusBadge = (
                        <span className="inline-flex items-center gap-0.5 rounded px-1.5 py-0.5 text-[9px] font-bold bg-sky-200 text-sky-900" title={cell.holidayTitle}>
                          🎉 {cell.holidayTitle?.slice(0, 10)}
                        </span>
                      )
                    } else if (isSunday && !daily) {
                      cardClasses = "border-slate-200 bg-slate-50 text-slate-500 opacity-80"
                      statusBadge = (
                        <span className="inline-flex items-center rounded px-1.5 py-0.5 text-[9px] font-semibold bg-slate-200 text-slate-700">
                          Weekly Off
                        </span>
                      )
                    } else if (hasException) {
                      cardClasses = "border-amber-400 bg-amber-50/95 text-amber-950 shadow-sm ring-1 ring-amber-400 cursor-pointer"
                      statusBadge = (
                        <span className="inline-flex items-center gap-0.5 rounded px-1.5 py-0.5 text-[9px] font-bold bg-amber-200 text-amber-900">
                          <AlertTriangle className="h-2.5 w-2.5 text-amber-700" /> Exception
                        </span>
                      )
                    } else if (isNight && isPresent) {
                      cardClasses = "border-indigo-300 bg-indigo-50/90 text-indigo-950 shadow-sm"
                      statusBadge = (
                        <span className="inline-flex items-center gap-0.5 rounded px-1.5 py-0.5 text-[9px] font-bold bg-indigo-200 text-indigo-900">
                          <Moon className="h-2.5 w-2.5" /> Night
                        </span>
                      )
                    } else if (isPresent) {
                      cardClasses = "border-emerald-300 bg-emerald-50/90 text-emerald-950 shadow-sm"
                      statusBadge = (
                        <span className="inline-flex items-center gap-0.5 rounded px-1.5 py-0.5 text-[9px] font-bold bg-emerald-200 text-emerald-900">
                          <CheckCircle2 className="h-2.5 w-2.5" /> Present
                        </span>
                      )
                    } else if (isAbsent) {
                      cardClasses = "border-rose-300 bg-rose-50/90 text-rose-950 shadow-sm cursor-pointer hover:border-emerald-400 hover:ring-2 hover:ring-emerald-200"
                      statusBadge = (
                        <span className="inline-flex items-center rounded px-1.5 py-0.5 text-[9px] font-bold bg-rose-200 text-rose-900">
                          Absent
                        </span>
                      )
                    }

                    return (
                      <div
                        key={cell.dateKey}
                        onClick={() => handleDayTileClick(cell)}
                        className={`min-h-[96px] rounded-xl border p-2 flex flex-col justify-between transition relative ${cardClasses}`}
                        title={isAbsent ? "Click to Mark as Present (Manual Daily Correction)" : undefined}
                      >
                        {/* Day Number Header */}
                        <div className="flex items-center justify-between">
                          <div className="flex items-center gap-1">
                            <span
                              className={`text-xs font-black ${
                                isSunday ? "text-rose-600" : "text-slate-800"
                              }`}
                            >
                              {cell.dayNumber}
                            </span>
                            {isManual && (
                              <span className="px-1 py-0.2 rounded text-[8px] font-bold bg-purple-100 text-purple-700 border border-purple-200" title="Manually recorded by HR">
                                HR
                              </span>
                            )}
                          </div>
                          {statusBadge}
                        </div>

                        {/* Punch In / Out or Special Details */}
                        <div className="mt-1 space-y-0.5 text-[10px]">
                          {daily ? (
                            <>
                              <div className="font-mono font-medium text-slate-700 flex items-center justify-between">
                                <span className="text-slate-500">In:</span>
                                <span>{daily.firstPunchIn?.slice(0, 5) || "--:--"}</span>
                              </div>
                              <div className="font-mono font-medium text-slate-700 flex items-center justify-between">
                                <span className="text-slate-500">Out:</span>
                                <span>{daily.lastPunchOut?.slice(0, 5) || "--:--"}</span>
                              </div>
                              {daily.lateMinutes > 0 && (
                                <div className="text-[9px] font-semibold text-amber-700 flex items-center justify-between">
                                  <span>Late:</span>
                                  <span>{daily.lateMinutes}m</span>
                                </div>
                              )}
                              {(daily.unauthorizedAbsenceMinutes ?? 0) > 0 && (
                                <div className="text-[9px] font-semibold text-rose-700 flex items-center justify-between">
                                  <span>Unauth:</span>
                                  <span>-{daily.unauthorizedAbsenceMinutes}m</span>
                                </div>
                              )}
                              {hasException && (
                                <div className="pt-1 text-[9px] font-bold text-amber-800 flex items-center gap-1 justify-end underline">
                                  Resolve ➔
                                </div>
                              )}
                            </>
                          ) : isHoliday ? (
                            <div className="text-[9px] text-sky-800 font-medium italic mt-2 text-center">
                              Salary Exempt
                            </div>
                          ) : isSunday ? (
                            <div className="text-[9px] text-slate-400 font-medium text-center mt-2">
                              Rest Day
                            </div>
                          ) : (
                            <div className="text-[9px] text-rose-700 font-bold text-center mt-2">
                              0 Punches
                              <span className="block text-[8px] font-normal text-slate-500 hover:text-emerald-700">
                                Click to Mark Present
                              </span>
                            </div>
                          )}
                        </div>
                      </div>
                    )
                  })}
                </div>
              </div>
            )}

            {/* Legend & Help Banner */}
            <div className="rounded-xl border border-slate-200 bg-slate-50 p-4 space-y-2">
              <span className="text-xs font-bold uppercase tracking-wider text-slate-700 block">
                Calendar Legend & Quick Guide
              </span>
              <div className="grid grid-cols-2 sm:grid-cols-3 gap-2 text-xs">
                <div className="flex items-center gap-2">
                  <span className="h-3 w-3 rounded-full bg-emerald-500 shrink-0" />
                  <span className="text-slate-700">Present (Day Shift)</span>
                </div>
                <div className="flex items-center gap-2">
                  <span className="h-3 w-3 rounded-full bg-indigo-600 shrink-0" />
                  <span className="text-slate-700">Present (Night Shift 🌙)</span>
                </div>
                <div className="flex items-center gap-2">
                  <span className="h-3 w-3 rounded-full bg-rose-500 shrink-0" />
                  <span className="text-slate-700">Absent (Click to Mark Present)</span>
                </div>
                <div className="flex items-center gap-2">
                  <span className="h-3 w-3 rounded-full bg-sky-500 shrink-0" />
                  <span className="text-slate-700">Company Holiday 🎉</span>
                </div>
                <div className="flex items-center gap-2">
                  <span className="h-3 w-3 rounded-full bg-amber-500 shrink-0" />
                  <span className="text-slate-700">Exception ⚠️ (Click to resolve)</span>
                </div>
                <div className="flex items-center gap-2">
                  <span className="h-3 w-3 rounded-full bg-slate-300 shrink-0" />
                  <span className="text-slate-700">Weekly Off / Sunday</span>
                </div>
              </div>
            </div>
          </div>

          {/* Drawer Footer */}
          <div className="border-t border-slate-200 px-6 py-4 bg-slate-50 flex items-center justify-between">
            <span className="text-xs text-slate-500">
              Employee ID: <code className="font-mono text-slate-700">{employee.employeeId}</code>
            </span>
            <button
              type="button"
              onClick={onClose}
              className="rounded-lg bg-slate-900 px-5 py-2 text-xs font-semibold text-white shadow-sm hover:bg-slate-800 transition"
            >
              Close
            </button>
          </div>
        </div>
      </div>

      {/* Mark As Present Quick Modal */}
      {selectedAbsentCell && (
        <div className="fixed inset-0 z-60 overflow-y-auto bg-slate-900/60 backdrop-blur-sm flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl shadow-2xl max-w-md w-full border border-slate-200 overflow-hidden animate-in fade-in zoom-in-95 duration-200">
            <div className="bg-emerald-600 px-6 py-4 flex items-center justify-between text-white">
              <div className="flex items-center gap-2">
                <UserCheck className="h-5 w-5" />
                <h3 className="text-base font-bold">Mark as Present (Manual Correction)</h3>
              </div>
              <button
                type="button"
                onClick={() => setSelectedAbsentCell(null)}
                className="text-white/80 hover:text-white rounded-lg p-1 transition"
              >
                <X className="h-5 w-5" />
              </button>
            </div>

            <div className="p-6 space-y-4">
              <div className="rounded-xl bg-emerald-50 border border-emerald-200 p-3.5 text-xs text-emerald-900">
                <p>
                  Marking <span className="font-bold">{employee.employeeName}</span> as Present on{" "}
                  <span className="font-bold">{selectedAbsentCell.dateKey}</span>.
                </p>
                <p className="mt-1 text-[11px] text-emerald-700">
                  This creates a manual daily record with <code className="font-mono">Source=MANUAL</code> that will never be overwritten by future biometric imports.
                </p>
              </div>

              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-bold text-slate-700 uppercase tracking-wider mb-1">
                    Punch In
                  </label>
                  <input
                    type="time"
                    value={punchIn}
                    onChange={(e) => setPunchIn(e.target.value)}
                    className="w-full text-sm rounded-xl border border-slate-300 p-2.5 focus:outline-none focus:border-emerald-500 focus:ring-2 focus:ring-emerald-100"
                  />
                </div>
                <div>
                  <label className="block text-xs font-bold text-slate-700 uppercase tracking-wider mb-1">
                    Punch Out
                  </label>
                  <input
                    type="time"
                    value={punchOut}
                    onChange={(e) => setPunchOut(e.target.value)}
                    className="w-full text-sm rounded-xl border border-slate-300 p-2.5 focus:outline-none focus:border-emerald-500 focus:ring-2 focus:ring-emerald-100"
                  />
                </div>
              </div>

              <div>
                <label className="block text-xs font-bold text-slate-700 uppercase tracking-wider mb-1">
                  HR Note / Reason
                </label>
                <textarea
                  value={notes}
                  onChange={(e) => setNotes(e.target.value)}
                  placeholder="e.g. Employee forgot card, attendance verified by department supervisor..."
                  rows={2}
                  className="w-full text-sm rounded-xl border border-slate-300 p-2.5 focus:outline-none focus:border-emerald-500 focus:ring-2 focus:ring-emerald-100"
                />
              </div>
            </div>

            <div className="px-6 py-4 bg-slate-50 border-t border-slate-200 flex items-center justify-end gap-2.5">
              <button
                type="button"
                onClick={() => setSelectedAbsentCell(null)}
                className="px-4 py-2 text-xs font-semibold text-slate-600 hover:bg-slate-200 rounded-xl transition"
              >
                Cancel
              </button>
              <button
                type="button"
                onClick={handleConfirmMarkPresent}
                disabled={manualDailyMutation.isPending}
                className="px-5 py-2 text-xs font-bold text-white bg-emerald-600 hover:bg-emerald-700 disabled:opacity-50 rounded-xl shadow-md transition flex items-center gap-1.5"
              >
                {manualDailyMutation.isPending ? "Marking..." : "Confirm & Mark Present"}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
