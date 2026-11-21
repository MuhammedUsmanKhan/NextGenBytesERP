import React from "react"
import {
  X,
  Clock,
  Coins,
  AlertCircle,
  CheckCircle2,
  Sliders,
} from "lucide-react"
import type { OvertimeMonthlySummaryBreakdown } from "@/types/overtime.types"

interface OvertimeRateBreakdownDrawerProps {
  isOpen: boolean
  onClose: () => void
  employeeName: string
  employeeCode: string
  monthYear: string
  breakdownJson?: string | null
  overtimeMinutes: number
  overtimeHours?: number
  finalPayableAmount?: number
  onOpenAdjustModal?: () => void
}

export const OvertimeRateBreakdownDrawer: React.FC<OvertimeRateBreakdownDrawerProps> = ({
  isOpen,
  onClose,
  employeeName,
  employeeCode,
  monthYear,
  breakdownJson,
  overtimeMinutes,
  overtimeHours,
  finalPayableAmount,
  onOpenAdjustModal,
}) => {
  if (!isOpen) return null

  const hours = overtimeHours ?? Math.round((overtimeMinutes / 60) * 100) / 100

  let breakdown: OvertimeMonthlySummaryBreakdown | null = null
  if (breakdownJson) {
    try {
      const parsed = JSON.parse(breakdownJson)
      if (parsed && typeof parsed === "object") {
        if (!Array.isArray(parsed) && Array.isArray(parsed.categories)) {
          breakdown = parsed
        } else if (Array.isArray(parsed) && parsed.length > 0 && typeof parsed[0] === "object") {
          breakdown = {
            categories: parsed,
            totalApprovedMinutes: overtimeMinutes,
            totalApprovedHours: hours,
            totalDailyOvertimeAmount: finalPayableAmount ?? 0,
            netAdjustmentMinutes: 0,
            netAdjustmentHours: 0,
            netAdjustmentAmount: 0,
            grandTotalOvertimeAmount: finalPayableAmount ?? 0,
          }
        }
      }
    } catch (e) {
      console.error("Failed to parse OvertimeRateBreakdownJson", e)
    }
  }

  const categories = Array.isArray(breakdown?.categories) ? breakdown.categories : []
  const hasCategories = categories.length > 0

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 backdrop-blur-xs p-4 animate-in fade-in duration-150">
      <div className="relative w-full max-w-xl bg-card border border-border rounded-xl shadow-2xl overflow-hidden flex flex-col max-h-[90vh]">
        {/* Header */}
        <div className="flex items-center justify-between px-6 py-4 border-b border-border bg-muted/40">
          <div>
            <div className="flex items-center gap-2">
              <span className="p-1.5 rounded-lg bg-primary/10 text-primary">
                <Clock className="w-5 h-5" />
              </span>
              <h2 className="text-lg font-semibold text-foreground">Rate-Aware Overtime Breakdown</h2>
            </div>
            <p className="text-xs text-muted-foreground mt-0.5">
              {employeeName} ({employeeCode}) • Period: <span className="font-medium text-foreground">{monthYear}</span>
            </p>
          </div>
          <button
            onClick={onClose}
            className="p-1.5 rounded-lg text-muted-foreground hover:text-foreground hover:bg-muted transition-colors"
          >
            <X className="w-5 h-5" />
          </button>
        </div>

        {/* Body */}
        <div className="p-6 overflow-y-auto space-y-6">
          {/* Summary Metric Cards */}
          <div className="grid grid-cols-2 gap-3">
            <div className="p-3.5 rounded-lg border border-border bg-muted/20 flex items-center gap-3">
              <div className="p-2 rounded-md bg-blue-500/10 text-blue-600 dark:text-blue-400">
                <Clock className="w-4 h-4" />
              </div>
              <div>
                <p className="text-xs text-muted-foreground font-medium">Total Overtime Hours</p>
                <p className="text-lg font-bold text-foreground">
                  {hours} <span className="text-xs font-normal text-muted-foreground">hrs ({overtimeMinutes}m)</span>
                </p>
              </div>
            </div>

            <div className="p-3.5 rounded-lg border border-border bg-muted/20 flex items-center gap-3">
              <div className="p-2 rounded-md bg-emerald-500/10 text-emerald-600 dark:text-emerald-400">
                <Coins className="w-4 h-4" />
              </div>
              <div>
                <p className="text-xs text-muted-foreground font-medium">Final Overtime Payout</p>
                <p className="text-lg font-bold text-emerald-600 dark:text-emerald-400">
                  {finalPayableAmount != null ? `PKR ${finalPayableAmount.toLocaleString("en-PK", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}` : "Rate-Derived"}
                </p>
              </div>
            </div>
          </div>

          {/* Breakdown Table */}
          <div>
            <div className="flex items-center justify-between mb-2">
              <h3 className="text-xs font-semibold text-muted-foreground uppercase tracking-wider">
                Earned Rates & Day-Type Breakdown
              </h3>
              {hasCategories && (
                <span className="text-xs text-muted-foreground">
                  {categories.length} rate tier{categories.length > 1 ? "s" : ""} applied
                </span>
              )}
            </div>

            {hasCategories ? (
              <div className="border border-border rounded-lg overflow-hidden">
                <table className="w-full text-left text-xs">
                  <thead className="bg-muted/50 border-b border-border text-muted-foreground font-medium">
                    <tr>
                      <th className="py-2.5 px-3">Earning Category</th>
                      <th className="py-2.5 px-3 text-center">Multiplier</th>
                      <th className="py-2.5 px-3 text-right">Hours</th>
                      <th className="py-2.5 px-3 text-right">Rate / Hr</th>
                      <th className="py-2.5 px-3 text-right font-semibold">Total Amount</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    {categories.map((cat, idx) => (
                      <tr key={idx} className="hover:bg-muted/20 transition-colors">
                        <td className="py-2.5 px-3 font-medium text-foreground">
                          {cat.label || `${cat.rateType || "Standard"} Overtime (${cat.multiplier ?? 1.5}x)`}
                        </td>
                        <td className="py-2.5 px-3 text-center">
                          <span className="inline-flex items-center px-2 py-0.5 rounded-full text-[11px] font-semibold bg-primary/10 text-primary">
                            {cat.multiplier ?? 1.5}x
                          </span>
                        </td>
                        <td className="py-2.5 px-3 text-right font-mono text-foreground">
                          {cat.totalHours ?? 0}h
                        </td>
                        <td className="py-2.5 px-3 text-right font-mono text-muted-foreground">
                          PKR {(cat.effectiveHourlyRate ?? 0).toFixed(2)}
                        </td>
                        <td className="py-2.5 px-3 text-right font-mono font-semibold text-foreground">
                          PKR {(cat.totalAmount ?? 0).toLocaleString("en-PK", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                  {/* Daily Subtotal */}
                  <tfoot className="bg-muted/40 font-semibold border-t border-border">
                    <tr>
                      <td colSpan={2} className="py-2.5 px-3 text-foreground">
                        Approved Biometric Subtotal
                      </td>
                      <td className="py-2.5 px-3 text-right font-mono text-foreground">
                        {breakdown?.totalApprovedHours ?? hours}h
                      </td>
                      <td className="py-2.5 px-3"></td>
                      <td className="py-2.5 px-3 text-right font-mono text-foreground">
                        PKR {(breakdown?.totalDailyOvertimeAmount ?? finalPayableAmount ?? 0).toLocaleString("en-PK", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}
                      </td>
                    </tr>
                  </tfoot>
                </table>
              </div>
            ) : (
              <div className="p-6 text-center border border-dashed border-border rounded-lg bg-muted/10">
                <AlertCircle className="w-8 h-8 text-muted-foreground mx-auto mb-2 opacity-50" />
                <p className="text-xs font-medium text-foreground">No rate breakdown records found for this summary</p>
                <p className="text-xs text-muted-foreground mt-0.5">
                  Overtime is currently using standard contract multiplier.
                </p>
              </div>
            )}
          </div>

          {/* Monthly Manual Adjustments Section */}
          {breakdown && ((breakdown.netAdjustmentMinutes ?? 0) !== 0 || (breakdown.netAdjustmentAmount ?? 0) !== 0) && (
            <div>
              <h3 className="text-xs font-semibold text-muted-foreground uppercase tracking-wider mb-2">
                Audited Monthly Adjustments
              </h3>
              <div className="p-3.5 rounded-lg border border-border bg-muted/20 flex items-center justify-between text-xs">
                <div className="flex items-center gap-2">
                  <Sliders className="w-4 h-4 text-primary" />
                  <div>
                    <span className="font-medium text-foreground">
                      {(breakdown.netAdjustmentAmount ?? 0) >= 0 ? "Net Addition (+)" : "Net Deduction (-)"}
                    </span>
                    <p className="text-muted-foreground text-[11px]">
                      {breakdown.netAdjustmentHours ?? 0} hours ({breakdown.netAdjustmentMinutes ?? 0} mins)
                    </p>
                  </div>
                </div>
                <span className={`font-mono font-bold text-sm ${(breakdown.netAdjustmentAmount ?? 0) >= 0 ? "text-emerald-600 dark:text-emerald-400" : "text-rose-600 dark:text-rose-400"}`}>
                  {(breakdown.netAdjustmentAmount ?? 0) >= 0 ? "+" : ""}
                  PKR {(breakdown.netAdjustmentAmount ?? 0).toLocaleString("en-PK", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}
                </span>
              </div>
            </div>
          )}

          {/* Grand Total Callout */}
          <div className="p-4 rounded-xl border border-primary/20 bg-primary/5 flex items-center justify-between">
            <div className="flex items-center gap-2.5">
              <CheckCircle2 className="w-5 h-5 text-primary" />
              <div>
                <p className="text-xs font-semibold text-foreground uppercase tracking-wide">Final Payable Overtime</p>
                <p className="text-xs text-muted-foreground">Included in next payroll run</p>
              </div>
            </div>
            <div className="text-right">
              <p className="text-xl font-black text-foreground">
                PKR {(finalPayableAmount ?? breakdown?.grandTotalOvertimeAmount ?? 0).toLocaleString("en-PK", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}
              </p>
              <p className="text-[11px] text-muted-foreground font-mono">{hours} payable hours</p>
            </div>
          </div>
        </div>

        {/* Footer Actions */}
        <div className="flex items-center justify-between px-6 py-3.5 border-t border-border bg-muted/30">
          {onOpenAdjustModal ? (
            <button
              onClick={() => {
                onClose()
                onOpenAdjustModal()
              }}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium rounded-lg border border-border bg-background text-foreground hover:bg-muted transition-colors cursor-pointer"
            >
              <Sliders className="w-3.5 h-3.5 text-primary" />
              Adjust Overtime
            </button>
          ) : (
            <div />
          )}

          <button
            onClick={onClose}
            className="px-4 py-1.5 text-xs font-medium rounded-lg bg-primary text-primary-foreground hover:bg-primary/90 transition-colors cursor-pointer"
          >
            Close
          </button>
        </div>
      </div>
    </div>
  )
}
