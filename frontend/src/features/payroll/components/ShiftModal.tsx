import { useState, useEffect } from "react"
import { X, Clock, Moon, CheckCircle2, Zap } from "lucide-react"
import { useCreateShift, useUpdateShift } from "../hooks/useShifts"
import {
  GraceDeductionMode,
  type DayBreakScheduleItem,
  type ShiftDefinitionDto,
  type CreateShiftDefinitionRequest,
  type UpdateShiftDefinitionRequest,
} from "@/types/biometric-attendance.types"
import { WeekdayBreakScheduleEditor } from "./WeekdayBreakScheduleEditor"

interface Props {
  isOpen: boolean
  onClose: () => void
  shift?: ShiftDefinitionDto | null
  departments: { id: string; name: string }[]
}

export default function ShiftModal({ isOpen, onClose, shift, departments }: Props) {
  const [name, setName] = useState("")
  const [departmentId, setDepartmentId] = useState("")
  const [shiftStart, setShiftStart] = useState("08:00")
  const [shiftEnd, setShiftEnd] = useState("18:00")
  const [graceLateMinutes, setGraceLateMinutes] = useState(10)
  const [graceMode, setGraceMode] = useState<GraceDeductionMode>(GraceDeductionMode.DeductAllFromStart)
  const [maxOvertimeHours, setMaxOvertimeHours] = useState(6)
  const [breakStart, setBreakStart] = useState("")
  const [breakEnd, setBreakEnd] = useState("")
  const [isBreakPaid, setIsBreakPaid] = useState(true)
  const [breakByDay, setBreakByDay] = useState<DayBreakScheduleItem[]>([])
  const [isActive, setIsActive] = useState(true)

  const createMutation = useCreateShift()
  const updateMutation = useUpdateShift()

  useEffect(() => {
    if (shift) {
      setName(shift.name)
      setDepartmentId(shift.departmentId || "")
      setShiftStart(shift.shiftStart ? shift.shiftStart.substring(0, 5) : "08:00")
      setShiftEnd(shift.shiftEnd ? shift.shiftEnd.substring(0, 5) : "18:00")
      setGraceLateMinutes(shift.graceLateMinutes ?? 10)
      setGraceMode(shift.graceMode ?? GraceDeductionMode.DeductAllFromStart)
      setMaxOvertimeHours(shift.maxOvertimeMarginMinutes ? Math.round(shift.maxOvertimeMarginMinutes / 60) : 6)
      setBreakStart(shift.breakStart ? shift.breakStart.substring(0, 5) : "")
      setBreakEnd(shift.breakEnd ? shift.breakEnd.substring(0, 5) : "")
      setIsBreakPaid(shift.isBreakPaid ?? true)
      setBreakByDay(shift.breakByDay ?? [])
      setIsActive(shift.isActive ?? true)
    } else {
      setName("")
      setDepartmentId("")
      setShiftStart("08:00")
      setShiftEnd("18:00")
      setGraceLateMinutes(10)
      setGraceMode(GraceDeductionMode.DeductAllFromStart)
      setMaxOvertimeHours(6)
      setBreakStart("")
      setBreakEnd("")
      setIsBreakPaid(true)
      setBreakByDay([])
      setIsActive(true)
    }
  }, [shift, isOpen])

  if (!isOpen) return null

  // Automatically calculate shift duration and detect if it crosses midnight
  const calculateShiftTiming = (start: string, end: string) => {
    const [sH, sM] = start.split(":").map(Number)
    const [eH, eM] = end.split(":").map(Number)
    const startM = (sH || 0) * 60 + (sM || 0)
    let endM = (eH || 0) * 60 + (eM || 0)
    const isOvernight = endM <= startM
    if (isOvernight) {
      endM += 24 * 60
    }
    const durationMinutes = endM - startM
    return {
      durationMinutes,
      durationHours: (durationMinutes / 60).toFixed(1),
      isOvernight,
    }
  }

  const { durationMinutes, durationHours, isOvernight } = calculateShiftTiming(shiftStart, shiftEnd)

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault()

    const formattedStart = `${shiftStart}:00`
    const formattedEnd = `${shiftEnd}:00`
    const maxOvertimeMarginMinutes = Math.max(60, Number(maxOvertimeHours) * 60)

    const formattedBreakStart = breakStart ? (breakStart.length === 5 ? `${breakStart}:00` : breakStart) : null
    const formattedBreakEnd = breakEnd ? (breakEnd.length === 5 ? `${breakEnd}:00` : breakEnd) : null
    const hasBreakOverride = Boolean(formattedBreakStart && formattedBreakEnd && !isOvernight)

    if (shift) {
      const updateData: UpdateShiftDefinitionRequest = {
        name: name.trim(),
        departmentId: departmentId || null,
        shiftStart: formattedStart,
        shiftEnd: formattedEnd,
        shiftDurationMinutes: durationMinutes,
        graceLateMinutes: Number(graceLateMinutes) || 0,
        graceMode,
        isOvernightShift: isOvernight,
        breakStart: hasBreakOverride ? formattedBreakStart : null,
        breakEnd: hasBreakOverride ? formattedBreakEnd : null,
        isBreakPaid: hasBreakOverride ? isBreakPaid : null,
        breakByDay: !isOvernight ? breakByDay : [],
        nightShiftStart: isOvernight ? formattedStart : "18:00:00",
        nightShiftEnd: isOvernight ? formattedEnd : "06:00:00",
        earlyArrivalMarginMinutes: 120,
        lateArrivalMarginMinutes: 120,
        earlyDepartureMarginMinutes: 120,
        maxOvertimeMarginMinutes,
        isActive,
      }

      updateMutation.mutate(
        { id: shift.id, data: updateData },
        {
          onSuccess: () => onClose(),
        }
      )
    } else {
      const createData: CreateShiftDefinitionRequest = {
        name: name.trim(),
        departmentId: departmentId || null,
        shiftStart: formattedStart,
        shiftEnd: formattedEnd,
        shiftDurationMinutes: durationMinutes,
        graceLateMinutes: Number(graceLateMinutes) || 0,
        graceMode,
        isOvernightShift: isOvernight,
        breakStart: hasBreakOverride ? formattedBreakStart : null,
        breakEnd: hasBreakOverride ? formattedBreakEnd : null,
        isBreakPaid: hasBreakOverride ? isBreakPaid : null,
        breakByDay: !isOvernight ? breakByDay : [],
        nightShiftStart: isOvernight ? formattedStart : "18:00:00",
        nightShiftEnd: isOvernight ? formattedEnd : "06:00:00",
        earlyArrivalMarginMinutes: 120,
        lateArrivalMarginMinutes: 120,
        earlyDepartureMarginMinutes: 120,
        maxOvertimeMarginMinutes,
      }

      createMutation.mutate(createData, {
        onSuccess: () => onClose(),
      })
    }
  }

  const isSaving = createMutation.isPending || updateMutation.isPending

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center p-2 sm:p-4 bg-slate-900/40 backdrop-blur-xs">
      <div className="bg-white rounded-2xl shadow-2xl border border-slate-100 w-full max-w-xl max-h-[calc(100dvh-1rem)] sm:max-h-[90dvh] overflow-hidden flex flex-col animate-in fade-in zoom-in-95 duration-150">
        {/* Header */}
        <div className="flex items-start sm:items-center justify-between gap-3 px-4 sm:px-6 py-3.5 sm:py-4 border-b border-slate-100 shrink-0">
          <div className="flex items-center gap-2.5 min-w-0">
            <div className="w-9 h-9 rounded-xl bg-blue-50 flex items-center justify-center text-blue-600 shrink-0">
              <Clock className="w-5 h-5" />
            </div>
            <div className="min-w-0">
              <h3 className="text-base font-bold text-slate-900 font-display">
                {shift ? "Edit Work Schedule & Shift Timing" : "Add New Work Schedule"}
              </h3>
              <p className="text-xs text-slate-500">
                Configure shift hours, grace late arrival windows, and max overtime limits.
              </p>
            </div>
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close modal"
            className="p-1.5 rounded-lg text-slate-400 hover:text-slate-600 hover:bg-slate-100 transition-colors cursor-pointer shrink-0"
          >
            <X className="w-5 h-5" />
          </button>
        </div>

        {/* Form Body */}
        <form onSubmit={handleSubmit} className="flex flex-col flex-1 min-h-0">
          <div className="p-4 sm:p-6 space-y-4 overflow-y-auto flex-1 min-h-0">
          {/* Shift Name & Department */}
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div>
              <label className="block text-xs font-medium text-slate-700 mb-1">
                Shift Name <span className="text-rose-500">*</span>
              </label>
              <input
                type="text"
                required
                placeholder="e.g. Factory Day Shift (10h)"
                value={name}
                onChange={(e) => setName(e.target.value)}
                className="w-full text-sm rounded-lg border border-slate-200 px-3 py-2 text-slate-800 placeholder-slate-400 focus:outline-hidden focus:ring-2 focus:ring-blue-500"
              />
            </div>

            <div>
              <label className="block text-xs font-medium text-slate-700 mb-1">
                Linked Department <span className="text-slate-400 font-normal">(Optional default)</span>
              </label>
              <select
                value={departmentId}
                onChange={(e) => setDepartmentId(e.target.value)}
                className="w-full text-sm rounded-lg border border-slate-200 px-3 py-2 text-slate-800 focus:outline-hidden focus:ring-2 focus:ring-blue-500"
              >
                <option value="">Company-Wide / No Department Link</option>
                {departments.map((d) => (
                  <option key={d.id} value={d.id}>
                    {d.name}
                  </option>
                ))}
              </select>
            </div>
          </div>

          {/* Timings */}
          <div className="p-3.5 bg-slate-50/70 rounded-xl border border-slate-200/60 space-y-3">
            <div className="text-xs font-semibold text-slate-700 flex flex-wrap items-center justify-between gap-2">
              <span>Shift Timing & Working Hours</span>
              <div className="flex flex-wrap items-center gap-2">
                <span className="text-blue-600 font-mono font-bold">
                  {durationHours} Hours ({durationMinutes} mins)
                </span>
                {isOvernight && (
                  <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-[11px] font-semibold bg-indigo-50 text-indigo-700 border border-indigo-100">
                    <Moon className="w-3 h-3 text-indigo-600" />
                    Overnight (Crosses Midnight)
                  </span>
                )}
              </div>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <label className="block text-[11px] font-medium text-slate-600 mb-1">
                  Start Time (Check-In)
                </label>
                <input
                  type="time"
                  required
                  value={shiftStart}
                  onChange={(e) => setShiftStart(e.target.value)}
                  className="w-full text-sm rounded-lg border border-slate-200 px-3 py-1.5 text-slate-800 font-mono bg-white focus:outline-hidden focus:ring-2 focus:ring-blue-500"
                />
              </div>

              <div>
                <label className="block text-[11px] font-medium text-slate-600 mb-1">
                  End Time (Check-Out)
                </label>
                <input
                  type="time"
                  required
                  value={shiftEnd}
                  onChange={(e) => setShiftEnd(e.target.value)}
                  className="w-full text-sm rounded-lg border border-slate-200 px-3 py-1.5 text-slate-800 font-mono bg-white focus:outline-hidden focus:ring-2 focus:ring-blue-500"
                />
              </div>
            </div>
          </div>

          {/* Grace Period & Penalty Policy */}
          <div className="p-3.5 bg-slate-50/70 rounded-xl border border-slate-200/60 space-y-3">
            <div className="text-xs font-semibold text-slate-700 flex flex-wrap items-center justify-between gap-2">
              <span>Late Arrival Grace Window & Penalty Policy</span>
              <span className="text-amber-600 font-mono font-bold">
                {graceLateMinutes} mins allowed
              </span>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 items-center">
              <div>
                <label className="block text-[11px] font-medium text-slate-600 mb-1">
                  Grace Arrival (Minutes)
                </label>
                <input
                  type="number"
                  min="0"
                  max="60"
                  required
                  value={graceLateMinutes}
                  onChange={(e) => setGraceLateMinutes(Number(e.target.value))}
                  className="w-full text-sm rounded-lg border border-slate-200 px-3 py-1.5 text-slate-800 font-mono bg-white focus:outline-hidden focus:ring-2 focus:ring-blue-500"
                />
              </div>

              <div className="sm:col-span-2">
                <label className="block text-[11px] font-medium text-slate-600 mb-1">
                  Deduction Penalty Rule
                </label>
                <select
                  value={graceMode}
                  onChange={(e) => setGraceMode(Number(e.target.value) as GraceDeductionMode)}
                  className="w-full text-xs rounded-lg border border-slate-200 px-3 py-2 text-slate-800 bg-white focus:outline-hidden focus:ring-2 focus:ring-blue-500"
                >
                  <option value={GraceDeductionMode.DeductAllFromStart}>
                    Deduct full time from shift start if breached (Strict)
                  </option>
                  <option value={GraceDeductionMode.DeductExcessPastGrace}>
                    Deduct only excess minutes past grace (Lenient)
                  </option>
                </select>
              </div>
            </div>

            <div className="text-[11px] text-slate-500 bg-white p-2.5 rounded-lg border border-slate-200/60 leading-relaxed">
              {graceMode === GraceDeductionMode.DeductAllFromStart ? (
                <span>
                  <strong>Strict Rule:</strong> Arriving within {graceLateMinutes} minutes is marked on-time (0m late).
                  Arriving at {graceLateMinutes + 1} minutes forfeits grace and deducts the full {graceLateMinutes + 1} minutes from shift start.
                </span>
              ) : (
                <span>
                  <strong>Lenient Rule:</strong> The first {graceLateMinutes} minutes are forgiven.
                  Arriving 15 minutes late only incurs a 5-minute late penalty.
                </span>
              )}
            </div>
          </div>

          {/* Max Overtime Allowed */}
          <div className="p-3.5 bg-slate-50/70 rounded-xl border border-slate-200/60 space-y-2">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <label className="text-xs font-semibold text-slate-700 flex items-center gap-1.5">
                <Zap className="w-3.5 h-3.5 text-amber-500" />
                <span>Max Overtime Allowed for this Shift</span>
              </label>
              <span className="text-xs font-mono font-bold text-amber-600">
                +{maxOvertimeHours} Hours ({maxOvertimeHours * 60} mins)
              </span>
            </div>

            <div className="flex flex-col sm:flex-row sm:items-center gap-2 sm:gap-3">
              <input
                type="number"
                min="1"
                max="16"
                step="0.5"
                required
                value={maxOvertimeHours}
                onChange={(e) => setMaxOvertimeHours(Number(e.target.value))}
                className="w-full sm:w-28 text-sm rounded-lg border border-slate-200 px-3 py-1.5 text-slate-800 font-mono bg-white focus:outline-hidden focus:ring-2 focus:ring-blue-500"
              />
              <span className="text-[11px] text-slate-500">
                Check-outs up to {maxOvertimeHours} hours past shift end will be recorded as overtime.
              </span>
            </div>
          </div>

          {/* Per-Shift Fixed Break Override (Day shifts only) */}
          {!isOvernight && (
            <div className="p-3.5 bg-sky-50/50 rounded-xl border border-sky-200/70 space-y-2.5">
              <div className="flex flex-wrap items-center justify-between gap-1">
                <span className="text-xs font-semibold text-slate-800">
                  Fixed Scheduled Break Override (Optional)
                </span>
                <span className="text-[10px] text-slate-500">
                  Leave empty to inherit Company Rules
                </span>
              </div>
              <div className="grid grid-cols-1 sm:grid-cols-3 gap-2.5 sm:items-end">
                <div>
                  <label className="block text-[11px] font-medium text-slate-600 mb-1">
                    Break Start
                  </label>
                  <input
                    type="time"
                    value={breakStart}
                    onChange={(e) => setBreakStart(e.target.value)}
                    className="w-full text-xs rounded-lg border border-slate-200 px-2.5 py-1.5 font-mono bg-white"
                  />
                </div>
                <div>
                  <label className="block text-[11px] font-medium text-slate-600 mb-1">
                    Break End
                  </label>
                  <input
                    type="time"
                    value={breakEnd}
                    onChange={(e) => setBreakEnd(e.target.value)}
                    className="w-full text-xs rounded-lg border border-slate-200 px-2.5 py-1.5 font-mono bg-white"
                  />
                </div>
                <label className="flex items-center gap-2 pb-1.5 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={isBreakPaid}
                    onChange={(e) => setIsBreakPaid(e.target.checked)}
                    className="rounded border-slate-300 text-blue-600 focus:ring-blue-500"
                  />
                  <span className="text-xs font-medium text-slate-700">Paid Break</span>
                </label>
              </div>
              <WeekdayBreakScheduleEditor
                value={breakByDay}
                onChange={setBreakByDay}
                defaultIsPaid={isBreakPaid}
                helperNote="Optionally assign different break hours per weekday (e.g., Mon–Thu & Sat standard, Friday longer)."
              />
            </div>
          )}

          {/* Active status */}
          <div className="flex items-center justify-between pt-1">
            <label className="flex items-center gap-2 cursor-pointer">
              <input
                type="checkbox"
                checked={isActive}
                onChange={(e) => setIsActive(e.target.checked)}
                className="rounded border-slate-300 text-blue-600 focus:ring-blue-500"
              />
              <span className="text-xs font-medium text-slate-700">Active Schedule</span>
            </label>
          </div>

          </div>

          {/* Footer Actions */}
          <div className="flex items-center justify-end gap-2.5 px-4 sm:px-6 py-3 sm:py-4 border-t border-slate-100 bg-white shrink-0">
            <button
              type="button"
              onClick={onClose}
              className="px-4 py-2 rounded-xl text-slate-600 hover:bg-slate-100 text-xs font-semibold transition-colors cursor-pointer"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={isSaving}
              className="inline-flex items-center gap-1.5 px-5 py-2.5 rounded-xl bg-blue-600 hover:bg-blue-700 text-white font-medium text-xs shadow-md shadow-blue-100 transition-all disabled:opacity-50 cursor-pointer"
            >
              <CheckCircle2 className="w-4 h-4" />
              <span>{isSaving ? "Saving..." : shift ? "Update Shift" : "Create Shift"}</span>
            </button>
          </div>
        </form>
      </div>
    </div>
  )
}