import { useState } from "react"
import { AlertCircle, FileText, X } from "lucide-react"

interface AttendanceOverrideReasonModalProps {
  isOpen: boolean
  onClose: () => void
  onConfirm: (reason: string) => void
  dirtyCount: number
  isSubmitting?: boolean
}

const COMMON_REASONS = [
  "Device punch failure / Card forgotten",
  "Approved medical leave",
  "Management authorized adjustment",
  "Official duty outside premises",
  "Roster / Shift timing correction",
]

export function AttendanceOverrideReasonModal({
  isOpen,
  onClose,
  onConfirm,
  dirtyCount,
  isSubmitting = false,
}: AttendanceOverrideReasonModalProps) {
  const [reason, setReason] = useState("")
  const [error, setError] = useState<string | null>(null)

  if (!isOpen) return null

  const handleConfirm = () => {
    if (!reason.trim()) {
      setError("Please provide a reason for the manual attendance adjustment.")
      return
    }
    setError(null)
    onConfirm(reason.trim())
  }

  return (
    <div className="fixed inset-0 z-50 overflow-y-auto bg-slate-900/60 backdrop-blur-sm flex items-center justify-center p-4">
      <div className="bg-white rounded-2xl shadow-2xl max-w-lg w-full border border-slate-200 overflow-hidden animate-in fade-in zoom-in-95 duration-200">
        {/* Header */}
        <div className="bg-gradient-to-r from-blue-600 to-indigo-600 px-6 py-4 flex items-center justify-between text-white">
          <div className="flex items-center gap-2">
            <FileText className="h-5 w-5" />
            <h3 className="text-base font-bold">Reason for Manual Override</h3>
          </div>
          <button
            type="button"
            onClick={onClose}
            disabled={isSubmitting}
            className="text-white/80 hover:text-white rounded-lg p-1 transition"
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        {/* Body */}
        <div className="p-6 space-y-4">
          <div className="rounded-xl bg-blue-50 border border-blue-200 p-3.5 flex items-start gap-3">
            <AlertCircle className="h-5 w-5 text-blue-600 shrink-0 mt-0.5" />
            <div className="text-xs text-blue-800 leading-relaxed">
              You are applying manual adjustments to <span className="font-bold">{dirtyCount} employee record{dirtyCount === 1 ? "" : "s"}</span>.
              A reason is required for payroll auditing. These overridden values will be protected during future biometric imports.
            </div>
          </div>

          <div>
            <label className="block text-xs font-bold text-slate-700 uppercase tracking-wider mb-1.5">
              Adjustment Reason <span className="text-rose-500">*</span>
            </label>
            <textarea
              value={reason}
              onChange={(e) => {
                setReason(e.target.value)
                if (error) setError(null)
              }}
              placeholder="e.g. Employee punch missed due to reader error, verified by site manager..."
              rows={3}
              className={`w-full text-sm rounded-xl border p-3 focus:outline-none focus:ring-2 transition ${
                error
                  ? "border-rose-400 focus:ring-rose-200"
                  : "border-slate-300 focus:border-blue-500 focus:ring-blue-100"
              }`}
            />
            {error && <p className="text-xs text-rose-600 font-semibold mt-1">{error}</p>}
          </div>

          {/* Quick Reason Chips */}
          <div>
            <span className="text-[11px] font-semibold text-slate-500 block mb-1.5">
              Quick Suggestions:
            </span>
            <div className="flex flex-wrap gap-1.5">
              {COMMON_REASONS.map((r) => (
                <button
                  key={r}
                  type="button"
                  onClick={() => {
                    setReason(r)
                    if (error) setError(null)
                  }}
                  className="text-xs px-2.5 py-1 rounded-lg bg-slate-100 hover:bg-slate-200 text-slate-700 transition"
                >
                  {r}
                </button>
              ))}
            </div>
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
            onClick={handleConfirm}
            disabled={isSubmitting || !reason.trim()}
            className="px-5 py-2 text-xs font-bold text-white bg-blue-600 hover:bg-blue-700 disabled:opacity-50 rounded-xl shadow-md transition flex items-center gap-1.5"
          >
            {isSubmitting ? "Saving Changes..." : `Save ${dirtyCount} Change${dirtyCount === 1 ? "" : "s"}`}
          </button>
        </div>
      </div>
    </div>
  )
}

