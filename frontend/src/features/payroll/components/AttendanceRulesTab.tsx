import React, { useState, useEffect } from "react"
import {
  Clock,
  ShieldAlert,
  Sliders,
  Save,
  RotateCcw,
  Info,
  CheckCircle2,
  Calendar,
  AlertTriangle,
  Zap,
} from "lucide-react"
import { useAttendanceRules, useUpdateAttendanceRules } from "../hooks/useAttendanceRules"
import {
  AbsenceHandlingMode,
  GraceDeductionMode,
  type UpdateAttendanceRulesRequest,
} from "@/types/biometric-attendance.types"
import { WeekdayBreakScheduleEditor } from "./WeekdayBreakScheduleEditor"

export default function AttendanceRulesTab() {
  const { data: rules, isLoading, isError, refetch } = useAttendanceRules()
  const updateMutation = useUpdateAttendanceRules()

  const [formData, setFormData] = useState<UpdateAttendanceRulesRequest>({
    graceLateMinutes: 10,
    graceMode: GraceDeductionMode.DeductAllFromStart,
    duplicateScanWindowSeconds: 60,
    maxShiftHours: 14,
    overtimeThresholdMinutes: 15,
    morningCutoffTime: "12:00",
    eveningCutoffTime: "16:00",
    defaultEarlyArrivalMarginMinutes: 120,
    defaultLateArrivalMarginMinutes: 120,
    defaultEarlyDepartureMarginMinutes: 120,
    defaultMaxOvertimeMarginMinutes: 360,
    deviceGapThresholdPercentage: 50,
    defaultBreakStart: null,
    defaultBreakEnd: null,
    defaultIsBreakPaid: true,
    defaultBreakByDay: [],
    midShiftAbsencePolicy: AbsenceHandlingMode.RequireHrReview,
    earlyLeavePolicy: AbsenceHandlingMode.RequireHrReview,
    minWorkSessionMinutes: 10,
    livePollCurrentMonthOnly: true,
    livePollLookbackDays: 3,
  })

  useEffect(() => {
    if (rules) {
      setFormData({
        graceLateMinutes: rules.graceLateMinutes ?? 10,
        graceMode: rules.graceMode ?? GraceDeductionMode.DeductAllFromStart,
        duplicateScanWindowSeconds: rules.duplicateScanWindowSeconds ?? 60,
        maxShiftHours: rules.maxShiftHours ?? 14,
        overtimeThresholdMinutes: rules.overtimeThresholdMinutes ?? 15,
        morningCutoffTime: rules.morningCutoffTime ? rules.morningCutoffTime.slice(0, 5) : "12:00",
        eveningCutoffTime: rules.eveningCutoffTime ? rules.eveningCutoffTime.slice(0, 5) : "16:00",
        defaultEarlyArrivalMarginMinutes: rules.defaultEarlyArrivalMarginMinutes ?? 120,
        defaultLateArrivalMarginMinutes: rules.defaultLateArrivalMarginMinutes ?? 120,
        defaultEarlyDepartureMarginMinutes: rules.defaultEarlyDepartureMarginMinutes ?? 120,
        defaultMaxOvertimeMarginMinutes: rules.defaultMaxOvertimeMarginMinutes ?? 360,
        deviceGapThresholdPercentage: rules.deviceGapThresholdPercentage ?? 50,
        defaultBreakStart: rules.defaultBreakStart ? rules.defaultBreakStart.slice(0, 5) : null,
        defaultBreakEnd: rules.defaultBreakEnd ? rules.defaultBreakEnd.slice(0, 5) : null,
        defaultIsBreakPaid: rules.defaultIsBreakPaid ?? true,
        defaultBreakByDay: rules.defaultBreakByDay ?? [],
        midShiftAbsencePolicy: rules.midShiftAbsencePolicy ?? AbsenceHandlingMode.RequireHrReview,
        earlyLeavePolicy: rules.earlyLeavePolicy ?? AbsenceHandlingMode.RequireHrReview,
        minWorkSessionMinutes: rules.minWorkSessionMinutes ?? 10,
        livePollCurrentMonthOnly: rules.livePollCurrentMonthOnly ?? true,
        livePollLookbackDays: rules.livePollLookbackDays ?? 3,
      })
    }
  }, [rules])

  const handleResetToDefaults = () => {
    setFormData({
      graceLateMinutes: 10,
      graceMode: GraceDeductionMode.DeductAllFromStart,
      duplicateScanWindowSeconds: 60,
      maxShiftHours: 14,
      overtimeThresholdMinutes: 15,
      morningCutoffTime: "12:00",
      eveningCutoffTime: "16:00",
      defaultEarlyArrivalMarginMinutes: 120,
      defaultLateArrivalMarginMinutes: 120,
      defaultEarlyDepartureMarginMinutes: 120,
      defaultMaxOvertimeMarginMinutes: 360,
      deviceGapThresholdPercentage: 50,
      defaultBreakStart: null,
      defaultBreakEnd: null,
      defaultIsBreakPaid: true,
      defaultBreakByDay: [],
      midShiftAbsencePolicy: AbsenceHandlingMode.RequireHrReview,
      earlyLeavePolicy: AbsenceHandlingMode.RequireHrReview,
      minWorkSessionMinutes: 10,
      livePollCurrentMonthOnly: true,
      livePollLookbackDays: 3,
    })
  }

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault()
    // Append seconds for backend TimeOnly parser if needed
    const morningFormatted = formData.morningCutoffTime.length === 5 ? `${formData.morningCutoffTime}:00` : formData.morningCutoffTime
    const eveningFormatted = formData.eveningCutoffTime.length === 5 ? `${formData.eveningCutoffTime}:00` : formData.eveningCutoffTime
    const breakStartFormatted =
      formData.defaultBreakStart && formData.defaultBreakStart.trim().length > 0
        ? formData.defaultBreakStart.length === 5
          ? `${formData.defaultBreakStart}:00`
          : formData.defaultBreakStart
        : null
    const breakEndFormatted =
      formData.defaultBreakEnd && formData.defaultBreakEnd.trim().length > 0
        ? formData.defaultBreakEnd.length === 5
          ? `${formData.defaultBreakEnd}:00`
          : formData.defaultBreakEnd
        : null

    updateMutation.mutate({
      ...formData,
      morningCutoffTime: morningFormatted,
      eveningCutoffTime: eveningFormatted,
      defaultBreakStart: breakStartFormatted,
      defaultBreakEnd: breakEndFormatted,
    })
  }

  if (isLoading) {
    return (
      <div className="bg-white border border-slate-200 rounded-xl p-12 text-center shadow-xs">
        <div className="animate-spin rounded-full h-8 w-8 border-b-2 border-blue-600 mx-auto mb-4" />
        <p className="text-sm font-medium text-slate-600">Loading attendance pairing rules & policies...</p>
      </div>
    )
  }

  if (isError) {
    return (
      <div className="bg-white border border-red-200 rounded-xl p-8 text-center shadow-xs">
        <AlertTriangle className="w-10 h-10 text-red-500 mx-auto mb-3" />
        <h3 className="text-base font-semibold text-slate-900 mb-1">Failed to load attendance rules</h3>
        <p className="text-sm text-slate-500 mb-4">An error occurred while communicating with the payroll service.</p>
        <button
          onClick={() => refetch()}
          className="px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white text-sm font-semibold rounded-lg cursor-pointer transition-colors"
        >
          Retry
        </button>
      </div>
    )
  }

  return (
    <form onSubmit={handleSubmit} className="space-y-6">
      {/* Header Banner */}
      <div className="bg-white border border-slate-200 rounded-xl p-6 shadow-xs flex flex-col md:flex-row md:items-center justify-between gap-4">
        <div>
          <div className="flex items-center gap-2 mb-1">
            <span className="p-2 rounded-lg bg-blue-50 text-blue-600 border border-blue-100">
              <Sliders className="w-5 h-5" />
            </span>
            <h2 className="text-lg font-bold text-slate-900">Company Attendance Pairing Rules</h2>
          </div>
          <p className="text-xs text-slate-500 max-w-2xl">
            Configure global shift pairing boundaries, biometric duplicate filtering, late arrival grace deduction modes,
            and automated device gap detection. Individual shifts and roster assignments can inherit or override these settings.
          </p>
        </div>

        {/* Audit Details */}
        {rules?.updatedAt && (
          <div className="flex items-center gap-2 text-xs bg-slate-50 border border-slate-200 text-slate-600 px-3 py-2 rounded-lg">
            <CheckCircle2 className="w-4 h-4 text-emerald-600 shrink-0" />
            <div>
              <span className="font-semibold text-slate-700">Last Updated:</span>{" "}
              {new Date(rules.updatedAt).toLocaleString(undefined, {
                year: "numeric",
                month: "short",
                day: "numeric",
                hour: "2-digit",
                minute: "2-digit",
              })}{" "}
              {rules.updatedBy && <span className="text-slate-400">by {rules.updatedBy}</span>}
            </div>
          </div>
        )}
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        {/* Section 1: Lateness & Grace Policy */}
        <div className="bg-white border border-slate-200 rounded-xl p-6 shadow-xs flex flex-col justify-between">
          <div>
            <div className="flex items-center gap-2 mb-4">
              <Clock className="w-5 h-5 text-blue-600" />
              <h3 className="text-base font-bold text-slate-900">Late Arrival Grace Period</h3>
            </div>

            <div className="space-y-5">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1.5">
                  Default Grace Period (Minutes)
                </label>
                <div className="flex items-center gap-3">
                  <input
                    type="number"
                    min={0}
                    max={120}
                    value={formData.graceLateMinutes}
                    onChange={(e) => setFormData({ ...formData, graceLateMinutes: Number(e.target.value) })}
                    className="w-32 px-3 py-2 text-sm bg-white border border-slate-300 rounded-lg font-semibold text-slate-900 focus:outline-none focus:ring-2 focus:ring-blue-600 focus:border-transparent"
                  />
                  <span className="text-xs text-slate-500">
                    Minutes allowed after shift start before lateness starts counting (0 = zero tolerance).
                  </span>
                </div>
              </div>

              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-2">
                  Grace Deduction Mode
                </label>
                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                  <label
                    className={`flex items-start gap-3 p-3.5 rounded-xl border cursor-pointer transition-all ${
                      formData.graceMode === GraceDeductionMode.DeductAllFromStart
                        ? "border-blue-600 bg-blue-50/50 ring-1 ring-blue-600"
                        : "border-slate-200 hover:bg-slate-50"
                    }`}
                  >
                    <input
                      type="radio"
                      name="graceMode"
                      value={GraceDeductionMode.DeductAllFromStart}
                      checked={formData.graceMode === GraceDeductionMode.DeductAllFromStart}
                      onChange={() => setFormData({ ...formData, graceMode: GraceDeductionMode.DeductAllFromStart })}
                      className="mt-0.5 text-blue-600 focus:ring-blue-500"
                    />
                    <div>
                      <div className="text-xs font-bold text-slate-900">Deduct All From Start</div>
                      <div className="text-[11px] text-slate-500 mt-0.5">
                        If employee exceeds 10m grace (e.g. 11m), the entire 11 minutes are deducted from work time.
                      </div>
                    </div>
                  </label>

                  <label
                    className={`flex items-start gap-3 p-3.5 rounded-xl border cursor-pointer transition-all ${
                      formData.graceMode === GraceDeductionMode.DeductExcessPastGrace
                        ? "border-blue-600 bg-blue-50/50 ring-1 ring-blue-600"
                        : "border-slate-200 hover:bg-slate-50"
                    }`}
                  >
                    <input
                      type="radio"
                      name="graceMode"
                      value={GraceDeductionMode.DeductExcessPastGrace}
                      checked={formData.graceMode === GraceDeductionMode.DeductExcessPastGrace}
                      onChange={() => setFormData({ ...formData, graceMode: GraceDeductionMode.DeductExcessPastGrace })}
                      className="mt-0.5 text-blue-600 focus:ring-blue-500"
                    />
                    <div>
                      <div className="text-xs font-bold text-slate-900">Deduct Excess Past Grace</div>
                      <div className="text-[11px] text-slate-500 mt-0.5">
                        Only minutes beyond the grace are deducted (e.g. arriving 13m on 10m grace deducts 3m).
                      </div>
                    </div>
                  </label>
                </div>
              </div>
            </div>
          </div>

          <div className="mt-6 pt-4 border-t border-slate-100 flex items-center gap-2 text-[11px] text-slate-500">
            <Info className="w-4 h-4 text-blue-500 shrink-0" />
            <span>Lone evening punches give 0 late minutes and flag MISSING_CHECKIN for review.</span>
          </div>
        </div>

        {/* Section 2: Biometric Deduplication & Span */}
        <div className="bg-white border border-slate-200 rounded-xl p-6 shadow-xs flex flex-col justify-between">
          <div>
            <div className="flex items-center gap-2 mb-4">
              <Zap className="w-5 h-5 text-amber-600" />
              <h3 className="text-base font-bold text-slate-900">Biometric Scan & Shift Span</h3>
            </div>

            <div className="space-y-5">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1.5">
                  Rapid Duplicate Filter Window (Seconds)
                </label>
                <div className="flex items-center gap-3">
                  <input
                    type="number"
                    min={5}
                    max={300}
                    value={formData.duplicateScanWindowSeconds}
                    onChange={(e) => setFormData({ ...formData, duplicateScanWindowSeconds: Number(e.target.value) })}
                    className="w-32 px-3 py-2 text-sm bg-white border border-slate-300 rounded-lg font-semibold text-slate-900 focus:outline-none focus:ring-2 focus:ring-blue-600 focus:border-transparent"
                  />
                  <span className="text-xs text-slate-500">
                    Collapse repeated machine punches within this threshold (default: 60s).
                  </span>
                </div>
              </div>

              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1.5">
                  Max Shift Hours for Overnight Pairing (Hours)
                </label>
                <div className="flex items-center gap-3">
                  <input
                    type="number"
                    min={6}
                    max={24}
                    value={formData.maxShiftHours}
                    onChange={(e) => setFormData({ ...formData, maxShiftHours: Number(e.target.value) })}
                    className="w-32 px-3 py-2 text-sm bg-white border border-slate-300 rounded-lg font-semibold text-slate-900 focus:outline-none focus:ring-2 focus:ring-blue-600 focus:border-transparent"
                  />
                  <span className="text-xs text-slate-500">
                    Maximum time span allowed for pairing unassigned evening punches across midnight (default: 14h).
                  </span>
                </div>
              </div>

              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1.5">
                  Overtime Eligibility Threshold (Minutes)
                </label>
                <div className="flex items-center gap-3">
                  <input
                    type="number"
                    min={0}
                    max={120}
                    value={formData.overtimeThresholdMinutes}
                    onChange={(e) => setFormData({ ...formData, overtimeThresholdMinutes: Number(e.target.value) })}
                    className="w-32 px-3 py-2 text-sm bg-white border border-slate-300 rounded-lg font-semibold text-slate-900 focus:outline-none focus:ring-2 focus:ring-blue-600 focus:border-transparent"
                  />
                  <span className="text-xs text-slate-500">
                    Minimum extra duration past shift end before overtime begins accumulating (default: 15m).
                  </span>
                </div>
              </div>
            </div>
          </div>

          <div className="mt-6 pt-4 border-t border-slate-100 flex items-center gap-2 text-[11px] text-slate-500">
            <Info className="w-4 h-4 text-amber-500 shrink-0" />
            <span>Scheduled night rosters use their own shift duration plus overtime threshold.</span>
          </div>
        </div>

        {/* Section 3: Shift Cutoff Windows & Dynamic Punch Windows */}
        <div className="bg-white border border-slate-200 rounded-xl p-6 shadow-xs flex flex-col justify-between">
          <div>
            <div className="flex items-center gap-2 mb-4">
              <Calendar className="w-5 h-5 text-indigo-600" />
              <div>
                <h3 className="text-base font-bold text-slate-900">Dynamic Punch Windows (Shift-Relative)</h3>
                <p className="text-[11px] text-slate-500">Company-wide fallback acceptance margins. Shifts anchor punch pairings dynamically without static cutoffs.</p>
              </div>
            </div>

            <div className="space-y-4">
              {/* Dynamic Margins */}
              <div className="grid grid-cols-2 gap-3 p-3 bg-slate-50/70 rounded-xl border border-slate-200/60">
                <div>
                  <label className="block text-[11px] font-semibold text-slate-700 mb-1">
                    Default Early Arrival (Mins)
                  </label>
                  <input
                    type="number"
                    min={30}
                    max={360}
                    value={formData.defaultEarlyArrivalMarginMinutes}
                    onChange={(e) => setFormData({ ...formData, defaultEarlyArrivalMarginMinutes: Number(e.target.value) })}
                    className="w-full px-2.5 py-1.5 text-xs bg-white border border-slate-300 rounded-lg font-semibold text-slate-900 focus:outline-none focus:ring-2 focus:ring-blue-600 focus:border-transparent"
                  />
                  <span className="text-[10px] text-slate-400">In up to {formData.defaultEarlyArrivalMarginMinutes}m early</span>
                </div>

                <div>
                  <label className="block text-[11px] font-semibold text-slate-700 mb-1">
                    Default Late Arrival (Mins)
                  </label>
                  <input
                    type="number"
                    min={30}
                    max={360}
                    value={formData.defaultLateArrivalMarginMinutes}
                    onChange={(e) => setFormData({ ...formData, defaultLateArrivalMarginMinutes: Number(e.target.value) })}
                    className="w-full px-2.5 py-1.5 text-xs bg-white border border-slate-300 rounded-lg font-semibold text-slate-900 focus:outline-none focus:ring-2 focus:ring-blue-600 focus:border-transparent"
                  />
                  <span className="text-[10px] text-slate-400">In up to {formData.defaultLateArrivalMarginMinutes}m late</span>
                </div>

                <div>
                  <label className="block text-[11px] font-semibold text-slate-700 mb-1">
                    Default Early Departure (Mins)
                  </label>
                  <input
                    type="number"
                    min={30}
                    max={360}
                    value={formData.defaultEarlyDepartureMarginMinutes}
                    onChange={(e) => setFormData({ ...formData, defaultEarlyDepartureMarginMinutes: Number(e.target.value) })}
                    className="w-full px-2.5 py-1.5 text-xs bg-white border border-slate-300 rounded-lg font-semibold text-slate-900 focus:outline-none focus:ring-2 focus:ring-blue-600 focus:border-transparent"
                  />
                  <span className="text-[10px] text-slate-400">Out up to {formData.defaultEarlyDepartureMarginMinutes}m early</span>
                </div>

                <div>
                  <label className="block text-[11px] font-semibold text-slate-700 mb-1">
                    Default Max Overtime (Mins)
                  </label>
                  <input
                    type="number"
                    min={60}
                    max={720}
                    value={formData.defaultMaxOvertimeMarginMinutes}
                    onChange={(e) => setFormData({ ...formData, defaultMaxOvertimeMarginMinutes: Number(e.target.value) })}
                    className="w-full px-2.5 py-1.5 text-xs bg-white border border-slate-300 rounded-lg font-semibold text-slate-900 focus:outline-none focus:ring-2 focus:ring-blue-600 focus:border-transparent"
                  />
                  <span className="text-[10px] text-slate-400">Out up to {formData.defaultMaxOvertimeMarginMinutes}m late</span>
                </div>
              </div>
            </div>
          </div>

          <div className="mt-6 pt-4 border-t border-slate-100 flex items-center gap-2 text-[11px] text-slate-500">
            <Info className="w-4 h-4 text-indigo-500 shrink-0" />
            <span>Hardware &apos;In/Out&apos; terminal flags are ignored to prevent mislabeled punches from corrupting pairings.</span>
          </div>
        </div>

        {/* Section 4: Device Gap Detection */}
        <div className="bg-white border border-slate-200 rounded-xl p-6 shadow-xs flex flex-col justify-between">
          <div>
            <div className="flex items-center gap-2 mb-4">
              <ShieldAlert className="w-5 h-5 text-emerald-600" />
              <h3 className="text-base font-bold text-slate-900">Widespread Device Blackout Protection</h3>
            </div>

            <div className="space-y-5">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1.5">
                  Blackout Threshold Percentage (%)
                </label>
                <div className="flex items-center gap-3">
                  <input
                    type="number"
                    min={10}
                    max={100}
                    step={5}
                    value={formData.deviceGapThresholdPercentage}
                    onChange={(e) => setFormData({ ...formData, deviceGapThresholdPercentage: Number(e.target.value) })}
                    className="w-32 px-3 py-2 text-sm bg-white border border-slate-300 rounded-lg font-semibold text-slate-900 focus:outline-none focus:ring-2 focus:ring-blue-600 focus:border-transparent"
                  />
                  <span className="text-xs text-slate-500">
                    Trigger threshold for corporate device outage tagging (default: 50%).
                  </span>
                </div>
              </div>

              <div className="p-4 rounded-xl bg-slate-50 border border-slate-200 text-xs text-slate-600 space-y-2">
                <div className="font-semibold text-slate-800 flex items-center gap-1.5">
                  <Zap className="w-4 h-4 text-amber-500" />
                  Automatic Device Outage Tagging
                </div>
                <p>
                  If more than {formData.deviceGapThresholdPercentage}% of employees miss morning check-in or evening check-out on a date,
                  affected attendance records are automatically labeled <strong className="text-slate-900">DEVICE_GAP</strong> instead of penalizing
                  staff with individual single-punch deductions.
                </p>
              </div>
            </div>
          </div>

          <div className="mt-6 pt-4 border-t border-slate-100 flex items-center gap-2 text-[11px] text-slate-500">
            <Info className="w-4 h-4 text-emerald-600 shrink-0" />
            <span>Prevents wrongful wage deductions when biometric readers lose power or network connection.</span>
          </div>
        </div>

        {/* Card 5: Fixed Paid Break, Unauthorized Absence & Live Polling Policies */}
        <div className="bg-white border border-slate-200 rounded-xl p-6 shadow-xs flex flex-col justify-between lg:col-span-2">
          <div>
            <div className="flex items-center gap-3 mb-5 pb-4 border-b border-slate-100">
              <div className="p-2.5 bg-sky-50 text-sky-600 rounded-lg border border-sky-100">
                <Calendar className="w-5 h-5" />
              </div>
              <div>
                <h3 className="text-base font-bold text-slate-900">Fixed Break, Mid-Shift Absence & Live-Poll Policies</h3>
                <p className="text-xs text-slate-500">
                  Configure fixed daily paid break, HR review vs. auto-deduct modes, anomaly sensitivity, and month-boundary sync
                </p>
              </div>
            </div>

            <div className="grid grid-cols-1 lg:grid-cols-2 gap-5">
              {/* Fixed Break Window + Day-of-Week Overrides */}
              <div className="lg:row-span-2 p-4 rounded-xl bg-sky-50/50 border border-sky-200/70 space-y-3">
                <div className="text-xs font-bold text-slate-900">Company Fixed Break Window (Day Shifts)</div>
                <div className="grid grid-cols-2 gap-2.5">
                  <div>
                    <label htmlFor="default-break-start" className="block text-[11px] font-medium text-slate-700 mb-1">Break Start</label>
                    <input
                      id="default-break-start"
                      type="time"
                      value={formData.defaultBreakStart || ""}
                      onChange={(e) => setFormData({ ...formData, defaultBreakStart: e.target.value || null })}
                      className="w-full px-2.5 py-1.5 text-xs font-mono border border-slate-300 rounded-lg bg-white text-slate-900 focus:outline-none focus:ring-2 focus:ring-blue-600"
                    />
                  </div>
                  <div>
                    <label htmlFor="default-break-end" className="block text-[11px] font-medium text-slate-700 mb-1">Break End</label>
                    <input
                      id="default-break-end"
                      type="time"
                      value={formData.defaultBreakEnd || ""}
                      onChange={(e) => setFormData({ ...formData, defaultBreakEnd: e.target.value || null })}
                      className="w-full px-2.5 py-1.5 text-xs font-mono border border-slate-300 rounded-lg bg-white text-slate-900 focus:outline-none focus:ring-2 focus:ring-blue-600"
                    />
                  </div>
                </div>
                <label className="flex items-center gap-2 cursor-pointer text-xs text-slate-800 font-medium">
                  <input
                    type="checkbox"
                    checked={formData.defaultIsBreakPaid}
                    onChange={(e) => setFormData({ ...formData, defaultIsBreakPaid: e.target.checked })}
                    className="rounded border-slate-300 text-blue-600 focus:ring-blue-600"
                  />
                  <span>Scheduled break is fully Paid</span>
                </label>
                <p className="text-[11px] text-slate-600">
                  Fixed timing (no shifting). Night shifts automatically exclude daytime breaks unless overridden per shift.
                </p>

                <WeekdayBreakScheduleEditor
                  value={formData.defaultBreakByDay ?? []}
                  onChange={(items) => setFormData({ ...formData, defaultBreakByDay: items })}
                  defaultIsPaid={formData.defaultIsBreakPaid}
                />
              </div>

              {/* Absence Handling Modes */}
              <div className="p-4 rounded-xl bg-amber-50/40 border border-amber-200/70 space-y-3">
                <div className="text-xs font-bold text-slate-800">Absence & Early Departure Handling</div>
                <div>
                  <label className="block text-[11px] font-medium text-slate-600 mb-1">Mid-Shift Exits / Break Overruns</label>
                  <select
                    value={formData.midShiftAbsencePolicy}
                    onChange={(e) => setFormData({ ...formData, midShiftAbsencePolicy: Number(e.target.value) as AbsenceHandlingMode })}
                    className="w-full px-2.5 py-1.5 text-xs border border-slate-300 rounded-lg bg-white text-slate-800"
                  >
                    <option value={AbsenceHandlingMode.RequireHrReview}>Send to HR Review Queue (Recommended)</option>
                    <option value={AbsenceHandlingMode.AutoDeduct}>Auto-Deduct Excess Minutes</option>
                  </select>
                </div>
                <div>
                  <label className="block text-[11px] font-medium text-slate-600 mb-1">Early Leave Before Shift End</label>
                  <select
                    value={formData.earlyLeavePolicy}
                    onChange={(e) => setFormData({ ...formData, earlyLeavePolicy: Number(e.target.value) as AbsenceHandlingMode })}
                    className="w-full px-2.5 py-1.5 text-xs border border-slate-300 rounded-lg bg-white text-slate-800"
                  >
                    <option value={AbsenceHandlingMode.RequireHrReview}>Send to HR Review Queue (Recommended)</option>
                    <option value={AbsenceHandlingMode.AutoDeduct}>Auto-Deduct Unworked Early Leave</option>
                  </select>
                </div>
                <p className="text-[11px] text-slate-500">
                  Missing/odd punches & ambiguous short sequences always hold for HR Timeline Review.
                </p>
              </div>

              {/* Anomaly Threshold & Live Poll Boundary */}
              <div className="p-4 rounded-xl bg-slate-50 border border-slate-200 space-y-3">
                <div className="text-xs font-bold text-slate-800">Sequence Anomaly & Live Sync Filter</div>
                <div>
                  <label className="block text-[11px] font-medium text-slate-600 mb-1">
                    Min Valid Work Session (Minutes)
                  </label>
                  <input
                    type="number"
                    min="1"
                    max="120"
                    value={formData.minWorkSessionMinutes}
                    onChange={(e) => setFormData({ ...formData, minWorkSessionMinutes: Number(e.target.value) || 10 })}
                    className="w-full px-2.5 py-1.5 text-xs font-mono border border-slate-300 rounded-lg bg-white"
                  />
                  <span className="text-[10px] text-slate-500">
                    IN→OUT sessions shorter than this flag AMBIGUOUS_PUNCH_SEQUENCE.
                  </span>
                </div>
                <div className="pt-1 border-t border-slate-200/70 space-y-2">
                  <label className="flex items-center gap-2 cursor-pointer text-xs text-slate-700 font-medium">
                    <input
                      type="checkbox"
                      checked={formData.livePollCurrentMonthOnly}
                      onChange={(e) => setFormData({ ...formData, livePollCurrentMonthOnly: e.target.checked })}
                      className="rounded border-slate-300 text-blue-600"
                    />
                    <span>Live K40 poll current month + lookback</span>
                  </label>
                  {formData.livePollCurrentMonthOnly && (
                    <div className="flex items-center gap-2">
                      <span className="text-[11px] text-slate-600">Lookback days:</span>
                      <input
                        type="number"
                        min="0"
                        max="31"
                        value={formData.livePollLookbackDays}
                        onChange={(e) => setFormData({ ...formData, livePollLookbackDays: Number(e.target.value) || 0 })}
                        className="w-20 px-2 py-1 text-xs font-mono border border-slate-300 rounded-lg bg-white"
                      />
                    </div>
                  )}
                </div>
              </div>
            </div>
          </div>
        </div>
      </div>

      {/* Action Footer */}
      <div className="bg-white border border-slate-200 rounded-xl p-4 shadow-xs flex items-center justify-between">
        <button
          type="button"
          onClick={handleResetToDefaults}
          disabled={updateMutation.isPending}
          className="px-4 py-2 text-xs font-semibold text-slate-600 hover:text-slate-900 hover:bg-slate-100 rounded-lg transition-colors flex items-center gap-2 cursor-pointer disabled:opacity-50"
        >
          <RotateCcw className="w-4 h-4" />
          <span>Reset to Factory Defaults</span>
        </button>

        <div className="flex items-center gap-3">
          <button
            type="submit"
            disabled={updateMutation.isPending}
            className="px-6 py-2.5 bg-blue-600 hover:bg-blue-700 text-white text-sm font-semibold rounded-lg shadow-xs flex items-center gap-2 cursor-pointer transition-all disabled:opacity-50"
          >
            {updateMutation.isPending ? (
              <>
                <div className="animate-spin rounded-full h-4 w-4 border-b-2 border-white" />
                <span>Saving Rules...</span>
              </>
            ) : (
              <>
                <Save className="w-4 h-4" />
                <span>Save Attendance Rules</span>
              </>
            )}
          </button>
        </div>
      </div>
    </form>
  )
}

