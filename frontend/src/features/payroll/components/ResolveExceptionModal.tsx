import { useState, useEffect, useMemo } from "react"
import {
  X,
  Clock,
  CheckCircle2,
  AlertTriangle,
  Moon,
  Sparkles,
  Plus,
  Trash2,
  EyeOff,
  RotateCcw,
  ArrowLeftRight,
  Calculator,
  Lock,
  ShieldCheck,
} from "lucide-react"
import {
  useDailyTimeline,
  usePreviewDailyTimeline,
  useResolveAttendanceException,
} from "../hooks/useBiometricAttendance"
import { formatTime12h } from "@/lib/time-format"
import type {
  AttendanceExceptionDto,
  IntervalDecisionInput,
  PunchTimelineItemDto,
  TimelinePreviewResponse,
} from "@/types/biometric-attendance.types"

interface Props {
  isOpen: boolean
  onClose: () => void
  exception: AttendanceExceptionDto | null
}

function toLocalDateTimeInputValue(isoOrDt: string): string {
  if (!isoOrDt) return ""
  const match = isoOrDt.match(/^(\d{4}-\d{2}-\d{2}T\d{2}:\d{2})/)
  if (match) return match[1]
  const d = new Date(isoOrDt)
  if (Number.isNaN(d.getTime())) return ""
  const pad = (n: number) => String(n).padStart(2, "0")
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`
}

function formatDuration(mins: number): string {
  const h = Math.floor(Math.max(0, mins) / 60)
  const m = Math.max(0, mins) % 60
  return h > 0 ? `${h}h ${m}m` : `${m}m`
}

function formatRawScanTimestamp(isoOrDt: string): string {
  const local = toLocalDateTimeInputValue(isoOrDt)
  if (!local) return isoOrDt
  const [datePart, timePart] = local.split("T")
  if (!datePart || !timePart) return local.replace("T", " ")
  return `${datePart} ${formatTime12h(timePart)}`
}

export default function ResolveExceptionModal({ isOpen, onClose, exception }: Props) {
  const dailyId = exception?.dailyAttendanceId ?? null
  const { data: timelineDetail, isLoading: isLoadingDetail } = useDailyTimeline(dailyId, isOpen)
  const previewMutation = usePreviewDailyTimeline()
  const resolveMutation = useResolveAttendanceException()

  const [timelinePunches, setTimelinePunches] = useState<PunchTimelineItemDto[]>([])
  const [decisionsMap, setDecisionsMap] = useState<Record<string, IntervalDecisionInput>>({})
  const [markPresentWithStdHours, setMarkPresentWithStdHours] = useState(false)
  const [markDayAbsent, setMarkDayAbsent] = useState(false)
  const [approveNightShift, setApproveNightShift] = useState(false)
  const [approveOvertime, setApproveOvertime] = useState(true)
  const [multiplier, setMultiplier] = useState(1.5)
  const [notes, setNotes] = useState("")

  // New punch insertion bar
  const [newPunchTs, setNewPunchTs] = useState("")
  const [newPunchDir, setNewPunchDir] = useState<"IN" | "OUT">("OUT")
  const [newPunchNote, setNewPunchNote] = useState("")

  const [preview, setPreview] = useState<TimelinePreviewResponse | null>(null)
  const [previewError, setPreviewError] = useState<string | null>(null)

  useEffect(() => {
    if (!isOpen || !exception) return
    setMarkPresentWithStdHours(false)
    setMarkDayAbsent(false)
    setApproveNightShift(
      exception.exceptionType === "UNSCHEDULED_NIGHT_SHIFT" || Boolean(exception.isNightShift)
    )
    setApproveOvertime(false)
    setMultiplier(1.5)
    setNotes(exception.resolutionNotes || "")
    setPreview(null)
    setPreviewError(null)
    setNewPunchTs(`${exception.date}T14:00`)
    setNewPunchDir(exception.exceptionType === "MISSING_CHECKIN" ? "IN" : "OUT")
    setNewPunchNote("")
  }, [exception, isOpen])

  useEffect(() => {
    if (!timelineDetail) return
    setTimelinePunches(
      [...(timelineDetail.timelinePunches || [])].sort((a, b) =>
        a.timestamp.localeCompare(b.timestamp)
      )
    )
    const initialDecisions: Record<string, IntervalDecisionInput> = {}
    for (const gap of timelineDetail.midShiftIntervals || []) {
      if (gap.excessMinutes > 0) {
        initialDecisions[gap.intervalId] = {
          intervalId: gap.intervalId,
          decision: gap.status === "ScheduledBreak" ? "PendingReview" : gap.status,
          hrNotes: gap.hrNotes || "",
        }
      }
    }
    setDecisionsMap(initialDecisions)
  }, [timelineDetail])

  const intervalDecisionsList = useMemo(
    () => Object.values(decisionsMap),
    [decisionsMap]
  )

  if (!isOpen || !exception) return null

  const isLocked = Boolean(timelineDetail?.isPayrollLocked)

  const handleRunPreview = async (
    nextPunches = timelinePunches,
    nextDecisions = intervalDecisionsList,
    nextStd = markPresentWithStdHours,
    nextAbsent = markDayAbsent,
    nextNight = approveNightShift,
    nextOt = approveOvertime,
    nextMultiplier = multiplier
  ) => {
    if (!dailyId) return
    setPreviewError(null)
    try {
      const res = await previewMutation.mutateAsync({
        id: dailyId,
        data: {
          timelinePunches: nextPunches,
          intervalDecisions: nextDecisions,
          markPresentWithStandardHours: nextStd,
          markDayAbsent: nextAbsent,
          approveAsNightShift: nextNight,
          approveOvertime: nextOt,
          approvedMultiplier: nextNight ? nextMultiplier : undefined,
        },
      })
      setPreview(res)
    } catch (err: any) {
      const msg = err?.response?.data?.message || err?.message || "Invalid punch sequence"
      setPreviewError(msg)
      setPreview(null)
    }
  }

  const handleAddPunch = () => {
    if (!newPunchTs) return
    const tsFormatted = newPunchTs.length === 16 ? `${newPunchTs}:00` : newPunchTs
    const next: PunchTimelineItemDto[] = [
      ...timelinePunches,
      {
        eventId: `manual-${Date.now()}`,
        rawPunchLogId: null,
        timestamp: tsFormatted,
        originalTimestamp: null,
        direction: newPunchDir,
        originalDirection: newPunchDir,
        source: "ManualInsert",
        isIgnored: false,
        isManuallyAdded: true,
        note: newPunchNote || "HR inserted missing scan",
      },
    ].sort((a, b) => a.timestamp.localeCompare(b.timestamp))

    setTimelinePunches(next)
    setNewPunchNote("")
    handleRunPreview(next)
  }

  const handleQuickFillExpected = (kind: "IN" | "OUT") => {
    const targetTime =
      kind === "IN"
        ? timelineDetail?.expectedShiftStart?.substring(0, 5) || "08:00"
        : timelineDetail?.expectedShiftEnd?.substring(0, 5) || "17:00"
    const tsFormatted = `${exception.date}T${targetTime}:00`
    const next: PunchTimelineItemDto[] = [
      ...timelinePunches,
      {
        eventId: `manual-${kind.toLowerCase()}-${Date.now()}`,
        rawPunchLogId: null,
        timestamp: tsFormatted,
        direction: kind,
        source: "ManualInsert",
        isIgnored: false,
        isManuallyAdded: true,
        note: `Inserted expected shift ${kind === "IN" ? "start" : "end"} (${targetTime})`,
      },
    ].sort((a, b) => a.timestamp.localeCompare(b.timestamp))
    setTimelinePunches(next)
    handleRunPreview(next)
  }

  const handleUpdatePunchTime = (eventId: string, val: string) => {
    const tsFormatted = val.length === 16 ? `${val}:00` : val
    const next = timelinePunches
      .map((p) =>
        p.eventId === eventId
          ? {
              ...p,
              timestamp: tsFormatted,
              source: p.isManuallyAdded ? "ManualInsert" : "ManualEdit",
            }
          : p
      )
      .sort((a, b) => a.timestamp.localeCompare(b.timestamp))
    setTimelinePunches(next)
  }

  const handleFlipDirection = (eventId: string) => {
    const next = timelinePunches.map((p) =>
      p.eventId === eventId
        ? {
            ...p,
            direction: p.direction === "IN" ? "OUT" : "IN",
            source: p.isManuallyAdded ? "ManualInsert" : "ManualEdit",
          }
        : p
    )
    setTimelinePunches(next)
    handleRunPreview(next)
  }

  const handleToggleIgnore = (eventId: string) => {
    const next = timelinePunches.map((p) =>
      p.eventId === eventId ? { ...p, isIgnored: !p.isIgnored } : p
    )
    setTimelinePunches(next)
    handleRunPreview(next)
  }

  const handleRemoveManualPunch = (eventId: string) => {
    const next = timelinePunches.filter((p) => p.eventId !== eventId)
    setTimelinePunches(next)
    handleRunPreview(next)
  }

  const handleIntervalDecision = (
    intervalId: string,
    decision: "AuthorizedPaid" | "UnauthorizedUnpaid" | "PendingReview",
    hrNotes?: string
  ) => {
    const updatedMap = {
      ...decisionsMap,
      [intervalId]: {
        intervalId,
        decision,
        hrNotes: hrNotes ?? decisionsMap[intervalId]?.hrNotes ?? "",
      },
    }
    setDecisionsMap(updatedMap)
    handleRunPreview(timelinePunches, Object.values(updatedMap))
  }

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault()
    if (isLocked) return

    resolveMutation.mutate(
      {
        id: exception.dailyAttendanceId,
        data: {
          timelinePunches,
          intervalDecisions: intervalDecisionsList,
          markPresentWithStandardHours: markPresentWithStdHours,
          markDayAbsent,
          approveAsNightShift: approveNightShift,
          approveOvertime,
          approvedMultiplier: approveNightShift ? multiplier : undefined,
          resolutionNotes: notes.trim() || "HR verified and updated attendance timeline",
        },
      },
      {
        onSuccess: () => onClose(),
      }
    )
  }

  const displayedIntervals = preview?.midShiftIntervals ?? timelineDetail?.midShiftIntervals ?? []
  const att = timelineDetail?.attendance
  const minuteRate = timelineDetail?.minuteRate ?? 0

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-slate-900/60 backdrop-blur-xs animate-in fade-in duration-150">
      <div className="bg-white rounded-2xl border border-slate-200 shadow-2xl w-full max-w-4xl max-h-[92vh] overflow-hidden flex flex-col animate-in zoom-in-95 duration-150">
        {/* Header */}
        <div className="flex items-center justify-between px-6 py-4 border-b border-slate-100 bg-slate-50/80 shrink-0">
          <div className="flex items-center gap-3">
            <div className="p-2 rounded-xl bg-amber-100 text-amber-700 border border-amber-200">
              <AlertTriangle className="w-5 h-5" />
            </div>
            <div>
              <h2 className="text-base font-bold text-slate-900 font-display flex items-center gap-2">
                <span>HR Attendance Timeline Editor</span>
                {exception.exceptionType && (
                  <span className="px-2 py-0.5 rounded-full text-[10px] font-bold bg-amber-100 text-amber-800 border border-amber-200">
                    {exception.exceptionType}
                  </span>
                )}
              </h2>
              <p className="text-xs text-slate-500">
                {exception.employeeCode} — <strong className="text-slate-800">{exception.employeeName}</strong> • {exception.date}
                {timelineDetail?.expectedShiftName && (
                  <span className="ml-2 text-blue-700 font-medium">
                    ({timelineDetail.expectedShiftName}: {timelineDetail.expectedShiftStart?.substring(0, 5)}–{timelineDetail.expectedShiftEnd?.substring(0, 5)})
                  </span>
                )}
              </p>
            </div>
          </div>

          <button
            onClick={onClose}
            className="p-1.5 rounded-lg text-slate-400 hover:text-slate-600 hover:bg-slate-100 transition-colors cursor-pointer"
          >
            <X className="w-5 h-5" />
          </button>
        </div>

        {/* Scrollable Content */}
        <form onSubmit={handleSubmit} className="overflow-y-auto p-6 space-y-5 flex-1">
          {isLocked && (
            <div className="p-3.5 rounded-xl bg-rose-50 border border-rose-200 text-rose-800 text-xs flex items-center gap-2.5">
              <Lock className="w-4 h-4 shrink-0" />
              <span>{timelineDetail?.payrollLockReason || "Payroll for this period is Approved/Paid and locked."}</span>
            </div>
          )}

          {/* Read-only Raw Biometric Audit Reference */}
          <div className="p-3.5 bg-slate-50 rounded-xl border border-slate-200 space-y-2">
            <div className="flex items-center justify-between">
              <span className="text-[11px] font-bold uppercase tracking-wider text-slate-600 flex items-center gap-1.5">
                <ShieldCheck className="w-3.5 h-3.5 text-emerald-600" />
                Immutable Raw K40 Biometric Log ({timelineDetail?.rawPunches.length ?? 0} scan(s))
              </span>
              {timelineDetail?.scheduledBreakStart && timelineDetail?.scheduledBreakEnd ? (
                <span className="text-[11px] font-mono px-2 py-0.5 rounded bg-sky-100 text-sky-800 border border-sky-200">
                  Fixed Break: {formatTime12h(timelineDetail.scheduledBreakStart)}–{formatTime12h(timelineDetail.scheduledBreakEnd)}{" "}
                  ({timelineDetail.scheduledIsBreakPaid ? "Paid" : "Unpaid"})
                </span>
              ) : (
                <span className="text-[11px] font-mono px-2 py-0.5 rounded bg-slate-200 text-slate-600">
                  No Scheduled Break
                </span>
              )}
            </div>

            {isLoadingDetail ? (
              <div className="text-xs text-slate-400 py-2">Loading biometric timeline details...</div>
            ) : timelineDetail?.rawPunches.length ? (
              <div className="flex flex-wrap gap-2">
                {timelineDetail.rawPunches.map((raw) => (
                  <span
                    key={raw.id}
                    className={`inline-flex items-center gap-1.5 px-2.5 py-1 rounded-lg text-[11px] font-mono border ${
                      raw.isDuplicateFiltered
                        ? "bg-slate-100 text-slate-400 line-through border-slate-200"
                        : "bg-white text-slate-800 border-slate-300 shadow-2xs"
                    }`}
                  >
                    <Clock className="w-3 h-3 text-slate-400" />
                    <strong>{formatRawScanTimestamp(raw.punchTimestamp)}</strong>
                    <span className="text-[10px] text-slate-500">({raw.punchStateLabel})</span>
                  </span>
                ))}
              </div>
            ) : (
              <div className="text-xs text-slate-400">No raw hardware scans linked (manual entry).</div>
            )}
          </div>

          {/* Interactive Timeline Sequence Table */}
          <div className="border border-slate-200 rounded-xl overflow-hidden">
            <div className="px-4 py-2.5 bg-slate-900 text-white flex flex-wrap items-center justify-between gap-2">
              <span className="text-xs font-bold flex items-center gap-2">
                <span>1. Reconstruct Punch Timeline</span>
                <span className="text-[10px] font-normal text-slate-300">
                  (Edit time, flip IN/OUT direction, ignore accidental scan, or insert missed scan)
                </span>
              </span>
              <div className="flex items-center gap-2">
                {exception.exceptionType === "MISSING_CHECKOUT" && (
                  <button
                    type="button"
                    disabled={isLocked}
                    onClick={() => handleQuickFillExpected("OUT")}
                    className="px-2.5 py-1 rounded-lg bg-blue-600 hover:bg-blue-500 text-white text-[11px] font-semibold cursor-pointer"
                  >
                    + Fill Out ({timelineDetail?.expectedShiftEnd?.substring(0, 5) || "17:00"})
                  </button>
                )}
                {exception.exceptionType === "MISSING_CHECKIN" && (
                  <button
                    type="button"
                    disabled={isLocked}
                    onClick={() => handleQuickFillExpected("IN")}
                    className="px-2.5 py-1 rounded-lg bg-blue-600 hover:bg-blue-500 text-white text-[11px] font-semibold cursor-pointer"
                  >
                    + Fill In ({timelineDetail?.expectedShiftStart?.substring(0, 5) || "08:00"})
                  </button>
                )}
              </div>
            </div>

            <div className="divide-y divide-slate-100">
              {timelinePunches.length === 0 ? (
                <div className="p-4 text-center text-xs text-slate-400">
                  No punches in timeline. Insert punches below or enable Standard Hours / Mark Absent.
                </div>
              ) : (
                timelinePunches.map((item, idx) => (
                  <div
                    key={item.eventId}
                    className={`px-4 py-2.5 flex flex-wrap items-center gap-3 text-xs ${
                      item.isIgnored ? "bg-slate-100/70 opacity-60" : "bg-white"
                    }`}
                  >
                    <span className="font-mono text-[11px] text-slate-400 w-6">#{idx + 1}</span>

                    <button
                      type="button"
                      disabled={isLocked}
                      onClick={() => handleFlipDirection(item.eventId)}
                      title="Click to flip IN / OUT direction"
                      className={`inline-flex items-center gap-1 px-2.5 py-1 rounded-lg font-mono font-bold text-[11px] border cursor-pointer transition ${
                        item.direction === "IN"
                          ? "bg-emerald-50 text-emerald-700 border-emerald-300 hover:bg-emerald-100"
                          : "bg-indigo-50 text-indigo-700 border-indigo-300 hover:bg-indigo-100"
                      }`}
                    >
                      <ArrowLeftRight className="w-3 h-3" />
                      <span>{item.direction}</span>
                    </button>

                    <input
                      type="datetime-local"
                      disabled={isLocked || Boolean(item.isIgnored)}
                      value={toLocalDateTimeInputValue(item.timestamp)}
                      onChange={(e) => handleUpdatePunchTime(item.eventId, e.target.value)}
                      className="px-2.5 py-1 rounded-lg border border-slate-300 font-mono text-xs bg-white disabled:bg-slate-100"
                    />

                    <span
                      className={`px-2 py-0.5 rounded-full text-[10px] font-semibold border ${
                        item.isManuallyAdded
                          ? "bg-purple-50 text-purple-700 border-purple-200"
                          : item.source === "ManualEdit"
                          ? "bg-amber-50 text-amber-700 border-amber-200"
                          : "bg-slate-100 text-slate-600 border-slate-200"
                      }`}
                    >
                      {item.source}
                    </span>

                    <input
                      type="text"
                      disabled={isLocked}
                      placeholder="Optional note..."
                      value={item.note || ""}
                      onChange={(e) => {
                        const val = e.target.value
                        setTimelinePunches((prev) =>
                          prev.map((p) => (p.eventId === item.eventId ? { ...p, note: val } : p))
                        )
                      }}
                      className="flex-1 min-w-[140px] px-2.5 py-1 rounded-lg border border-slate-200 text-xs text-slate-700"
                    />

                    <div className="flex items-center gap-1.5 ml-auto">
                      <button
                        type="button"
                        disabled={isLocked}
                        onClick={() => handleToggleIgnore(item.eventId)}
                        className={`inline-flex items-center gap-1 px-2 py-1 rounded-lg text-[11px] font-semibold border cursor-pointer ${
                          item.isIgnored
                            ? "bg-emerald-50 text-emerald-700 border-emerald-200"
                            : "bg-slate-50 text-slate-600 border-slate-200 hover:bg-amber-50 hover:text-amber-700"
                        }`}
                      >
                        {item.isIgnored ? (
                          <>
                            <RotateCcw className="w-3 h-3" />
                            <span>Restore</span>
                          </>
                        ) : (
                          <>
                            <EyeOff className="w-3 h-3" />
                            <span>Ignore</span>
                          </>
                        )}
                      </button>

                      {item.isManuallyAdded && (
                        <button
                          type="button"
                          disabled={isLocked}
                          onClick={() => handleRemoveManualPunch(item.eventId)}
                          className="p-1.5 rounded-lg text-rose-500 hover:bg-rose-50 border border-transparent hover:border-rose-200 cursor-pointer"
                          title="Remove inserted punch"
                        >
                          <Trash2 className="w-3.5 h-3.5" />
                        </button>
                      )}
                    </div>
                  </div>
                ))
              )}
            </div>

            {/* Insert Missing Scan Footer */}
            <div className="p-3 bg-slate-50 border-t border-slate-200 flex flex-wrap items-center gap-2 text-xs">
              <span className="font-semibold text-slate-700 flex items-center gap-1">
                <Plus className="w-3.5 h-3.5 text-blue-600" />
                Insert Missing Scan:
              </span>
              <input
                type="datetime-local"
                disabled={isLocked}
                value={newPunchTs}
                onChange={(e) => setNewPunchTs(e.target.value)}
                className="px-2.5 py-1 rounded-lg border border-slate-300 font-mono text-xs bg-white"
              />
              <select
                disabled={isLocked}
                value={newPunchDir}
                onChange={(e) => setNewPunchDir(e.target.value as "IN" | "OUT")}
                className="px-2.5 py-1 rounded-lg border border-slate-300 font-semibold text-xs bg-white"
              >
                <option value="IN">IN</option>
                <option value="OUT">OUT</option>
              </select>
              <input
                type="text"
                disabled={isLocked}
                placeholder="Reason for manual punch..."
                value={newPunchNote}
                onChange={(e) => setNewPunchNote(e.target.value)}
                className="flex-1 min-w-[150px] px-2.5 py-1 rounded-lg border border-slate-300 text-xs bg-white"
              />
              <button
                type="button"
                disabled={isLocked || !newPunchTs}
                onClick={handleAddPunch}
                className="px-3 py-1 rounded-lg bg-blue-600 hover:bg-blue-700 text-white font-semibold text-xs cursor-pointer disabled:opacity-50"
              >
                Add to Timeline
              </button>
            </div>
          </div>

          {/* Step 2: Mid-Shift Gaps & Early Leave Authorization */}
          {displayedIntervals.length > 0 && (
            <div className="border border-slate-200 rounded-xl overflow-hidden">
              <div className="px-4 py-2.5 bg-slate-800 text-white text-xs font-bold">
                2. Authorize or Deduct Break Overruns, Mid-Shift Exits & Early Departures
              </div>
              <div className="divide-y divide-slate-100">
                {displayedIntervals.map((gap) => {
                  const activeDecision =
                    decisionsMap[gap.intervalId]?.decision ??
                    (gap.status === "ScheduledBreak" ? "ScheduledBreak" : gap.status)

                  return (
                    <div key={gap.intervalId} className="p-3.5 bg-white flex flex-col sm:flex-row sm:items-center justify-between gap-3 text-xs">
                      <div className="space-y-1">
                        <div className="flex items-center gap-2 flex-wrap">
                          <span className="font-mono font-bold text-slate-900">
                            {toLocalDateTimeInputValue(gap.exitTime).slice(11, 16)} →{" "}
                            {toLocalDateTimeInputValue(gap.returnTime).slice(11, 16)}
                          </span>
                          <span className="px-2 py-0.5 rounded-full text-[10px] font-bold bg-slate-100 text-slate-700 border border-slate-200">
                            {gap.kind}
                          </span>
                          <span className="text-slate-600 font-mono">
                            Total {gap.totalMinutes}m
                            {gap.scheduledBreakMinutes > 0 && ` • Paid Break ${gap.scheduledBreakMinutes}m`}
                            {gap.excessMinutes > 0 && (
                              <strong className="text-amber-700 ml-1">• Excess {gap.excessMinutes}m</strong>
                            )}
                          </span>
                        </div>
                      </div>

                      {gap.excessMinutes === 0 ? (
                        <span className="px-2.5 py-1 rounded-lg text-[11px] font-bold bg-emerald-50 text-emerald-700 border border-emerald-200 shrink-0">
                          {gap.status === "UnpaidBreak" ? "Unpaid Break" : "Paid Scheduled Break (0m Excess)"}
                        </span>
                      ) : (
                        <div className="flex items-center gap-1.5 shrink-0 flex-wrap">
                          {(["PendingReview", "AuthorizedPaid", "UnauthorizedUnpaid"] as const).map((opt) => (
                            <button
                              key={opt}
                              type="button"
                              disabled={isLocked}
                              onClick={() => handleIntervalDecision(gap.intervalId, opt)}
                              className={`px-2.5 py-1 rounded-lg text-[11px] font-semibold border cursor-pointer transition ${
                                activeDecision === opt
                                  ? opt === "AuthorizedPaid"
                                    ? "bg-emerald-600 text-white border-emerald-600"
                                    : opt === "UnauthorizedUnpaid"
                                    ? "bg-rose-600 text-white border-rose-600"
                                    : "bg-amber-500 text-white border-amber-500"
                                  : "bg-white text-slate-600 border-slate-300 hover:bg-slate-50"
                              }`}
                            >
                              {opt === "AuthorizedPaid"
                                ? "Authorize Paid"
                                : opt === "UnauthorizedUnpaid"
                                ? "Confirm Unpaid"
                                : "Pending Review"}
                            </button>
                          ))}
                        </div>
                      )}
                    </div>
                  )
                })}
              </div>
            </div>
          )}

          {/* Step 3: Special Overrides & Live Calculation Preview */}
          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            <div className="p-4 rounded-xl bg-slate-50 border border-slate-200 space-y-3 text-xs">
              <div className="font-bold text-slate-900">Day Resolution Mode &amp; Shift Flags</div>

              <fieldset className="space-y-2" aria-label="Day resolution mode">
                <legend className="text-[11px] font-semibold uppercase tracking-wider text-slate-600 mb-1">
                  Day Resolution Mode
                </legend>
                <label className="flex items-start gap-2 cursor-pointer text-slate-800">
                  <input
                    type="radio"
                    name="day-resolution-mode"
                    disabled={isLocked}
                    checked={!markPresentWithStdHours && !markDayAbsent}
                    onChange={() => {
                      setMarkPresentWithStdHours(false)
                      setMarkDayAbsent(false)
                      handleRunPreview(timelinePunches, intervalDecisionsList, false, false, approveNightShift, approveOvertime)
                    }}
                    className="mt-0.5 border-slate-300 text-blue-600 focus:ring-blue-600"
                  />
                  <span>
                    <span className="font-semibold block">Calculate from Punch Timeline</span>
                    <span className="text-[11px] text-slate-500">Uses reconstructed scans from shift start, scheduled break &amp; shift cap</span>
                  </span>
                </label>

                <label className="flex items-start gap-2 cursor-pointer text-slate-800">
                  <input
                    type="radio"
                    name="day-resolution-mode"
                    disabled={isLocked}
                    checked={markPresentWithStdHours && !markDayAbsent}
                    onChange={() => {
                      setMarkPresentWithStdHours(true)
                      setMarkDayAbsent(false)
                      setApproveOvertime(false)
                      handleRunPreview(timelinePunches, intervalDecisionsList, true, false, approveNightShift, false)
                    }}
                    className="mt-0.5 border-slate-300 text-blue-600 focus:ring-blue-600"
                  />
                  <span>
                    <span className="font-semibold block">Mark Present with Full Standard Shift Hours</span>
                    <span className="text-[11px] text-slate-500">Grants full shift hours without overtime</span>
                  </span>
                </label>

                <label className="flex items-start gap-2 cursor-pointer text-rose-800">
                  <input
                    type="radio"
                    name="day-resolution-mode"
                    disabled={isLocked}
                    checked={markDayAbsent}
                    onChange={() => {
                      setMarkPresentWithStdHours(false)
                      setMarkDayAbsent(true)
                      setApproveOvertime(false)
                      handleRunPreview(timelinePunches, intervalDecisionsList, false, true, approveNightShift, false)
                    }}
                    className="mt-0.5 border-slate-300 text-rose-600 focus:ring-rose-600"
                  />
                  <span>
                    <span className="font-semibold block">Day Shift Absent (Deduct Scheduled Day)</span>
                    <span className="text-[11px] text-rose-700/80">
                      Ignores day scans unless Night Shift is checked below for skipped-day / worked-night duty
                    </span>
                  </span>
                </label>
              </fieldset>

              <div className="pt-2.5 border-t border-slate-200 space-y-2">
                <div className="text-[11px] font-semibold uppercase tracking-wider text-slate-600">
                  Shift &amp; Overtime Multipliers
                </div>
                <label className="flex items-center gap-2 cursor-pointer text-slate-800">
                  <input
                    type="checkbox"
                    disabled={isLocked}
                    checked={approveNightShift}
                    onChange={(e) => {
                      const checked = e.target.checked
                      setApproveNightShift(checked)
                      handleRunPreview(timelinePunches, intervalDecisionsList, markPresentWithStdHours, markDayAbsent, checked, approveOvertime)
                    }}
                    className="rounded border-slate-300 text-indigo-600 focus:ring-indigo-600"
                  />
                  <Moon className="w-3.5 h-3.5 text-indigo-600" />
                  <span className="font-medium">
                    {markDayAbsent
                      ? `Count Night Shift Separately (${multiplier}×) — keeps Day Absent (-1d)`
                      : `Count as Night Shift (${multiplier}× multiplier)`}
                  </span>
                </label>

                {approveNightShift && (
                  <div className="pl-6 flex items-center gap-2">
                    <span className="text-[11px] text-slate-600">Multiplier:</span>
                    <select
                      disabled={isLocked}
                      value={multiplier}
                      onChange={(e) => {
                        const nextMul = Number(e.target.value)
                        setMultiplier(nextMul)
                        handleRunPreview(timelinePunches, intervalDecisionsList, markPresentWithStdHours, markDayAbsent, approveNightShift, approveOvertime, nextMul)
                      }}
                      className="px-2 py-1 rounded-lg border border-indigo-200 bg-white font-mono text-xs"
                    >
                      <option value={1.5}>1.5× (Standard)</option>
                      <option value={2.0}>2.0× (Double)</option>
                      <option value={1.0}>1.0× (Base Flat)</option>
                    </select>
                  </div>
                )}

                <label
                  className={`flex items-center gap-2 ${
                    isLocked || markPresentWithStdHours || markDayAbsent
                      ? "opacity-50 cursor-not-allowed text-slate-500"
                      : "cursor-pointer text-slate-800"
                  }`}
                >
                  <input
                    type="checkbox"
                    disabled={isLocked || markPresentWithStdHours || markDayAbsent}
                    checked={approveOvertime}
                    onChange={(e) => {
                      const checked = e.target.checked
                      setApproveOvertime(checked)
                      handleRunPreview(timelinePunches, intervalDecisionsList, markPresentWithStdHours, markDayAbsent, approveNightShift, checked)
                    }}
                    className="rounded border-slate-300 text-emerald-600 focus:ring-emerald-600"
                  />
                  <Sparkles className="w-3.5 h-3.5 text-emerald-600" />
                  <span className="font-medium">Approve Calculated Overtime</span>
                </label>
              </div>
            </div>

            {/* Live Preview Strip */}
            <div className="p-4 rounded-xl bg-blue-50/60 border border-blue-200 space-y-3 text-xs">
              <div className="flex items-center justify-between">
                <span className="font-bold text-blue-950 flex items-center gap-1.5">
                  <Calculator className="w-4 h-4 text-blue-600" />
                  Recalculation Preview
                </span>
                <button
                  type="button"
                  disabled={previewMutation.isPending}
                  onClick={() => handleRunPreview()}
                  className="px-2.5 py-1 rounded-lg bg-blue-600 hover:bg-blue-700 text-white font-semibold text-[11px] cursor-pointer disabled:opacity-50"
                >
                  {previewMutation.isPending ? "Calculating..." : "Recalculate Preview"}
                </button>
              </div>

              {previewError ? (
                <div className="p-2.5 rounded-lg bg-rose-100 border border-rose-300 text-rose-800 text-[11px] font-medium">
                  {previewError}
                </div>
              ) : (
                <div className="grid grid-cols-2 gap-2 font-mono text-[11px]">
                  <div className="bg-white p-2 rounded-lg border border-blue-100">
                    <span className="text-slate-500 block font-sans">Worked / Paid Break</span>
                    <strong className="text-slate-900">
                      {formatDuration(preview?.workedMinutes ?? att?.workedMinutes ?? exception.workedMinutes ?? 0)}
                    </strong>
                    <span className="text-emerald-700 ml-1">
                      (+{preview?.paidBreakMinutes ?? att?.paidBreakMinutes ?? exception.paidBreakMinutes ?? 0}m brk)
                    </span>
                  </div>
                  <div className="bg-white p-2 rounded-lg border border-blue-100">
                    <span className="text-slate-500 block font-sans">Payable / Overtime</span>
                    {markDayAbsent && approveNightShift ? (
                      <span className="text-[11px] font-semibold text-indigo-700">
                        Day Absent (-1d) &bull; Night @ {multiplier}×
                      </span>
                    ) : (
                      <>
                        <strong className="text-blue-700">
                          {formatDuration(preview?.payableMinutes ?? att?.payableMinutes ?? exception.payableMinutes ?? 0)}
                        </strong>
                        <span className="text-emerald-700 ml-1">
                          (OT +{preview?.overtimeMinutes ?? att?.overtimeMinutes ?? 0}m)
                        </span>
                      </>
                    )}
                  </div>
                  <div className="bg-white p-2 rounded-lg border border-rose-100">
                    <span className="text-slate-500 block font-sans">Unauthorized Unpaid</span>
                    <strong className="text-rose-700">
                      {preview?.unauthorizedAbsenceMinutes ?? att?.unauthorizedAbsenceMinutes ?? exception.unauthorizedAbsenceMinutes ?? 0}m
                    </strong>
                    <span className="text-slate-500 ml-1">
                      (Late: {preview?.lateMinutes ?? att?.lateMinutes ?? exception.lateMinutes ?? 0}m)
                    </span>
                  </div>
                  <div className="bg-white p-2 rounded-lg border border-rose-100">
                    <span className="text-slate-500 block font-sans">Est. Absence Deduction</span>
                    <strong className="text-rose-700">
                      Rs.{" "}
                      {(
                        preview?.estimatedUnauthorizedDeduction ??
                        Math.round(
                          (att?.unauthorizedAbsenceMinutes ?? exception.unauthorizedAbsenceMinutes ?? 0) * minuteRate
                        )
                      ).toLocaleString()}
                    </strong>
                  </div>
                </div>
              )}
            </div>
          </div>

          {/* Resolution / Audit Reason */}
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">
              HR Audit Reason / Notes <span className="text-rose-500">*</span>
            </label>
            <textarea
              required
              rows={2}
              disabled={isLocked}
              placeholder="e.g., Inserted missing 14:00 check-out scan and confirmed unpaid exit, or Authorized medical break overrun..."
              value={notes}
              onChange={(e) => setNotes(e.target.value)}
              className="w-full text-xs rounded-xl border border-slate-200 px-3 py-2 text-slate-800 placeholder-slate-400 focus:outline-hidden focus:ring-2 focus:ring-blue-500"
            />
          </div>

          {/* Actions */}
          <div className="flex items-center justify-end gap-2.5 pt-3 border-t border-slate-100">
            <button
              type="button"
              onClick={onClose}
              className="px-4 py-2 rounded-xl text-slate-600 hover:bg-slate-100 text-xs font-semibold transition-colors cursor-pointer"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={resolveMutation.isPending || isLocked || Boolean(previewError)}
              className="inline-flex items-center gap-1.5 px-5 py-2.5 rounded-xl bg-amber-600 hover:bg-amber-700 text-white font-semibold text-xs shadow-md shadow-amber-100 transition-all disabled:opacity-50 cursor-pointer"
            >
              <CheckCircle2 className="w-4 h-4" />
              <span>{resolveMutation.isPending ? "Saving..." : "Confirm & Save Timeline"}</span>
            </button>
          </div>
        </form>
      </div>
    </div>
  )
}
