import { useState } from "react"
import { AlertTriangle, X, RefreshCw } from "lucide-react"

interface AttendanceForceRecalculateModalProps {
  isOpen: boolean
  onClose: () => void
  onConfirm: (reason: string) => void
  monthYear: string
  isSubmitting?: boolean
}

export function AttendanceForceRecalculateModal({
  isOpen,
  onClose,
  onConfirm,
  monthYear,
  isSubmitting = false,
}: AttendanceForceRecalculateModalProps) {
  const [confirmText, setConfirmText] = useState("")
  const [reason, setReason] = useState("")
  const [error, setError] = useState<string | null>(null)

  if (!isOpen) return null

  const isConfirmed = confirmText.trim() === "CONFIRM"
  const hasReason = reason.trim().length > 0
  const canSubmit = isConfirmed && hasReason && !isSubmitting

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault()
    if (!isConfirmed) {
      setError("Please type 'CONFIRM' exactly to confirm this action.")
      return
    }
    if (!hasReason) {
      setError("Please provide a reason for discarding all manual overrides.")
      return
    }
    setError(null)
    onConfirm(reason.trim())
  }

  return (
    <div className="fixed inset-0 z-50 overflow-y-auto bg-slate-900/60 backdrop-blur-sm flex items-center justify-center p-4">
      <div className="bg-white rounded-2xl shadow-2xl max-w-lg w-full border border-slate-200 overflow-hidden animate-in fade-in zoom-in-95 duration-200">
        {/* Header */}
        <div className="bg-rose-600 px-6 py-4 flex items-center justify-between text-white">
          <div className="flex items-center gap-2">
            <AlertTriangle className="h-5 w-5" />
            <h3 className="text-base font-bold">Force Recalculate ({monthYear})</h3>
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
        <form onSubmit={handleSubmit} className="p-6 space-y-4">
          <div className="rounded-xl bg-rose-50 border border-rose-200 p-4 space-y-2 text-rose-900">
            <p className="text-xs font-bold uppercase tracking-wider text-rose-700">
              Warning: Destructive Action
            </p>
            <p className="text-xs leading-relaxed">
              This will permanently <span className="font-bold underline">discard all manual monthly overrides</span> for the month of{" "}
              <span className="font-bold">{monthYear}</span> and recalculate monthly attendance totals strictly from daily punch records.
            </p>
          </div>

          <div>
            <label className="block text-xs font-bold text-slate-700 uppercase tracking-wider mb-1.5">
              Reason for Force Recalculate <span className="text-rose-500">*</span>
            </label>
            <textarea
              value={reason}
              onChange={(e) => {
                setReason(e.target.value)
                if (error) setError(null)
              }}
              placeholder="e.g. Raw biometric DAT file was re-imported with updated device clocks..."
              rows={2}
              className="w-full text-sm rounded-xl border border-slate-300 p-3 focus:outline-none focus:border-rose-500 focus:ring-2 focus:ring-rose-100 transition"
            />
          </div>

          <div>
            <label className="block text-xs font-bold text-slate-700 uppercase tracking-wider mb-1.5">
              Type <span className="text-rose-600 font-mono font-black">CONFIRM</span> to proceed <span className="text-rose-500">*</span>
            </label>
            <input
              type="text"
              value={confirmText}
              onChange={(e) => {
                setConfirmText(e.target.value)
                if (error) setError(null)
              }}
              placeholder="CONFIRM"
              className="w-full text-sm font-mono tracking-widest uppercase rounded-xl border border-slate-300 p-2.5 focus:outline-none focus:border-rose-500 focus:ring-2 focus:ring-rose-100 transition"
            />
          </div>

          {error && <p className="text-xs text-rose-600 font-semibold">{error}</p>}

          {/* Footer */}
          <div className="pt-2 flex items-center justify-end gap-2.5">
            <button
              type="button"
              onClick={onClose}
              disabled={isSubmitting}
              className="px-4 py-2 text-xs font-semibold text-slate-600 hover:bg-slate-200 rounded-xl transition"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={!canSubmit}
              className="px-5 py-2 text-xs font-bold text-white bg-rose-600 hover:bg-rose-700 disabled:opacity-50 rounded-xl shadow-md transition flex items-center gap-1.5"
            >
              <RefreshCw className={`h-4 w-4 ${isSubmitting ? "animate-spin" : ""}`} />
              {isSubmitting ? "Recalculating..." : "Discard Overrides & Recalculate"}
            </button>
          </div>
        </form>
      </div>
    </div>
  )
}

