import React, { useState } from "react"
import {
  LogIn,
  LogOut,
  Moon,
  Clock,
  Sparkles,
  X,
} from "lucide-react"
import { useLiveAttendance } from "../hooks/useLiveAttendance"
import type { LivePunchNotificationDto } from "@/types/biometric-attendance.types"

interface ActiveToastItem extends LivePunchNotificationDto {
  id: string
}

export const LivePunchToast: React.FC = () => {
  const [toasts, setToasts] = useState<ActiveToastItem[]>([])
  const timersRef = React.useRef<Map<string, ReturnType<typeof setTimeout>>>(new Map())

  React.useEffect(() => {
    const activeTimers = timersRef.current
    return () => {
      activeTimers.forEach((timer) => clearTimeout(timer))
      activeTimers.clear()
    }
  }, [])

  useLiveAttendance((punch) => {
    const newItem: ActiveToastItem = {
      ...punch,
      id: `${punch.employeeCode}-${Date.now()}-${Math.random()}`,
    }

    setToasts((prev) => [newItem, ...prev.slice(0, 3)]) // Stack max 4 toasts

    // Auto-remove after 7 seconds with memory-safe timer cleanup
    const timer = setTimeout(() => {
      setToasts((current) => current.filter((t) => t.id !== newItem.id))
      timersRef.current.delete(newItem.id)
    }, 7000)
    timersRef.current.set(newItem.id, timer)
  })

  const removeToast = (id: string) => {
    const timer = timersRef.current.get(id)
    if (timer) {
      clearTimeout(timer)
      timersRef.current.delete(id)
    }
    setToasts((prev) => prev.filter((t) => t.id !== id))
  }

  if (toasts.length === 0) return null

  return (
    <div className="fixed top-5 right-5 z-50 flex flex-col gap-2.5 max-w-sm w-full pointer-events-none">
      {toasts.map((toast) => {
        const isCheckIn = toast.action === "CheckIn"
        const isNight = toast.badgeVariant === "night"

        return (
          <div
            key={toast.id}
            className={`pointer-events-auto p-3.5 rounded-2xl border shadow-xl backdrop-blur-md transition-all duration-300 animate-in slide-in-from-top-4 fade-in ${
              isNight
                ? "bg-slate-900/95 border-indigo-500/40 text-white"
                : isCheckIn
                ? "bg-white/95 border-emerald-300 text-slate-800"
                : "bg-white/95 border-blue-300 text-slate-800"
            }`}
          >
            <div className="flex items-start justify-between gap-2.5">
              <div className="flex items-center gap-2.5">
                {/* Action Icon Badge */}
                <div
                  className={`p-2 rounded-xl shrink-0 ${
                    isNight
                      ? "bg-indigo-500/20 text-indigo-300 border border-indigo-400/30"
                      : isCheckIn
                      ? "bg-emerald-50 text-emerald-600 border border-emerald-200"
                      : "bg-blue-50 text-blue-600 border border-blue-200"
                  }`}
                >
                  {isNight ? (
                    <Moon className="w-4 h-4" />
                  ) : isCheckIn ? (
                    <LogIn className="w-4 h-4" />
                  ) : (
                    <LogOut className="w-4 h-4" />
                  )}
                </div>

                <div>
                  <div className="flex items-center gap-1.5 flex-wrap">
                    <span
                      className={`font-bold text-sm ${
                        isNight ? "text-white" : "text-slate-900"
                      }`}
                    >
                      {toast.employeeName}
                    </span>
                    <span
                      className={`text-[10px] font-mono px-1.5 py-0.2 rounded font-semibold ${
                        isNight
                          ? "bg-slate-800 text-slate-300 border border-slate-700"
                          : "bg-slate-100 text-slate-600 border border-slate-200"
                      }`}
                    >
                      {toast.employeeCode}
                    </span>
                  </div>

                  <p
                    className={`text-[11px] font-medium mt-0.5 ${
                      isNight ? "text-indigo-200" : isCheckIn ? "text-emerald-700" : "text-blue-700"
                    }`}
                  >
                    {toast.action === "CheckIn" ? "Checked IN" : "Checked OUT"}
                    {" • "}
                    <span className="font-semibold">{toast.shiftName}</span>
                  </p>
                </div>
              </div>

              <button
                type="button"
                onClick={() => removeToast(toast.id)}
                className={`p-1 rounded-lg transition-colors cursor-pointer shrink-0 ${
                  isNight
                    ? "text-slate-400 hover:text-white hover:bg-slate-800"
                    : "text-slate-400 hover:text-slate-700 hover:bg-slate-100"
                }`}
              >
                <X className="w-3.5 h-3.5" />
              </button>
            </div>

            {/* Shift Context Badges */}
            <div className="mt-2.5 pt-2 border-t border-slate-100/50 flex items-center justify-between text-[10px]">
              <div className="flex items-center gap-1.5 flex-wrap">
                {toast.isDutyRoster ? (
                  <span className="px-1.5 py-0.5 rounded-md font-semibold bg-amber-500/10 text-amber-600 border border-amber-500/20 flex items-center gap-1">
                    <Sparkles className="w-2.5 h-2.5" />
                    Duty Roster
                  </span>
                ) : (
                  <span
                    className={`px-1.5 py-0.5 rounded-md font-medium ${
                      isNight ? "bg-slate-800 text-slate-300" : "bg-slate-100 text-slate-600"
                    }`}
                  >
                    Standard Shift
                  </span>
                )}

                {toast.isLate && (
                  <span className="px-1.5 py-0.5 rounded-md font-semibold bg-rose-50 text-rose-600 border border-rose-200">
                    {toast.lateMinutes}m Late
                  </span>
                )}

                {toast.departmentName && (
                  <span
                    className={`px-1.5 py-0.5 rounded-md ${
                      isNight ? "bg-slate-800 text-slate-400" : "bg-slate-50 text-slate-500"
                    }`}
                  >
                    {toast.departmentName}
                  </span>
                )}
              </div>

              <div
                className={`flex items-center gap-1 font-mono shrink-0 ${
                  isNight ? "text-slate-400" : "text-slate-400"
                }`}
              >
                <Clock className="w-3 h-3" />
                {new Date(toast.punchTime).toLocaleTimeString([], {
                  hour: "2-digit",
                  minute: "2-digit",
                  second: "2-digit",
                })}
              </div>
            </div>
          </div>
        )
      })}
    </div>
  )
}
