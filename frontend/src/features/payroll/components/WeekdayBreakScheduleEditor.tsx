import { useId, useState } from "react"
import { CalendarDays, Clock, Plus, X, Ban } from "lucide-react"
import { formatTime12h } from "@/lib/time-format"
import type { DayBreakScheduleItem, WeekdayIndex } from "@/types/biometric-attendance.types"

const WEEKDAYS: { day: WeekdayIndex; short: string; full: string }[] = [
  { day: 1, short: "Mon", full: "Monday" },
  { day: 2, short: "Tue", full: "Tuesday" },
  { day: 3, short: "Wed", full: "Wednesday" },
  { day: 4, short: "Thu", full: "Thursday" },
  { day: 5, short: "Fri", full: "Friday" },
  { day: 6, short: "Sat", full: "Saturday" },
  { day: 0, short: "Sun", full: "Sunday" },
]

function toBackendTime(timeValue: string): string {
  return timeValue.length === 5 ? `${timeValue}:00` : timeValue
}

interface WeekdayBreakScheduleEditorProps {
  value: DayBreakScheduleItem[]
  onChange: (items: DayBreakScheduleItem[]) => void
  defaultIsPaid?: boolean
  helperNote?: string
}

export function WeekdayBreakScheduleEditor({
  value,
  onChange,
  defaultIsPaid = true,
  helperNote = "Override break timings for specific weekdays (e.g., longer Friday break or different schedule on Mon–Thu & Sat).",
}: WeekdayBreakScheduleEditorProps) {
  const baseId = useId()
  const [selectedDays, setSelectedDays] = useState<WeekdayIndex[]>([5]) // Default Fri ready for quick override
  const [draftStart, setDraftStart] = useState("13:00")
  const [draftEnd, setDraftEnd] = useState("14:30")
  const [draftPaid, setDraftPaid] = useState(defaultIsPaid)
  const [draftNoBreak, setDraftNoBreak] = useState(false)

  const toggleDay = (day: WeekdayIndex) => {
    setSelectedDays((prev) =>
      prev.includes(day) ? prev.filter((d) => d !== day) : [...prev, day]
    )
  }

  const selectPreset = (days: WeekdayIndex[]) => {
    setSelectedDays(days)
  }

  const canApply =
    selectedDays.length > 0 &&
    (draftNoBreak || (Boolean(draftStart) && Boolean(draftEnd) && draftStart !== draftEnd))

  const handleApply = () => {
    if (!canApply) return
    const nextMap = new Map<WeekdayIndex, DayBreakScheduleItem>(
      value.map((item) => [item.dayOfWeek, item])
    )
    for (const day of selectedDays) {
      nextMap.set(day, {
        dayOfWeek: day,
        breakStart: draftNoBreak ? null : toBackendTime(draftStart),
        breakEnd: draftNoBreak ? null : toBackendTime(draftEnd),
        isBreakPaid: draftNoBreak ? null : draftPaid,
        noBreak: draftNoBreak,
      })
    }

    const ordered = WEEKDAYS.map((w) => nextMap.get(w.day)).filter(
      (item): item is DayBreakScheduleItem => Boolean(item)
    )
    onChange(ordered)
  }

  const handleRemoveDay = (day: WeekdayIndex) => {
    onChange(value.filter((item) => item.dayOfWeek !== day))
  }

  const dayMap = new Map<WeekdayIndex, DayBreakScheduleItem>(
    value.map((item) => [item.dayOfWeek, item])
  )

  return (
    <div className="pt-3 border-t border-sky-200/80 space-y-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="flex items-center gap-1.5 text-xs font-semibold text-slate-900">
          <CalendarDays className="w-3.5 h-3.5 text-blue-600" />
          <span>Day-of-Week Break Overrides</span>
        </div>
        {value.length > 0 && (
          <button
            type="button"
            onClick={() => onChange([])}
            className="text-[11px] font-semibold text-rose-700 hover:text-rose-800 hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 rounded px-1 cursor-pointer"
          >
            Clear All ({value.length})
          </button>
        )}
      </div>

      <p className="text-[11px] text-slate-600 leading-relaxed">{helperNote}</p>

      {/* Quick Presets */}
      <div className="flex flex-wrap items-center gap-1.5">
        <span className="text-[11px] font-medium text-slate-700 mr-1">Quick select:</span>
        {[
          { label: "Mon–Thu & Sat", days: [1, 2, 3, 4, 6] as WeekdayIndex[] },
          { label: "Fri Only", days: [5] as WeekdayIndex[] },
          { label: "Mon–Sat", days: [1, 2, 3, 4, 5, 6] as WeekdayIndex[] },
          { label: "Sun", days: [0] as WeekdayIndex[] },
        ].map((preset) => (
          <button
            key={preset.label}
            type="button"
            onClick={() => selectPreset(preset.days)}
            className="px-2 py-1 rounded-md text-[11px] font-medium bg-white border border-slate-300 text-slate-800 hover:bg-slate-100 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 cursor-pointer transition-colors"
          >
            {preset.label}
          </button>
        ))}
      </div>

      {/* Multi-select Weekday Toggles */}
      <div
        role="group"
        aria-label="Select weekdays for break override"
        className="grid grid-cols-7 gap-1.5"
      >
        {WEEKDAYS.map((w) => {
          const isSelected = selectedDays.includes(w.day)
          const hasOverride = dayMap.has(w.day)
          return (
            <button
              key={w.day}
              type="button"
              aria-pressed={isSelected}
              title={w.full}
              onClick={() => toggleDay(w.day)}
              className={`relative min-h-[34px] px-1.5 py-1.5 rounded-lg text-xs font-semibold border transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 cursor-pointer ${
                isSelected
                  ? "bg-blue-600 text-white border-blue-600 shadow-2xs"
                  : hasOverride
                    ? "bg-white text-blue-800 border-blue-300 hover:bg-blue-50"
                    : "bg-white text-slate-800 border-slate-300 hover:bg-slate-50"
              }`}
            >
              <span>{w.short}</span>
              {hasOverride && !isSelected && (
                <span
                  className="absolute top-1 right-1 h-1.5 w-1.5 rounded-full bg-blue-600"
                  aria-hidden="true"
                />
              )}
            </button>
          )
        })}
      </div>

      {/* Time & Policy Controls for Selected Days */}
      <div className="p-2.5 rounded-lg bg-white border border-slate-200 space-y-2.5">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <label
            htmlFor={`${baseId}-no-break`}
            className="inline-flex items-center gap-2 text-xs font-medium text-slate-800 cursor-pointer"
          >
            <input
              id={`${baseId}-no-break`}
              type="checkbox"
              checked={draftNoBreak}
              onChange={(e) => setDraftNoBreak(e.target.checked)}
              className="rounded border-slate-300 text-blue-600 focus:ring-blue-600"
            />
            <span>No Scheduled Break on selected day(s)</span>
          </label>
        </div>

        {!draftNoBreak && (
          <div className="grid grid-cols-1 sm:grid-cols-3 gap-2.5 items-end">
            <div>
              <label
                htmlFor={`${baseId}-start`}
                className="block text-[11px] font-semibold text-slate-700 mb-1"
              >
                Break Start
              </label>
              <input
                id={`${baseId}-start`}
                type="time"
                value={draftStart}
                onChange={(e) => setDraftStart(e.target.value)}
                className="w-full px-2.5 py-1.5 text-xs font-mono border border-slate-300 rounded-lg bg-white text-slate-900 focus:outline-none focus:ring-2 focus:ring-blue-600"
              />
            </div>
            <div>
              <label
                htmlFor={`${baseId}-end`}
                className="block text-[11px] font-semibold text-slate-700 mb-1"
              >
                Break End
              </label>
              <input
                id={`${baseId}-end`}
                type="time"
                value={draftEnd}
                onChange={(e) => setDraftEnd(e.target.value)}
                className="w-full px-2.5 py-1.5 text-xs font-mono border border-slate-300 rounded-lg bg-white text-slate-900 focus:outline-none focus:ring-2 focus:ring-blue-600"
              />
            </div>
            <label
              htmlFor={`${baseId}-paid`}
              className="flex items-center gap-2 pb-1.5 cursor-pointer text-xs font-medium text-slate-800"
            >
              <input
                id={`${baseId}-paid`}
                type="checkbox"
                checked={draftPaid}
                onChange={(e) => setDraftPaid(e.target.checked)}
                className="rounded border-slate-300 text-blue-600 focus:ring-blue-600"
              />
              <span>Paid Break</span>
            </label>
          </div>
        )}

        <div className="flex items-center justify-between gap-2 pt-1">
          {!draftNoBreak && draftStart && draftEnd && draftStart === draftEnd ? (
            <span className="text-[11px] font-medium text-rose-700">
              Start and end time must differ.
            </span>
          ) : (
            <span className="text-[11px] text-slate-600">
              {selectedDays.length > 0
                ? `Target: ${WEEKDAYS.filter((w) => selectedDays.includes(w.day))
                    .map((w) => w.short)
                    .join(", ")}`
                : "Select at least one weekday above."}
            </span>
          )}
          <button
            type="button"
            disabled={!canApply}
            onClick={handleApply}
            className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg bg-slate-900 text-white text-xs font-semibold hover:bg-slate-800 disabled:opacity-45 disabled:cursor-not-allowed focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 cursor-pointer transition-colors"
          >
            <Plus className="w-3.5 h-3.5" />
            <span>Apply to Selected</span>
          </button>
        </div>
      </div>

      {/* Configured Day Overrides List */}
      {value.length > 0 && (
        <div className="flex flex-wrap gap-1.5">
          {WEEKDAYS.filter((w) => dayMap.has(w.day)).map((w) => {
            const rule = dayMap.get(w.day)!
            return (
              <div
                key={w.day}
                className="inline-flex items-center gap-1.5 pl-2.5 pr-1.5 py-1 rounded-lg bg-white border border-slate-300 text-[11px] text-slate-900 shadow-2xs"
              >
                <span className="font-bold text-blue-700">{w.short}</span>
                {rule.noBreak ? (
                  <span className="inline-flex items-center gap-1 text-slate-700">
                    <Ban className="w-3 h-3 text-slate-500" />
                    No Break
                  </span>
                ) : (
                  <span className="inline-flex items-center gap-1 font-mono text-slate-800">
                    <Clock className="w-3 h-3 text-slate-500" />
                    {formatTime12h(rule.breakStart) || "—"}–{formatTime12h(rule.breakEnd) || "—"}
                    <span className="font-sans text-[10px] font-semibold px-1.5 py-0.5 rounded bg-sky-50 text-sky-800 border border-sky-200">
                      {(rule.isBreakPaid ?? defaultIsPaid) ? "Paid" : "Unpaid"}
                    </span>
                  </span>
                )}
                <button
                  type="button"
                  aria-label={`Remove ${w.full} break override`}
                  onClick={() => handleRemoveDay(w.day)}
                  className="p-0.5 rounded text-slate-500 hover:text-rose-700 hover:bg-rose-50 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 cursor-pointer"
                >
                  <X className="w-3 h-3" />
                </button>
              </div>
            )
          })}
        </div>
      )}
    </div>
  )
}
