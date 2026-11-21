import { History, X, Clock, User, ArrowRight, ShieldCheck } from "lucide-react"
import { useSummaryAuditHistory } from "../hooks/useAttendance"
import type { AttendanceSummaryDto } from "@/types/attendance.types"
import dayjs from "dayjs"

interface AttendanceAuditHistoryModalProps {
  isOpen: boolean
  onClose: () => void
  summary: AttendanceSummaryDto | null
}

export function AttendanceAuditHistoryModal({
  isOpen,
  onClose,
  summary,
}: AttendanceAuditHistoryModalProps) {
  const { data: audits = [], isLoading } = useSummaryAuditHistory(isOpen && summary ? summary.id : null)

  if (!isOpen || !summary) return null

  return (
    <div className="fixed inset-0 z-50 overflow-y-auto bg-slate-900/60 backdrop-blur-sm flex items-center justify-center p-4">
      <div className="bg-white rounded-2xl shadow-2xl max-w-2xl w-full border border-slate-200 overflow-hidden animate-in fade-in zoom-in-95 duration-200 flex flex-col max-h-[85vh]">
        {/* Header */}
        <div className="bg-slate-900 px-6 py-4 flex items-center justify-between text-white shrink-0">
          <div className="flex items-center gap-2.5">
            <div className="p-2 bg-slate-800 rounded-xl">
              <History className="h-5 w-5 text-indigo-400" />
            </div>
            <div>
              <h3 className="text-base font-bold">Attendance Change History</h3>
              <p className="text-xs text-slate-400">
                {summary.employeeName} ({summary.employeeCode}) · {summary.monthYear}
              </p>
            </div>
          </div>
          <button
            type="button"
            onClick={onClose}
            className="text-slate-400 hover:text-white rounded-lg p-1 transition"
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        {/* Audit Log Content */}
        <div className="p-6 overflow-y-auto space-y-3.5 flex-1">
          {isLoading ? (
            <div className="py-12 text-center text-sm text-slate-500 flex items-center justify-center gap-2">
              <div className="h-4 w-4 border-2 border-slate-400 border-t-transparent rounded-full animate-spin" />
              Loading change history...
            </div>
          ) : audits.length === 0 ? (
            <div className="py-12 text-center">
              <ShieldCheck className="h-10 w-10 text-emerald-500 mx-auto mb-2" />
              <p className="text-sm font-semibold text-slate-700">No manual changes recorded</p>
              <p className="text-xs text-slate-500 mt-1">
                This record contains pure biometric machine calculations with zero manual overrides.
              </p>
            </div>
          ) : (
            <div className="space-y-3">
              {audits.map((item) => {
                const isOverride = item.action === "OVERRIDE"
                const isRevert = item.action === "REVERT"
                
                const badgeBg = isOverride
                  ? "bg-blue-100 text-blue-800 border-blue-200"
                  : isRevert
                  ? "bg-emerald-100 text-emerald-800 border-emerald-200"
                  : "bg-rose-100 text-rose-800 border-rose-200"

                return (
                  <div
                    key={item.id}
                    className="p-3.5 rounded-xl border border-slate-200 bg-slate-50/50 hover:bg-slate-50 transition space-y-2"
                  >
                    <div className="flex items-center justify-between text-xs">
                      <div className="flex items-center gap-2">
                        <span className={`px-2 py-0.5 rounded-md text-[10px] font-black uppercase tracking-wider border ${badgeBg}`}>
                          {item.action}
                        </span>
                        <span className="font-bold text-slate-800">{item.field}</span>
                      </div>
                      <div className="flex items-center gap-1.5 text-slate-500 text-[11px]">
                        <Clock className="h-3.5 w-3.5" />
                        <span>{dayjs(item.timestamp).format("MMM D, YYYY · HH:mm")}</span>
                      </div>
                    </div>

                    <div className="flex items-center gap-2 text-xs bg-white p-2 rounded-lg border border-slate-200 font-mono">
                      <span className="text-slate-500">Old: {item.oldValue ?? "None"}</span>
                      <ArrowRight className="h-3.5 w-3.5 text-slate-400 shrink-0" />
                      <span className="font-bold text-indigo-700">New: {item.newValue}</span>
                    </div>

                    <div className="flex items-center justify-between text-[11px] text-slate-600 pt-0.5">
                      <div className="flex items-center gap-1">
                        <User className="h-3.5 w-3.5 text-slate-400" />
                        <span>By: <span className="font-medium text-slate-800">{item.userId}</span></span>
                      </div>
                      {item.reason && (
                        <div className="italic text-slate-600 truncate max-w-xs" title={item.reason}>
                          "{item.reason}"
                        </div>
                      )}
                    </div>
                  </div>
                )
              })}
            </div>
          )}
        </div>

        {/* Footer */}
        <div className="px-6 py-3.5 bg-slate-50 border-t border-slate-200 flex justify-end shrink-0">
          <button
            type="button"
            onClick={onClose}
            className="px-4 py-2 text-xs font-semibold text-slate-700 bg-white hover:bg-slate-100 border border-slate-200 rounded-xl transition"
          >
            Close
          </button>
        </div>
      </div>
    </div>
  )
}

