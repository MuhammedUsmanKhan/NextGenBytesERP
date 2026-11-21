import React, { useState } from "react"
import {
  X,
  Sliders,
  Plus,
  Minus,
  Calendar,
  Clock,
  Coins,
  ShieldCheck,
} from "lucide-react"
import { useCreateOvertimeAdjustment } from "../hooks/useOvertime"
import {
  AdjustmentType,
  OvertimeCalculationBase,
  type CreateOvertimeAdjustmentRequest,
} from "@/types/overtime.types"
import { toast } from "sonner"

interface MonthlyOvertimeAdjustmentModalProps {
  isOpen: boolean
  onClose: () => void
  employeeId: string
  employeeName: string
  employeeCode: string
  monthYear: string
  basicRate?: number
  dailyShiftHours?: number
}

export const MonthlyOvertimeAdjustmentModal: React.FC<MonthlyOvertimeAdjustmentModalProps> = ({
  isOpen,
  onClose,
  employeeId,
  employeeName,
  employeeCode,
  monthYear,
  basicRate = 30000,
  dailyShiftHours = 9,
}) => {
  const [scope, setScope] = useState<"date" | "monthly">("monthly")
  const [workDate, setWorkDate] = useState<string>("")
  const [type, setType] = useState<AdjustmentType>(AdjustmentType.Addition)
  const [adjustmentMinutes, setAdjustmentMinutes] = useState<number>(60)
  const [overtimeRateType, setOvertimeRateType] = useState<string>("Normal")
  const [multiplier, setMultiplier] = useState<number>(1.5)
  const [calculationBase, setCalculationBase] = useState<OvertimeCalculationBase>(
    OvertimeCalculationBase.BasicSalary
  )
  const [reason, setReason] = useState<string>("")

  const createAdjustmentMutation = useCreateOvertimeAdjustment()

  if (!isOpen) return null

  // Estimated hourly rate calculation for live feedback
  const shiftHours = dailyShiftHours > 0 ? dailyShiftHours : 9
  const monthlyHours = 30 * shiftHours
  const hourlyRate = monthlyHours > 0 ? basicRate / monthlyHours : 111.11
  const estimatedAmount = Math.round((adjustmentMinutes / 60) * hourlyRate * multiplier * 100) / 100

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()

    if (adjustmentMinutes <= 0) {
      toast.error("Adjustment minutes must be greater than 0")
      return
    }

    if (!reason.trim()) {
      toast.error("A justification reason is required for audited adjustments")
      return
    }

    if (scope === "date" && !workDate) {
      toast.error("Please select a specific work date for date-based correction")
      return
    }

    const payload: CreateOvertimeAdjustmentRequest = {
      employeeId,
      monthYear,
      workDate: scope === "date" ? workDate : undefined,
      type,
      adjustmentMinutes,
      overtimeRateType,
      multiplier,
      calculationBase,
      reason: reason.trim(),
    }

    try {
      await createAdjustmentMutation.mutateAsync(payload)
      onClose()
    } catch {
      // toast is handled in mutation hook
    }
  }

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 backdrop-blur-xs p-4 animate-in fade-in duration-150">
      <div className="relative w-full max-w-lg bg-card border border-border rounded-xl shadow-2xl overflow-hidden flex flex-col max-h-[92vh]">
        {/* Header */}
        <div className="flex items-center justify-between px-6 py-4 border-b border-border bg-muted/40">
          <div>
            <div className="flex items-center gap-2">
              <span className="p-1.5 rounded-lg bg-primary/10 text-primary">
                <Sliders className="w-5 h-5" />
              </span>
              <h2 className="text-lg font-semibold text-foreground">Adjust Monthly Overtime</h2>
            </div>
            <p className="text-xs text-muted-foreground mt-0.5">
              {employeeName} ({employeeCode}) • Period: <span className="font-medium text-foreground">{monthYear}</span>
            </p>
          </div>
          <button
            onClick={onClose}
            className="p-1.5 rounded-lg text-muted-foreground hover:text-foreground hover:bg-muted transition-colors cursor-pointer"
          >
            <X className="w-5 h-5" />
          </button>
        </div>

        {/* Form Body */}
        <form onSubmit={handleSubmit} className="p-6 overflow-y-auto space-y-5">
          {/* Scope Segmented Control */}
          <div>
            <label className="text-xs font-semibold text-muted-foreground uppercase tracking-wide block mb-1.5">
              Adjustment Scope
            </label>
            <div className="grid grid-cols-2 p-1 bg-muted/50 rounded-lg border border-border">
              <button
                type="button"
                onClick={() => setScope("monthly")}
                className={`py-1.5 text-xs font-medium rounded-md transition-all cursor-pointer ${
                  scope === "monthly"
                    ? "bg-card text-foreground shadow-xs"
                    : "text-muted-foreground hover:text-foreground"
                }`}
              >
                General Monthly Adjustment
              </button>
              <button
                type="button"
                onClick={() => setScope("date")}
                className={`py-1.5 text-xs font-medium rounded-md transition-all cursor-pointer ${
                  scope === "date"
                    ? "bg-card text-foreground shadow-xs"
                    : "text-muted-foreground hover:text-foreground"
                }`}
              >
                Date-Specific Correction
              </button>
            </div>
          </div>

          {/* Date Selector (if date-specific) */}
          {scope === "date" && (
            <div className="p-3.5 rounded-lg border border-border bg-muted/20 space-y-2">
              <label className="text-xs font-medium text-foreground flex items-center gap-1.5">
                <Calendar className="w-3.5 h-3.5 text-primary" />
                Select Work Date
              </label>
              <input
                type="date"
                value={workDate}
                onChange={(e) => setWorkDate(e.target.value)}
                required={scope === "date"}
                className="w-full px-3 py-1.5 text-xs rounded-lg border border-border bg-background text-foreground focus:outline-hidden focus:ring-2 focus:ring-primary/20"
              />
              <p className="text-[11px] text-muted-foreground">
                Preserves original daily attendance rates and shift context for this exact work day.
              </p>
            </div>
          )}

          {/* Type Toggle: Addition (+) vs Deduction (-) */}
          <div>
            <label className="text-xs font-semibold text-muted-foreground uppercase tracking-wide block mb-1.5">
              Correction Type
            </label>
            <div className="grid grid-cols-2 gap-2">
              <button
                type="button"
                onClick={() => setType(AdjustmentType.Addition)}
                className={`flex items-center justify-center gap-2 py-2 px-3 rounded-lg border text-xs font-semibold transition-all cursor-pointer ${
                  type === AdjustmentType.Addition
                    ? "border-emerald-500 bg-emerald-500/10 text-emerald-600 dark:text-emerald-400"
                    : "border-border bg-muted/20 text-muted-foreground hover:bg-muted/40"
                }`}
              >
                <Plus className="w-4 h-4" />
                Add Overtime (+)
              </button>

              <button
                type="button"
                onClick={() => setType(AdjustmentType.Deduction)}
                className={`flex items-center justify-center gap-2 py-2 px-3 rounded-lg border text-xs font-semibold transition-all cursor-pointer ${
                  type === AdjustmentType.Deduction
                    ? "border-rose-500 bg-rose-500/10 text-rose-600 dark:text-rose-400"
                    : "border-border bg-muted/20 text-muted-foreground hover:bg-muted/40"
                }`}
              >
                <Minus className="w-4 h-4" />
                Deduct Overtime (-)
              </button>
            </div>
          </div>

          {/* Minutes & Converted Hours */}
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="text-xs font-medium text-foreground block mb-1">
                Adjustment Minutes *
              </label>
              <input
                type="number"
                min="1"
                step="5"
                value={adjustmentMinutes}
                onChange={(e) => setAdjustmentMinutes(parseInt(e.target.value) || 0)}
                className="w-full px-3 py-1.5 text-xs font-mono rounded-lg border border-border bg-background text-foreground focus:outline-hidden focus:ring-2 focus:ring-primary/20"
                required
              />
            </div>
            <div>
              <label className="text-xs font-medium text-foreground block mb-1">
                Equivalent Hours
              </label>
              <div className="w-full px-3 py-1.5 text-xs font-mono rounded-lg border border-border bg-muted/30 text-muted-foreground flex items-center justify-between">
                <span>{(adjustmentMinutes / 60).toFixed(2)} hrs</span>
                <Clock className="w-3.5 h-3.5 opacity-40" />
              </div>
            </div>
          </div>

          {/* Rate Category & Multiplier */}
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="text-xs font-medium text-foreground block mb-1">
                Rate Category
              </label>
              <select
                value={overtimeRateType}
                onChange={(e) => setOvertimeRateType(e.target.value)}
                className="w-full px-3 py-1.5 text-xs rounded-lg border border-border bg-background text-foreground focus:outline-hidden focus:ring-2 focus:ring-primary/20"
              >
                <option value="Normal">Normal Day</option>
                <option value="WeeklyOff">Weekly Off / Sunday</option>
                <option value="PublicHoliday">Public Holiday</option>
                <option value="Special">Special / Night</option>
              </select>
            </div>
            <div>
              <label className="text-xs font-medium text-foreground block mb-1">
                Multiplier
              </label>
              <select
                value={multiplier}
                onChange={(e) => setMultiplier(parseFloat(e.target.value))}
                className="w-full px-3 py-1.5 text-xs rounded-lg border border-border bg-background text-foreground focus:outline-hidden focus:ring-2 focus:ring-primary/20"
              >
                <option value={1.0}>1.0x (Standard 1:1)</option>
                <option value={1.5}>1.5x (Time-and-a-half)</option>
                <option value={2.0}>2.0x (Double Time)</option>
                <option value={2.5}>2.5x</option>
              </select>
            </div>
          </div>

          {/* Calculation Base */}
          <div>
            <label className="text-xs font-medium text-foreground block mb-1">
              Hourly Calculation Base
            </label>
            <div className="grid grid-cols-2 gap-2 text-xs">
              <label className="flex items-center gap-2 p-2 rounded-lg border border-border bg-muted/10 cursor-pointer">
                <input
                  type="radio"
                  name="calcBase"
                  checked={calculationBase === OvertimeCalculationBase.BasicSalary}
                  onChange={() => setCalculationBase(OvertimeCalculationBase.BasicSalary)}
                  className="text-primary focus:ring-primary"
                />
                <span>Basic Salary</span>
              </label>
              <label className="flex items-center gap-2 p-2 rounded-lg border border-border bg-muted/10 cursor-pointer">
                <input
                  type="radio"
                  name="calcBase"
                  checked={calculationBase === OvertimeCalculationBase.GrossSalary}
                  onChange={() => setCalculationBase(OvertimeCalculationBase.GrossSalary)}
                  className="text-primary focus:ring-primary"
                />
                <span>Gross Salary</span>
              </label>
            </div>
          </div>

          {/* Real-Time Impact Preview */}
          <div className="p-3.5 rounded-xl border border-primary/20 bg-primary/5 flex items-center justify-between">
            <div className="flex items-center gap-2.5">
              <Coins className="w-5 h-5 text-primary" />
              <div>
                <p className="text-xs font-semibold text-foreground">Estimated Financial Impact</p>
                <p className="text-[11px] text-muted-foreground">
                  {(adjustmentMinutes / 60).toFixed(2)}h @ {multiplier}x (~PKR {hourlyRate.toFixed(2)}/hr)
                </p>
              </div>
            </div>
            <span
              className={`font-mono font-bold text-base ${
                type === AdjustmentType.Addition
                  ? "text-emerald-600 dark:text-emerald-400"
                  : "text-rose-600 dark:text-rose-400"
              }`}
            >
              {type === AdjustmentType.Addition ? "+" : "-"}
              PKR {estimatedAmount.toLocaleString("en-PK", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}
            </span>
          </div>

          {/* Mandatory Reason */}
          <div>
            <label className="text-xs font-medium text-foreground block mb-1">
              Audit Justification / Reason *
            </label>
            <textarea
              rows={2}
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              placeholder="e.g. Approved extra maintenance shift or biometric machine sync correction..."
              className="w-full px-3 py-2 text-xs rounded-lg border border-border bg-background text-foreground focus:outline-hidden focus:ring-2 focus:ring-primary/20"
              required
            />
            <p className="text-[11px] text-muted-foreground mt-1 flex items-center gap-1">
              <ShieldCheck className="w-3.5 h-3.5 text-primary" />
              This reason is recorded in the permanent audit trail with your user account.
            </p>
          </div>

          {/* Actions */}
          <div className="flex items-center justify-end gap-2 pt-2 border-t border-border">
            <button
              type="button"
              onClick={onClose}
              className="px-4 py-1.5 text-xs font-medium rounded-lg border border-border text-foreground hover:bg-muted transition-colors cursor-pointer"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={createAdjustmentMutation.isPending}
              className="px-4 py-1.5 text-xs font-medium rounded-lg bg-primary text-primary-foreground hover:bg-primary/90 transition-colors disabled:opacity-50 cursor-pointer flex items-center gap-1.5"
            >
              {createAdjustmentMutation.isPending ? "Recording..." : "Apply Adjustment"}
            </button>
          </div>
        </form>
      </div>
    </div>
  )
}
