import { useState } from "react"
import { RotateCcw, X, ArrowRight } from "lucide-react"
import type { AttendanceSummaryDto } from "@/types/attendance.types"

interface AttendanceRevertBiometricModalProps {
  isOpen: boolean
  onClose: () => void
  onConfirm: (fields: string[]) => void
  summary: AttendanceSummaryDto | null
  isSubmitting?: boolean
}

export function AttendanceRevertBiometricModal({
  isOpen,
  onClose,
  onConfirm,
  summary,
  isSubmitting = false,
}: AttendanceRevertBiometricModalProps) {
  const [selectedFields, setSelectedFields] = useState<string[]>([])

  if (!isOpen || !summary) return null

  // Parse latest biometric values
  let biometricValues: Record<string, any> = {}
  try {
    if (summary.latestBiometricValues) {
      biometricValues = JSON.parse(summary.latestBiometricValues)
    }
  } catch (e) {
    console.error("Failed to parse latest biometric values", e)
  }

  const overriddenFields = summary.overriddenFields || []

  const handleToggleField = (field: string) => {
    setSelectedFields((prev) =>
      prev.includes(field) ? prev.filter((f) => f !== field) : [...prev, field]
    )
  }

  const handleRevertAll = () => {
    onConfirm([]) // Empty list reverts all overridden fields
  }

  const handleRevertSelected = () => {
    if (selectedFields.length === 0) {
      onConfirm([])
    } else {
      onConfirm(selectedFields)
    }
  }

  const getFieldValue = (field: string, source: "current" | "biometric") => {
    if (source === "current") {
      switch (field) {
        case "DaysPresent":
          return `${summary.daysPresent} days`
        case "AbsentDays":
          return `${summary.absentDays} days`
        case "LateMinutes":
          return `${summary.lateMinutes} mins`
        case "UnauthorizedAbsenceMinutes":
          return `${summary.unauthorizedAbsenceMinutes ?? 0} mins`
        case "OvertimeHours":
        case "OvertimeMinutes":
          return `${summary.overtimeHours}h (${summary.overtimeMinutes}m)`
        case "NightShiftsCount":
          return `${summary.nightShiftsCount} nights`
        case "NightShiftMinutes":
          return `${summary.nightShiftMinutes} mins`
        default:
          return "N/A"
      }
    } else {
      switch (field) {
        case "DaysPresent":
          return `${biometricValues.DaysPresent ?? 0} days`
        case "AbsentDays":
          return `${biometricValues.AbsentDays ?? 0} days`
        case "LateMinutes":
          return `${biometricValues.LateMinutes ?? 0} mins`
        case "UnauthorizedAbsenceMinutes":
          return `${biometricValues.UnauthorizedAbsenceMinutes ?? 0} mins`
        case "OvertimeHours":
        case "OvertimeMinutes":
          return `${biometricValues.OvertimeHours ?? 0}h (${biometricValues.OvertimeMinutes ?? 0}m)`
        case "NightShiftsCount":
          return `${biometricValues.NightShiftsCount ?? 0} nights`
        case "NightShiftMinutes":
          return `${biometricValues.NightShiftMinutes ?? 0} mins`
        default:
          return "N/A"
      }
    }
  }

  return (
    <div className="fixed inset-0 z-50 overflow-y-auto bg-slate-900/60 backdrop-blur-sm flex items-center justify-center p-4">
      <div className="bg-white rounded-2xl shadow-2xl max-w-lg w-full border border-slate-200 overflow-hidden animate-in fade-in zoom-in-95 duration-200">
        {/* Header */}
        <div className="bg-slate-900 px-6 py-4 flex items-center justify-between text-white">
          <div className="flex items-center gap-2">
            <RotateCcw className="h-5 w-5 text-emerald-400" />
            <h3 className="text-base font-bold">Revert to Biometric Calculation</h3>
          </div>
          <button
            type="button"
            onClick={onClose}
            disabled={isSubmitting}
            className="text-slate-400 hover:text-white rounded-lg p-1 transition"
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        {/* Body */}
        <div className="p-6 space-y-4">
          <div className="rounded-xl bg-slate-50 border border-slate-200 p-3.5">
            <span className="text-xs font-bold text-slate-800 block">
              {summary.employeeName} ({summary.employeeCode})
            </span>
            <p className="text-xs text-slate-500 mt-0.5">
              Select which manual adjustments to discard and restore from the latest biometric punch calculation.
            </p>
          </div>

          {/* Overridden Fields List */}
          <div className="space-y-2">
            <span className="text-xs font-bold uppercase tracking-wider text-slate-700 block">
              Overridden Fields ({overriddenFields.length})
            </span>

            {overriddenFields.length === 0 ? (
              <div className="p-4 text-center text-xs text-slate-500 bg-slate-50 rounded-xl">
                No active overrides on this summary.
              </div>
            ) : (
              <div className="space-y-2">
                {overriddenFields.map((field) => {
                  const isChecked = selectedFields.length === 0 || selectedFields.includes(field)
                  return (
                    <label
                      key={field}
                      onClick={() => handleToggleField(field)}
                      className={`flex items-center justify-between p-3 rounded-xl border cursor-pointer transition ${
                        isChecked
                          ? "border-emerald-300 bg-emerald-50/50"
                          : "border-slate-200 bg-white opacity-60"
                      }`}
                    >
                      <div className="flex items-center gap-2.5">
                        <input
                          type="checkbox"
                          checked={isChecked}
                          onChange={() => {}}
                          className="rounded border-slate-300 text-emerald-600 focus:ring-emerald-500"
                        />
                        <span className="text-xs font-bold text-slate-800">{field}</span>
                      </div>
                      <div className="flex items-center gap-2 text-xs font-mono">
                        <span className="line-through text-slate-400">
                          {getFieldValue(field, "current")}
                        </span>
                        <ArrowRight className="h-3 w-3 text-slate-400" />
                        <span className="font-bold text-emerald-700">
                          {getFieldValue(field, "biometric")}
                        </span>
                      </div>
                    </label>
                  )
                })}
              </div>
            )}
          </div>
        </div>

        {/* Footer */}
        <div className="px-6 py-4 bg-slate-50 border-t border-slate-200 flex items-center justify-end gap-2.5">
          <button
            type="button"
            onClick={onClose}
            disabled={isSubmitting}
            className="px-4 py-2 text-xs font-semibold text-slate-600 hover:bg-slate-200 rounded-xl transition"
          >
            Cancel
          </button>
          <button
            type="button"
            onClick={handleRevertAll}
            disabled={isSubmitting || overriddenFields.length === 0}
            className="px-4 py-2 text-xs font-semibold text-slate-700 hover:bg-slate-200 border border-slate-300 rounded-xl transition"
          >
            Revert All Fields
          </button>
          <button
            type="button"
            onClick={handleRevertSelected}
            disabled={isSubmitting || overriddenFields.length === 0}
            className="px-5 py-2 text-xs font-bold text-white bg-emerald-600 hover:bg-emerald-700 disabled:opacity-50 rounded-xl shadow-md transition flex items-center gap-1.5"
          >
            {isSubmitting ? "Reverting..." : "Revert Selected"}
          </button>
        </div>
      </div>
    </div>
  )
}

