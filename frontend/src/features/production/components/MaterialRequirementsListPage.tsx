import { useEffect, useState } from "react"
import { useNavigate } from "react-router-dom"
import {
  ClipboardList,
  Edit2,
  Eye,
  Loader2,
  Plus,
  Search,
  Trash2,
  XCircle,
} from "lucide-react"
import {
  useCancelMaterialRequirement,
  useDeleteMaterialRequirementDraft,
  useGetMaterialRequirements,
} from "@/hooks/useMaterialRequirements"
import { useAuthStore } from "@/stores/auth.store"
import { Badge } from "@/components/ui/badge"
import {
  getMaterialRequirementStatusVariant,
  type MaterialRequirementListDto,
} from "@/types/material-requirement.types"

const PAGE_SIZE = 20

const STATUS_OPTIONS = [
  { value: "", label: "All Statuses" },
  { value: "Draft", label: "Draft" },
  { value: "Confirmed", label: "Confirmed" },
  { value: "Cancelled", label: "Cancelled" },
]

export default function MaterialRequirementsListPage() {
  const navigate = useNavigate()
  const permissions = useAuthStore((s) => s.currentUser?.permissions ?? [])
  const canManage = permissions.includes("Production.Manage")

  const [searchQuery, setSearchQuery] = useState("")
  const [debouncedSearch, setDebouncedSearch] = useState("")
  const [statusFilter, setStatusFilter] = useState("")
  const [page, setPage] = useState(1)
  const [requirementToDelete, setRequirementToDelete] =
    useState<MaterialRequirementListDto | null>(null)
  const [requirementToCancel, setRequirementToCancel] =
    useState<MaterialRequirementListDto | null>(null)

  useEffect(() => {
    const timer = setTimeout(() => setDebouncedSearch(searchQuery), 300)
    return () => clearTimeout(timer)
  }, [searchQuery])

  const { data: pagedData, isLoading } = useGetMaterialRequirements({
    page,
    pageSize: PAGE_SIZE,
    search: debouncedSearch || undefined,
    status: statusFilter || undefined,
  })

  const deleteMutation = useDeleteMaterialRequirementDraft()
  const cancelMutation = useCancelMaterialRequirement()

  const items = pagedData?.items ?? []
  const totalCount = pagedData?.totalCount ?? 0
  const totalPages = pagedData?.totalPages ?? 0
  const currentPage = pagedData?.page ?? 1

  const formatDate = (dateStr: string) => {
    const d = new Date(dateStr)
    return d.toLocaleDateString("en-US", {
      year: "numeric",
      month: "short",
      day: "numeric",
    })
  }

  const handleConfirmDelete = () => {
    if (!requirementToDelete) return
    deleteMutation.mutate(requirementToDelete.id, {
      onSuccess: () => setRequirementToDelete(null),
    })
  }

  const handleConfirmCancel = () => {
    if (!requirementToCancel) return
    cancelMutation.mutate(requirementToCancel.id, {
      onSuccess: () => setRequirementToCancel(null),
    })
  }

  return (
    <div className="space-y-6 select-none">
      {/* Breadcrumb */}
      <div className="flex items-center gap-2 text-xs text-slate-500 font-medium">
        <span>Home</span>
        <span>/</span>
        <span>Production</span>
        <span>/</span>
        <span className="text-slate-800">Material Requirements</span>
      </div>

      {/* Header */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 font-display">
            Material Requirements
          </h1>
          <p className="text-sm text-slate-500 mt-1">
            Calculate BOM demand, check warehouse stock, and reserve materials for open sales orders.
          </p>
        </div>
        {canManage && (
          <button
            type="button"
            onClick={() => navigate("/production/material-requirements/new")}
            className="inline-flex items-center gap-2 px-4 py-2 bg-blue-600 text-white rounded-lg text-xs font-bold hover:bg-blue-700 shadow-sm transition-all active:scale-95 cursor-pointer self-start sm:self-auto"
          >
            <Plus className="w-4 h-4" /> New Requirement
          </button>
        )}
      </div>

      {/* Filters & Table Card */}
      <div className="bg-white rounded-2xl border border-slate-100 shadow-sm overflow-hidden">
        <div className="p-5 border-b border-slate-100 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
          <div className="flex items-center gap-3 flex-wrap">
            <div className="relative w-full sm:w-80">
              <span className="absolute inset-y-0 left-0 flex items-center pl-3 pointer-events-none">
                <Search className="h-4 w-4 text-slate-400" />
              </span>
              <input
                type="text"
                value={searchQuery}
                onChange={(e) => {
                  setSearchQuery(e.target.value)
                  setPage(1)
                }}
                placeholder="Search MR #, SO #, customer, or reference..."
                className="w-full pl-9 pr-4 py-2 border border-slate-200 rounded-lg text-xs text-slate-700 focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500 transition-all"
              />
            </div>

            <select
              aria-label="Filter by status"
              value={statusFilter}
              onChange={(e) => {
                setStatusFilter(e.target.value)
                setPage(1)
              }}
              className="px-3 py-2 border border-slate-200 rounded-lg text-xs text-slate-700 focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500 transition-all bg-white"
            >
              {STATUS_OPTIONS.map((opt) => (
                <option key={opt.value} value={opt.value}>
                  {opt.label}
                </option>
              ))}
            </select>
          </div>
        </div>

        <div className="overflow-x-auto">
          {isLoading ? (
            <div className="flex items-center justify-center py-16">
              <Loader2 className="w-6 h-6 text-slate-400 animate-spin" />
            </div>
          ) : items.length === 0 ? (
            <div className="px-6 py-14 text-center space-y-3">
              <div className="w-12 h-12 rounded-2xl bg-slate-50 border border-slate-200 flex items-center justify-center mx-auto text-slate-400">
                <ClipboardList className="w-5 h-5" />
              </div>
              <div>
                <p className="text-sm font-bold text-slate-800">
                  {debouncedSearch || statusFilter
                    ? "No material requirements match your filters"
                    : "No material requirements created yet"}
                </p>
                <p className="text-xs text-slate-500 mt-1">
                  {debouncedSearch || statusFilter
                    ? "Try clearing your search or selecting a different status."
                    : "Create a material requirement from an open sales order to calculate production and purchasing needs."}
                </p>
              </div>
              {canManage && !(debouncedSearch || statusFilter) && (
                <button
                  type="button"
                  onClick={() => navigate("/production/material-requirements/new")}
                  className="inline-flex items-center gap-2 px-4 py-2 bg-blue-600 text-white rounded-lg text-xs font-bold hover:bg-blue-700 shadow-sm transition-all cursor-pointer"
                >
                  <Plus className="w-4 h-4" /> New Requirement
                </button>
              )}
            </div>
          ) : (
            <table className="w-full text-left border-collapse">
              <thead>
                <tr className="bg-slate-50 border-b border-slate-100 text-[10px] font-bold text-slate-400 uppercase tracking-wider">
                  <th className="px-6 py-4">Requirement #</th>
                  <th className="px-6 py-4">Date</th>
                  <th className="px-6 py-4">Sales Order</th>
                  <th className="px-6 py-4">Warehouse</th>
                  <th className="px-6 py-4">Reference</th>
                  <th className="px-6 py-4 text-center">Materials</th>
                  <th className="px-6 py-4">Status</th>
                  <th className="px-6 py-4">Last Updated</th>
                  <th className="px-6 py-4 text-right">Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-50 text-xs font-semibold text-slate-700">
                {items.map((item) => (
                  <tr key={item.id} className="hover:bg-slate-50/60 transition-colors">
                    <td className="px-6 py-4 font-mono text-xs text-blue-600 font-bold">
                      {item.requirementNumber}
                    </td>
                    <td className="px-6 py-4 text-slate-600">
                      {formatDate(item.requirementDate)}
                    </td>
                    <td className="px-6 py-4">
                      <div className="font-mono font-bold text-slate-900">
                        {item.salesOrderNumber}
                      </div>
                      <div className="text-[11px] font-normal text-slate-500">
                        {item.customerName}
                      </div>
                    </td>
                    <td className="px-6 py-4 text-slate-700">{item.warehouseName}</td>
                    <td className="px-6 py-4 text-slate-500">
                      {item.reference || <span className="text-slate-300">—</span>}
                    </td>
                    <td className="px-6 py-4 text-center">
                      <div className="inline-flex items-center gap-1.5">
                        <span className="font-mono text-slate-700">{item.materialCount}</span>
                        {item.shortageCount > 0 && (
                          <Badge variant="danger" className="text-[10px] px-2 py-0">
                            {item.shortageCount} short
                          </Badge>
                        )}
                      </div>
                    </td>
                    <td className="px-6 py-4">
                      <Badge variant={getMaterialRequirementStatusVariant(item.status)}>
                        {item.status}
                      </Badge>
                    </td>
                    <td className="px-6 py-4 text-slate-500">{formatDate(item.lastUpdated)}</td>
                    <td className="px-6 py-4">
                      <div className="flex items-center justify-end gap-1.5">
                        <button
                          type="button"
                          onClick={() =>
                            navigate(`/production/material-requirements/${item.id}`)
                          }
                          className="p-1.5 hover:bg-slate-100 text-slate-500 hover:text-slate-700 rounded-lg transition-colors cursor-pointer"
                          title="View Requirement"
                          aria-label={`View ${item.requirementNumber}`}
                        >
                          <Eye className="w-3.5 h-3.5" />
                        </button>
                        {canManage && item.status === "Draft" && (
                          <>
                            <button
                              type="button"
                              onClick={() =>
                                navigate(`/production/material-requirements/${item.id}/edit`)
                              }
                              className="p-1.5 hover:bg-blue-50 text-blue-600 rounded-lg transition-colors cursor-pointer"
                              title="Edit Draft"
                              aria-label={`Edit ${item.requirementNumber}`}
                            >
                              <Edit2 className="w-3.5 h-3.5" />
                            </button>
                            <button
                              type="button"
                              onClick={() => setRequirementToDelete(item)}
                              className="p-1.5 hover:bg-rose-50 text-slate-400 hover:text-rose-600 rounded-lg transition-colors cursor-pointer"
                              title="Delete Draft"
                              aria-label={`Delete ${item.requirementNumber}`}
                            >
                              <Trash2 className="w-3.5 h-3.5" />
                            </button>
                          </>
                        )}
                        {canManage && item.status === "Confirmed" && (
                          <button
                            type="button"
                            onClick={() => setRequirementToCancel(item)}
                            className="p-1.5 hover:bg-rose-50 text-slate-400 hover:text-rose-600 rounded-lg transition-colors cursor-pointer"
                            title="Cancel Requirement"
                            aria-label={`Cancel ${item.requirementNumber}`}
                          >
                            <XCircle className="w-3.5 h-3.5" />
                          </button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </div>

        <div className="px-6 py-4 bg-slate-50 border-t border-slate-100 flex items-center justify-between text-xs text-slate-500 font-semibold">
          <span>
            Showing {items.length} of {totalCount} records
          </span>
          <div className="flex items-center gap-3">
            {totalPages > 0 && (
              <span>
                Page {currentPage} of {totalPages}
              </span>
            )}
            <div className="flex items-center gap-1">
              <button
                type="button"
                onClick={() => setPage(Math.max(1, page - 1))}
                disabled={page <= 1}
                className="px-2.5 py-1 hover:bg-slate-200 rounded-lg disabled:opacity-30 cursor-pointer"
              >
                Prev
              </button>
              <button
                type="button"
                onClick={() => setPage(Math.min(totalPages, page + 1))}
                disabled={page >= totalPages}
                className="px-2.5 py-1 hover:bg-slate-200 rounded-lg disabled:opacity-30 cursor-pointer"
              >
                Next
              </button>
            </div>
          </div>
        </div>
      </div>

      {/* Delete Draft Modal */}
      {requirementToDelete && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-slate-900/40 backdrop-blur-xs">
          <div
            role="dialog"
            aria-modal="true"
            aria-labelledby="delete-mr-title"
            className="bg-white rounded-2xl border border-slate-100 shadow-2xl max-w-md w-full p-6 space-y-4"
          >
            <h3 id="delete-mr-title" className="text-base font-bold text-slate-900">
              Delete Material Requirement Draft?
            </h3>
            <p className="text-xs text-slate-600 leading-relaxed">
              Are you sure you want to delete draft{" "}
              <strong className="font-mono text-slate-900">
                {requirementToDelete.requirementNumber}
              </strong>{" "}
              for Sales Order{" "}
              <strong className="font-mono text-slate-900">
                {requirementToDelete.salesOrderNumber}
              </strong>
              ?
            </p>
            <div className="flex items-center justify-end gap-2.5 pt-2">
              <button
                type="button"
                onClick={() => setRequirementToDelete(null)}
                disabled={deleteMutation.isPending}
                className="px-4 py-2 rounded-xl text-xs font-semibold text-slate-600 hover:bg-slate-100 cursor-pointer"
              >
                Keep Draft
              </button>
              <button
                type="button"
                onClick={handleConfirmDelete}
                disabled={deleteMutation.isPending}
                className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-rose-600 hover:bg-rose-700 text-white text-xs font-bold shadow-sm disabled:opacity-50 cursor-pointer"
              >
                {deleteMutation.isPending && <Loader2 className="w-3.5 h-3.5 animate-spin" />}
                Delete
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Cancel Confirmed Requirement Modal */}
      {requirementToCancel && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-slate-900/40 backdrop-blur-xs">
          <div
            role="dialog"
            aria-modal="true"
            aria-labelledby="cancel-mr-title"
            className="bg-white rounded-2xl border border-slate-100 shadow-2xl max-w-md w-full p-6 space-y-4"
          >
            <h3 id="cancel-mr-title" className="text-base font-bold text-slate-900">
              Cancel Confirmed Material Requirement?
            </h3>
            <p className="text-xs text-slate-600 leading-relaxed">
              Cancelling{" "}
              <strong className="font-mono text-slate-900">
                {requirementToCancel.requirementNumber}
              </strong>{" "}
              will release all active stock reservations held in{" "}
              <strong className="text-slate-900">{requirementToCancel.warehouseName}</strong> back
              to available inventory.
            </p>
            <div className="flex items-center justify-end gap-2.5 pt-2">
              <button
                type="button"
                onClick={() => setRequirementToCancel(null)}
                disabled={cancelMutation.isPending}
                className="px-4 py-2 rounded-xl text-xs font-semibold text-slate-600 hover:bg-slate-100 cursor-pointer"
              >
                Keep Confirmed
              </button>
              <button
                type="button"
                onClick={handleConfirmCancel}
                disabled={cancelMutation.isPending}
                className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-rose-600 hover:bg-rose-700 text-white text-xs font-bold shadow-sm disabled:opacity-50 cursor-pointer"
              >
                {cancelMutation.isPending && <Loader2 className="w-3.5 h-3.5 animate-spin" />}
                Cancel Requirement
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
