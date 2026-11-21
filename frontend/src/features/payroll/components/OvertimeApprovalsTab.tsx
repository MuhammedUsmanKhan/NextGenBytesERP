import React, { useState, useMemo } from "react"
import {
  Clock,
  Coins,
  CheckCircle2,
  XCircle,
  Search,
  Check,
  X,
  Sliders,
  Plus,
  ShieldCheck,
  Layers,
} from "lucide-react"
import {
  useOvertimeRequests,
  useApproveOvertimeRequest,
  useRejectOvertimeRequest,
  useBulkApproveOvertimeRequests,
  useBulkRejectOvertimeRequests,
  useCreatePreApproval,
} from "../hooks/useOvertime"
import {
  OvertimeRequestStatus,
  type OvertimeRequestResponse,
  type OvertimeRequestFilter,
  type CreatePreApprovalRequest,
} from "@/types/overtime.types"
import { toast } from "sonner"

interface OvertimeApprovalsTabProps {
  currentMonthYear: string
  employees: { id: string; fullName: string; code?: string; departmentName?: string | null }[]
  selectedEmployeeId?: string
}

export const OvertimeApprovalsTab: React.FC<OvertimeApprovalsTabProps> = ({
  currentMonthYear,
  employees,
  selectedEmployeeId,
}) => {
  const [selectedStatus, setSelectedStatus] = useState<OvertimeRequestStatus | "all">(
    OvertimeRequestStatus.Pending
  )
  const [searchTerm, setSearchTerm] = useState("")
  const [selectedIds, setSelectedIds] = useState<string[]>([])
  const [rejectingItem, setRejectingItem] = useState<OvertimeRequestResponse | null>(null)
  const [rejectionReason, setRejectionReason] = useState("")
  const [adjustingItem, setAdjustingItem] = useState<OvertimeRequestResponse | null>(null)
  const [adjustedMinutes, setAdjustedMinutes] = useState<number>(60)
  const [adjustNote, setAdjustNote] = useState<string>("")
  const [isPreApprovalModalOpen, setIsPreApprovalModalOpen] = useState(false)

  // Pre-approval form state
  const [preEmpId, setPreEmpId] = useState("")
  const [preDate, setPreDate] = useState("")
  const [preMinutes, setPreMinutes] = useState(120)
  const [preReason, setPreReason] = useState("")

  const filter: OvertimeRequestFilter = useMemo(
    () => ({
      monthYear: currentMonthYear,
      status: selectedStatus === "all" ? undefined : selectedStatus,
      employeeId: selectedEmployeeId || undefined,
      search: searchTerm.trim() || undefined,
    }),
    [currentMonthYear, selectedStatus, selectedEmployeeId, searchTerm]
  )

  const { data: requests = [], isLoading } = useOvertimeRequests(filter)

  const approveMutation = useApproveOvertimeRequest()
  const rejectMutation = useRejectOvertimeRequest()
  const bulkApproveMutation = useBulkApproveOvertimeRequests()
  const bulkRejectMutation = useBulkRejectOvertimeRequests()
  const createPreApprovalMutation = useCreatePreApproval()

  // Calculate Metrics from all requests
  const pendingRequests = useMemo(
    () => requests.filter((r) => r.status === OvertimeRequestStatus.Pending),
    [requests]
  )

  const totalPendingMinutes = useMemo(
    () => pendingRequests.reduce((sum, r) => sum + (r.authorizedMinutes || r.actualWorkedMinutes), 0),
    [pendingRequests]
  )

  const totalEstPayout = useMemo(
    () => pendingRequests.reduce((sum, r) => sum + r.estimatedPayableAmount, 0),
    [pendingRequests]
  )

  const preApprovalCount = useMemo(
    () => requests.filter((r) => r.authorizedMinutes > 0 && r.actualWorkedMinutes === 0).length,
    [requests]
  )

  // Selection handlers
  const handleSelectAll = (e: React.ChangeEvent<HTMLInputElement>) => {
    if (e.target.checked) {
      setSelectedIds(requests.map((r) => r.id))
    } else {
      setSelectedIds([])
    }
  }

  const handleToggleSelect = (id: string) => {
    setSelectedIds((prev) =>
      prev.includes(id) ? prev.filter((item) => item !== id) : [...prev, id]
    )
  }

  // Quick Approve
  const handleQuickApprove = async (item: OvertimeRequestResponse) => {
    try {
      await approveMutation.mutateAsync({
        id: item.id,
        data: { approvedMinutes: item.actualWorkedMinutes > 0 ? item.actualWorkedMinutes : item.authorizedMinutes },
      })
    } catch {}
  }

  // Adjust & Approve
  const handleAdjustApproveSubmit = async () => {
    if (!adjustingItem) return
    try {
      await approveMutation.mutateAsync({
        id: adjustingItem.id,
        data: { approvedMinutes: adjustedMinutes, notes: adjustNote.trim() || undefined },
      })
      setAdjustingItem(null)
    } catch {}
  }

  // Reject
  const handleRejectSubmit = async () => {
    if (!rejectingItem) return
    if (!rejectionReason.trim()) {
      toast.error("Rejection reason is mandatory")
      return
    }
    try {
      await rejectMutation.mutateAsync({
        id: rejectingItem.id,
        data: { rejectionReason: rejectionReason.trim() },
      })
      setRejectingItem(null)
      setRejectionReason("")
    } catch {}
  }

  // Bulk Actions
  const handleBulkApprove = async () => {
    if (selectedIds.length === 0) return
    try {
      await bulkApproveMutation.mutateAsync({ requestIds: selectedIds })
      setSelectedIds([])
    } catch {}
  }

  const handleBulkReject = async () => {
    if (selectedIds.length === 0) return
    const reason = prompt("Enter mandatory rejection reason for selected requests:")
    if (!reason || !reason.trim()) {
      toast.error("Rejection reason is required")
      return
    }
    try {
      await bulkRejectMutation.mutateAsync({
        requestIds: selectedIds,
        rejectionReason: reason.trim(),
      })
      setSelectedIds([])
    } catch {}
  }

  // Create Pre-Approval
  const handleCreatePreApprovalSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!preEmpId || !preDate || preMinutes <= 0 || !preReason.trim()) {
      toast.error("Please fill all required pre-approval fields")
      return
    }

    const payload: CreatePreApprovalRequest = {
      employeeId: preEmpId,
      workDate: preDate,
      authorizedMinutes: preMinutes,
      reason: preReason.trim(),
    }

    try {
      await createPreApprovalMutation.mutateAsync(payload)
      setIsPreApprovalModalOpen(false)
      setPreEmpId("")
      setPreDate("")
      setPreMinutes(120)
      setPreReason("")
    } catch {}
  }

  return (
    <div className="space-y-6">
      {/* Top Metric KPI Ribbon */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        {/* Pending Requests */}
        <div className="p-4 rounded-xl border border-border bg-card shadow-xs flex items-center gap-3.5">
          <div className="p-2.5 rounded-lg bg-amber-500/10 text-amber-600 dark:text-amber-400">
            <Clock className="w-5 h-5" />
          </div>
          <div>
            <p className="text-xs font-medium text-muted-foreground">Pending Approvals</p>
            <p className="text-xl font-bold text-foreground">
              {pendingRequests.length} <span className="text-xs font-normal text-muted-foreground">request{pendingRequests.length === 1 ? "" : "s"}</span>
            </p>
          </div>
        </div>

        {/* Total Pending Hours */}
        <div className="p-4 rounded-xl border border-border bg-card shadow-xs flex items-center gap-3.5">
          <div className="p-2.5 rounded-lg bg-blue-500/10 text-blue-600 dark:text-blue-400">
            <Layers className="w-5 h-5" />
          </div>
          <div>
            <p className="text-xs font-medium text-muted-foreground">Pending Overtime Hours</p>
            <p className="text-xl font-bold text-foreground">
              {(totalPendingMinutes / 60).toFixed(1)} <span className="text-xs font-normal text-muted-foreground">hrs ({totalPendingMinutes}m)</span>
            </p>
          </div>
        </div>

        {/* Est. Payout Impact */}
        <div className="p-4 rounded-xl border border-border bg-card shadow-xs flex items-center gap-3.5">
          <div className="p-2.5 rounded-lg bg-emerald-500/10 text-emerald-600 dark:text-emerald-400">
            <Coins className="w-5 h-5" />
          </div>
          <div>
            <p className="text-xs font-medium text-muted-foreground">Est. Pending Payout</p>
            <p className="text-xl font-bold text-emerald-600 dark:text-emerald-400">
              PKR {totalEstPayout.toLocaleString("en-PK", { minimumFractionDigits: 0, maximumFractionDigits: 0 })}
            </p>
          </div>
        </div>

        {/* Pre-Authorizations Active */}
        <div className="p-4 rounded-xl border border-border bg-card shadow-xs flex items-center justify-between">
          <div className="flex items-center gap-3.5">
            <div className="p-2.5 rounded-lg bg-indigo-500/10 text-indigo-600 dark:text-indigo-400">
              <ShieldCheck className="w-5 h-5" />
            </div>
            <div>
              <p className="text-xs font-medium text-muted-foreground">Pre-Authorizations</p>
              <p className="text-xl font-bold text-foreground">
                {preApprovalCount} <span className="text-xs font-normal text-muted-foreground">active</span>
              </p>
            </div>
          </div>
          <button
            onClick={() => setIsPreApprovalModalOpen(true)}
            className="p-1.5 rounded-lg bg-primary/10 text-primary hover:bg-primary/20 transition-colors text-xs font-medium flex items-center gap-1 cursor-pointer"
            title="Create Pre-Approval"
          >
            <Plus className="w-4 h-4" />
          </button>
        </div>
      </div>

      {/* Filter and Action Bar */}
      <div className="flex flex-col sm:flex-row items-stretch sm:items-center justify-between gap-3 p-4 rounded-xl border border-border bg-card shadow-xs">
        {/* Status Filter Chips */}
        <div className="flex items-center gap-1.5 overflow-x-auto pb-1 sm:pb-0">
          <button
            onClick={() => setSelectedStatus(OvertimeRequestStatus.Pending)}
            className={`px-3 py-1.5 text-xs font-medium rounded-lg transition-colors cursor-pointer ${
              selectedStatus === OvertimeRequestStatus.Pending
                ? "bg-amber-500/15 text-amber-700 dark:text-amber-400 border border-amber-500/30"
                : "text-muted-foreground hover:bg-muted"
            }`}
          >
            Pending ({pendingRequests.length})
          </button>
          <button
            onClick={() => setSelectedStatus(OvertimeRequestStatus.Approved)}
            className={`px-3 py-1.5 text-xs font-medium rounded-lg transition-colors cursor-pointer ${
              selectedStatus === OvertimeRequestStatus.Approved
                ? "bg-emerald-500/15 text-emerald-700 dark:text-emerald-400 border border-emerald-500/30"
                : "text-muted-foreground hover:bg-muted"
            }`}
          >
            Approved
          </button>
          <button
            onClick={() => setSelectedStatus(OvertimeRequestStatus.Rejected)}
            className={`px-3 py-1.5 text-xs font-medium rounded-lg transition-colors cursor-pointer ${
              selectedStatus === OvertimeRequestStatus.Rejected
                ? "bg-rose-500/15 text-rose-700 dark:text-rose-400 border border-rose-500/30"
                : "text-muted-foreground hover:bg-muted"
            }`}
          >
            Rejected
          </button>
          <button
            onClick={() => setSelectedStatus("all")}
            className={`px-3 py-1.5 text-xs font-medium rounded-lg transition-colors cursor-pointer ${
              selectedStatus === "all"
                ? "bg-primary/15 text-primary border border-primary/30"
                : "text-muted-foreground hover:bg-muted"
            }`}
          >
            All Requests
          </button>
        </div>

        {/* Right Search & Pre-approval CTA */}
        <div className="flex items-center gap-2">
          <div className="relative flex-1 sm:w-64">
            <Search className="w-3.5 h-3.5 absolute left-3 top-1/2 -translate-y-1/2 text-muted-foreground" />
            <input
              type="text"
              placeholder="Search employee code, name..."
              value={searchTerm}
              onChange={(e) => setSearchTerm(e.target.value)}
              className="w-full pl-8 pr-3 py-1.5 text-xs rounded-lg border border-border bg-background text-foreground placeholder:text-muted-foreground focus:outline-hidden focus:ring-2 focus:ring-primary/20"
            />
          </div>

          <button
            onClick={() => setIsPreApprovalModalOpen(true)}
            className="px-3 py-1.5 text-xs font-medium rounded-lg bg-primary text-primary-foreground hover:bg-primary/90 transition-colors flex items-center gap-1.5 cursor-pointer whitespace-nowrap shadow-xs"
          >
            <Plus className="w-3.5 h-3.5" />
            Pre-Authorize
          </button>
        </div>
      </div>

      {/* Main Overtime Requests Table */}
      <div className="rounded-xl border border-border bg-card shadow-xs overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full text-left text-xs">
            <thead className="bg-muted/40 border-b border-border text-muted-foreground font-medium">
              <tr>
                <th className="py-3 px-4 w-10">
                  <input
                    type="checkbox"
                    checked={requests.length > 0 && selectedIds.length === requests.length}
                    onChange={handleSelectAll}
                    className="rounded border-border text-primary focus:ring-primary"
                  />
                </th>
                <th className="py-3 px-4">Employee</th>
                <th className="py-3 px-4">Work Date</th>
                <th className="py-3 px-4 text-center">Worked / Auth</th>
                <th className="py-3 px-4 text-center">Approved</th>
                <th className="py-3 px-4 text-center">Category & Multiplier</th>
                <th className="py-3 px-4 text-right">Est. Payout</th>
                <th className="py-3 px-4 text-center">Status</th>
                <th className="py-3 px-4 text-right">Actions</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {isLoading ? (
                <tr>
                  <td colSpan={9} className="py-12 text-center text-muted-foreground">
                    <Clock className="w-6 h-6 animate-spin mx-auto mb-2 opacity-40" />
                    Loading overtime approval requests...
                  </td>
                </tr>
              ) : requests.length === 0 ? (
                <tr>
                  <td colSpan={9} className="py-12 text-center text-muted-foreground">
                    <CheckCircle2 className="w-8 h-8 text-emerald-500 mx-auto mb-2 opacity-60" />
                    <p className="font-medium text-foreground">No overtime requests found</p>
                    <p className="text-xs text-muted-foreground mt-0.5">
                      All worked overtime is currently approved or none match the selected filters.
                    </p>
                  </td>
                </tr>
              ) : (
                requests.map((item) => {
                  const isPending = item.status === OvertimeRequestStatus.Pending
                  const isApproved = item.status === OvertimeRequestStatus.Approved
                  const isRejected = item.status === OvertimeRequestStatus.Rejected
                  const isSelected = selectedIds.includes(item.id)

                  const displayMinutes = item.actualWorkedMinutes > 0 ? item.actualWorkedMinutes : item.authorizedMinutes

                  return (
                    <tr
                      key={item.id}
                      className={`hover:bg-muted/20 transition-colors ${
                        isSelected ? "bg-primary/5" : ""
                      }`}
                    >
                      <td className="py-3 px-4">
                        <input
                          type="checkbox"
                          checked={isSelected}
                          onChange={() => handleToggleSelect(item.id)}
                          className="rounded border-border text-primary focus:ring-primary"
                        />
                      </td>

                      {/* Employee */}
                      <td className="py-3 px-4">
                        <div className="font-semibold text-foreground">{item.employeeName}</div>
                        <div className="text-[11px] text-muted-foreground">
                          {item.employeeCode} • {item.departmentName}
                        </div>
                      </td>

                      {/* Work Date */}
                      <td className="py-3 px-4 whitespace-nowrap">
                        <div className="font-medium text-foreground">{item.workDate}</div>
                        <div className="text-[11px] text-muted-foreground truncate max-w-xs" title={item.requestReason}>
                          {item.requestReason}
                        </div>
                      </td>

                      {/* Worked / Auth */}
                      <td className="py-3 px-4 text-center font-mono">
                        <span className="font-semibold text-foreground">
                          {(displayMinutes / 60).toFixed(1)}h
                        </span>
                        <span className="text-[11px] text-muted-foreground ml-1">({displayMinutes}m)</span>
                      </td>

                      {/* Approved */}
                      <td className="py-3 px-4 text-center font-mono">
                        {isApproved ? (
                          <span className="font-bold text-emerald-600 dark:text-emerald-400">
                            {(item.approvedMinutes / 60).toFixed(1)}h ({item.approvedMinutes}m)
                          </span>
                        ) : (
                          <span className="text-muted-foreground">—</span>
                        )}
                      </td>

                      {/* Category & Multiplier */}
                      <td className="py-3 px-4 text-center">
                        <div className="inline-flex items-center gap-1.5">
                          <span className="px-2 py-0.5 rounded-full text-[11px] font-semibold bg-muted text-foreground border border-border">
                            {item.overtimeRateType}
                          </span>
                          <span className="px-2 py-0.5 rounded-full text-[11px] font-bold bg-primary/10 text-primary">
                            {item.appliedMultiplier}x
                          </span>
                        </div>
                      </td>

                      {/* Est. Payout */}
                      <td className="py-3 px-4 text-right font-mono font-semibold text-foreground">
                        PKR {item.estimatedPayableAmount.toLocaleString("en-PK", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}
                      </td>

                      {/* Status */}
                      <td className="py-3 px-4 text-center">
                        {isPending && (
                          <span className="inline-flex items-center px-2 py-0.5 rounded-full text-[11px] font-semibold bg-amber-500/15 text-amber-700 dark:text-amber-400 border border-amber-500/30">
                            Pending
                          </span>
                        )}
                        {isApproved && (
                          <span className="inline-flex items-center px-2 py-0.5 rounded-full text-[11px] font-semibold bg-emerald-500/15 text-emerald-700 dark:text-emerald-400 border border-emerald-500/30">
                            Approved
                          </span>
                        )}
                        {isRejected && (
                          <span className="inline-flex items-center px-2 py-0.5 rounded-full text-[11px] font-semibold bg-rose-500/15 text-rose-700 dark:text-rose-400 border border-rose-500/30">
                            Rejected
                          </span>
                        )}
                      </td>

                      {/* Actions */}
                      <td className="py-3 px-4 text-right">
                        {isPending ? (
                          <div className="flex items-center justify-end gap-1.5">
                            <button
                              onClick={() => handleQuickApprove(item)}
                              disabled={approveMutation.isPending}
                              className="p-1.5 rounded-lg bg-emerald-500/10 text-emerald-600 hover:bg-emerald-500/20 transition-colors cursor-pointer"
                              title="Quick Approve Full Hours"
                            >
                              <Check className="w-4 h-4" />
                            </button>

                            <button
                              onClick={() => {
                                setAdjustingItem(item)
                                setAdjustedMinutes(displayMinutes)
                                setAdjustNote("")
                              }}
                              className="p-1.5 rounded-lg bg-blue-500/10 text-blue-600 hover:bg-blue-500/20 transition-colors cursor-pointer"
                              title="Adjust Approved Minutes"
                            >
                              <Sliders className="w-4 h-4" />
                            </button>

                            <button
                              onClick={() => {
                                setRejectingItem(item)
                                setRejectionReason("")
                              }}
                              className="p-1.5 rounded-lg bg-rose-500/10 text-rose-600 hover:bg-rose-500/20 transition-colors cursor-pointer"
                              title="Reject Overtime"
                            >
                              <X className="w-4 h-4" />
                            </button>
                          </div>
                        ) : (
                          <span className="text-[11px] text-muted-foreground font-mono">
                            {item.approvedBy ? `by ${item.approvedBy}` : ""}
                          </span>
                        )}
                      </td>
                    </tr>
                  )
                })
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Floating Bulk Action Bar */}
      {selectedIds.length > 0 && (
        <div className="fixed bottom-6 left-1/2 -translate-x-1/2 z-40 bg-foreground text-background px-5 py-3 rounded-2xl shadow-2xl flex items-center gap-4 animate-in fade-in slide-in-from-bottom-4 duration-200">
          <span className="text-xs font-semibold">
            {selectedIds.length} request{selectedIds.length === 1 ? "" : "s"} selected
          </span>
          <div className="h-4 w-px bg-background/20" />
          <div className="flex items-center gap-2">
            <button
              onClick={handleBulkApprove}
              disabled={bulkApproveMutation.isPending}
              className="px-3 py-1.5 rounded-lg bg-emerald-500 text-white hover:bg-emerald-600 text-xs font-medium flex items-center gap-1.5 transition-colors cursor-pointer"
            >
              <Check className="w-3.5 h-3.5" />
              Approve Selected
            </button>
            <button
              onClick={handleBulkReject}
              disabled={bulkRejectMutation.isPending}
              className="px-3 py-1.5 rounded-lg bg-rose-500 text-white hover:bg-rose-600 text-xs font-medium flex items-center gap-1.5 transition-colors cursor-pointer"
            >
              <X className="w-3.5 h-3.5" />
              Reject Selected
            </button>
            <button
              onClick={() => setSelectedIds([])}
              className="px-2 py-1.5 text-xs text-background/70 hover:text-background transition-colors cursor-pointer"
            >
              Clear
            </button>
          </div>
        </div>
      )}

      {/* Adjust Approved Minutes Popover/Modal */}
      {adjustingItem && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 backdrop-blur-xs p-4 animate-in fade-in duration-150">
          <div className="w-full max-w-md bg-card border border-border rounded-xl shadow-2xl p-5 space-y-4">
            <div className="flex items-center justify-between border-b border-border pb-3">
              <div>
                <h3 className="text-sm font-semibold text-foreground">Adjust Approved Minutes</h3>
                <p className="text-xs text-muted-foreground">
                  {adjustingItem.employeeName} • {adjustingItem.workDate}
                </p>
              </div>
              <button
                onClick={() => setAdjustingItem(null)}
                className="p-1 rounded-md text-muted-foreground hover:text-foreground cursor-pointer"
              >
                <X className="w-4 h-4" />
              </button>
            </div>

            <div className="space-y-3">
              <div>
                <label className="text-xs font-medium text-foreground block mb-1">
                  Requested / Worked Time
                </label>
                <div className="p-2.5 rounded-lg bg-muted/30 border border-border text-xs text-muted-foreground font-mono">
                  {adjustingItem.actualWorkedMinutes > 0 ? adjustingItem.actualWorkedMinutes : adjustingItem.authorizedMinutes} minutes (
                  {((adjustingItem.actualWorkedMinutes > 0 ? adjustingItem.actualWorkedMinutes : adjustingItem.authorizedMinutes) / 60).toFixed(2)} hours)
                </div>
              </div>

              <div>
                <label className="text-xs font-medium text-foreground block mb-1">
                  Approved Minutes *
                </label>
                <input
                  type="number"
                  min="0"
                  step="5"
                  value={adjustedMinutes}
                  onChange={(e) => setAdjustedMinutes(parseInt(e.target.value) || 0)}
                  className="w-full px-3 py-1.5 text-xs font-mono rounded-lg border border-border bg-background text-foreground focus:outline-hidden focus:ring-2 focus:ring-primary/20"
                />
                <span className="text-[11px] text-muted-foreground mt-0.5 block">
                  = {(adjustedMinutes / 60).toFixed(2)} approved hours
                </span>
              </div>

              <div>
                <label className="text-xs font-medium text-foreground block mb-1">
                  Approval Notes (Optional)
                </label>
                <input
                  type="text"
                  placeholder="e.g. Capped to agreed 2.0h window..."
                  value={adjustNote}
                  onChange={(e) => setAdjustNote(e.target.value)}
                  className="w-full px-3 py-1.5 text-xs rounded-lg border border-border bg-background text-foreground focus:outline-hidden focus:ring-2 focus:ring-primary/20"
                />
              </div>
            </div>

            <div className="flex items-center justify-end gap-2 pt-2 border-t border-border">
              <button
                onClick={() => setAdjustingItem(null)}
                className="px-3 py-1.5 text-xs font-medium rounded-lg border border-border text-foreground hover:bg-muted cursor-pointer"
              >
                Cancel
              </button>
              <button
                onClick={handleAdjustApproveSubmit}
                disabled={approveMutation.isPending}
                className="px-4 py-1.5 text-xs font-medium rounded-lg bg-primary text-primary-foreground hover:bg-primary/90 cursor-pointer"
              >
                {approveMutation.isPending ? "Approving..." : "Approve Adjusted Time"}
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Rejection Reason Modal */}
      {rejectingItem && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 backdrop-blur-xs p-4 animate-in fade-in duration-150">
          <div className="w-full max-w-md bg-card border border-border rounded-xl shadow-2xl p-5 space-y-4">
            <div className="flex items-center justify-between border-b border-border pb-3">
              <div>
                <h3 className="text-sm font-semibold text-rose-600 dark:text-rose-400 flex items-center gap-1.5">
                  <XCircle className="w-4 h-4" /> Reject Overtime Request
                </h3>
                <p className="text-xs text-muted-foreground">
                  {rejectingItem.employeeName} ({rejectingItem.workDate})
                </p>
              </div>
              <button
                onClick={() => setRejectingItem(null)}
                className="p-1 rounded-md text-muted-foreground hover:text-foreground cursor-pointer"
              >
                <X className="w-4 h-4" />
              </button>
            </div>

            <div>
              <label className="text-xs font-medium text-foreground block mb-1">
                Mandatory Rejection Reason *
              </label>
              <textarea
                rows={3}
                value={rejectionReason}
                onChange={(e) => setRejectionReason(e.target.value)}
                placeholder="e.g. Unapproved stay after shift or break time discrepancy..."
                className="w-full px-3 py-2 text-xs rounded-lg border border-border bg-background text-foreground focus:outline-hidden focus:ring-2 focus:ring-primary/20"
                required
              />
            </div>

            <div className="flex items-center justify-end gap-2 pt-2 border-t border-border">
              <button
                onClick={() => setRejectingItem(null)}
                className="px-3 py-1.5 text-xs font-medium rounded-lg border border-border text-foreground hover:bg-muted cursor-pointer"
              >
                Cancel
              </button>
              <button
                onClick={handleRejectSubmit}
                disabled={rejectMutation.isPending}
                className="px-4 py-1.5 text-xs font-medium rounded-lg bg-rose-600 text-white hover:bg-rose-700 cursor-pointer"
              >
                {rejectMutation.isPending ? "Rejecting..." : "Confirm Rejection"}
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Pre-Authorization Registration Modal */}
      {isPreApprovalModalOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 backdrop-blur-xs p-4 animate-in fade-in duration-150">
          <div className="w-full max-w-md bg-card border border-border rounded-xl shadow-2xl p-6 space-y-4">
            <div className="flex items-center justify-between border-b border-border pb-3">
              <div>
                <h3 className="text-base font-semibold text-foreground flex items-center gap-1.5">
                  <ShieldCheck className="w-5 h-5 text-primary" /> Pre-Authorize Overtime
                </h3>
                <p className="text-xs text-muted-foreground">
                  Grant advance permission for an employee to work overtime.
                </p>
              </div>
              <button
                onClick={() => setIsPreApprovalModalOpen(false)}
                className="p-1 rounded-md text-muted-foreground hover:text-foreground cursor-pointer"
              >
                <X className="w-4 h-4" />
              </button>
            </div>

            <form onSubmit={handleCreatePreApprovalSubmit} className="space-y-4">
              <div>
                <label className="text-xs font-medium text-foreground block mb-1">
                  Employee *
                </label>
                <select
                  value={preEmpId}
                  onChange={(e) => setPreEmpId(e.target.value)}
                  className="w-full px-3 py-2 text-xs rounded-lg border border-border bg-background text-foreground focus:outline-hidden focus:ring-2 focus:ring-primary/20"
                  required
                >
                  <option value="">Select an employee...</option>
                  {employees.map((e) => (
                    <option key={e.id} value={e.id}>
                      {e.fullName} ({e.code || "EMP"}) {e.departmentName ? `• ${e.departmentName}` : ""}
                    </option>
                  ))}
                </select>
              </div>

              <div>
                <label className="text-xs font-medium text-foreground block mb-1">
                  Scheduled Work Date *
                </label>
                <input
                  type="date"
                  value={preDate}
                  onChange={(e) => setPreDate(e.target.value)}
                  className="w-full px-3 py-2 text-xs rounded-lg border border-border bg-background text-foreground focus:outline-hidden focus:ring-2 focus:ring-primary/20"
                  required
                />
              </div>

              <div>
                <label className="text-xs font-medium text-foreground block mb-1">
                  Authorized Overtime Minutes *
                </label>
                <input
                  type="number"
                  min="15"
                  step="15"
                  value={preMinutes}
                  onChange={(e) => setPreMinutes(parseInt(e.target.value) || 0)}
                  className="w-full px-3 py-2 text-xs font-mono rounded-lg border border-border bg-background text-foreground focus:outline-hidden focus:ring-2 focus:ring-primary/20"
                  required
                />
                <span className="text-[11px] text-muted-foreground mt-0.5 block">
                  = {(preMinutes / 60).toFixed(2)} authorized hours
                </span>
              </div>

              <div>
                <label className="text-xs font-medium text-foreground block mb-1">
                  Business Reason / Task *
                </label>
                <input
                  type="text"
                  placeholder="e.g. Scheduled emergency equipment maintenance..."
                  value={preReason}
                  onChange={(e) => setPreReason(e.target.value)}
                  className="w-full px-3 py-2 text-xs rounded-lg border border-border bg-background text-foreground focus:outline-hidden focus:ring-2 focus:ring-primary/20"
                  required
                />
              </div>

              <div className="flex items-center justify-end gap-2 pt-2 border-t border-border">
                <button
                  type="button"
                  onClick={() => setIsPreApprovalModalOpen(false)}
                  className="px-3 py-1.5 text-xs font-medium rounded-lg border border-border text-foreground hover:bg-muted cursor-pointer"
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={createPreApprovalMutation.isPending}
                  className="px-4 py-1.5 text-xs font-medium rounded-lg bg-primary text-primary-foreground hover:bg-primary/90 cursor-pointer"
                >
                  {createPreApprovalMutation.isPending ? "Creating..." : "Save Pre-Authorization"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  )
}
