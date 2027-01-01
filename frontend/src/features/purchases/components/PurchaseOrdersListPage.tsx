import { useEffect, useState } from "react"
import { useNavigate } from "react-router-dom"
import {
  Edit2,
  Eye,
  Loader2,
  Plus,
  Search,
  ShoppingCart,
  Trash2,
} from "lucide-react"
import {
  useDeletePurchaseOrderDraft,
  useGetPurchaseOrders,
} from "@/hooks/usePurchaseOrders"
import { useAuthStore } from "@/stores/auth.store"
import { Badge } from "@/components/ui/badge"
import {
  formatPurchaseOrderStatusLabel,
  getPurchaseOrderStatusVariant,
  type PurchaseOrderListDto,
} from "@/types/purchase-order.types"

const PAGE_SIZE = 20

const STATUS_OPTIONS = [
  { value: "", label: "All Statuses" },
  { value: "Draft", label: "Draft" },
  { value: "Approved", label: "Approved" },
  { value: "PartiallyReceived", label: "Partially Received" },
  { value: "Closed", label: "Closed" },
  { value: "Cancelled", label: "Cancelled" },
]

export default function PurchaseOrdersListPage() {
  const navigate = useNavigate()
  const permissions = useAuthStore((s) => s.currentUser?.permissions ?? [])
  const canManage = permissions.includes("Purchases.Manage")

  const [searchQuery, setSearchQuery] = useState("")
  const [debouncedSearch, setDebouncedSearch] = useState("")
  const [statusFilter, setStatusFilter] = useState("")
  const [page, setPage] = useState(1)
  const [toDelete, setToDelete] = useState<PurchaseOrderListDto | null>(null)

  useEffect(() => {
    const t = setTimeout(() => setDebouncedSearch(searchQuery), 300)
    return () => clearTimeout(t)
  }, [searchQuery])

  const { data: pagedData, isLoading } = useGetPurchaseOrders({
    page,
    pageSize: PAGE_SIZE,
    search: debouncedSearch || undefined,
    status: statusFilter || undefined,
  })

  const deleteMutation = useDeletePurchaseOrderDraft()

  const items = pagedData?.items ?? []
  const totalCount = pagedData?.totalCount ?? 0
  const totalPages = pagedData?.totalPages ?? 0
  const currentPage = pagedData?.page ?? 1

  const formatDate = (dateStr: string | null) => {
    if (!dateStr) return "—"
    return new Date(dateStr).toLocaleDateString("en-US", {
      year: "numeric",
      month: "short",
      day: "numeric",
    })
  }

  const formatMoney = (value: number) =>
    new Intl.NumberFormat("en-US", {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    }).format(value)

  return (
    <div className="space-y-6 select-none">
      <div className="flex items-center gap-2 text-xs text-slate-500 font-medium">
        <span>Home</span>
        <span>/</span>
        <span>Purchasing</span>
        <span>/</span>
        <span className="text-slate-800">Purchase Orders</span>
      </div>

      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 font-display">Purchase Orders</h1>
          <p className="text-sm text-slate-500 mt-1">
            Create vendor purchase orders from confirmed bills of material, approve orders, and receive stock.
          </p>
        </div>
        {canManage && (
          <button
            type="button"
            onClick={() => navigate("/purchases/new")}
            className="inline-flex items-center gap-2 px-4 py-2 bg-blue-600 text-white rounded-lg text-xs font-bold hover:bg-blue-700 shadow-sm transition-all active:scale-95 cursor-pointer self-start sm:self-auto"
          >
            <Plus className="w-4 h-4" /> New Purchase Order
          </button>
        )}
      </div>

      <div className="bg-white rounded-2xl border border-slate-100 shadow-sm overflow-hidden">
        <div className="p-5 border-b border-slate-100 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
          <div className="flex items-center gap-3 flex-wrap">
            <div className="relative w-full sm:w-72">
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
                placeholder="Search PO #, vendor, or reference..."
                className="w-full pl-9 pr-4 py-2 border border-slate-200 rounded-lg text-xs text-slate-700 focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
              />
            </div>

            <select
              aria-label="Filter by status"
              value={statusFilter}
              onChange={(e) => {
                setStatusFilter(e.target.value)
                setPage(1)
              }}
              className="px-3 py-2 border border-slate-200 rounded-lg text-xs font-semibold text-slate-700 bg-white focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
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
            <div className="py-16 text-center space-y-2">
              <ShoppingCart className="w-8 h-8 text-slate-300 mx-auto" />
              <p className="text-sm font-semibold text-slate-500">No purchase orders found</p>
              <p className="text-xs text-slate-400">
                Create a purchase order and pull items from a confirmed Bill of Material.
              </p>
            </div>
          ) : (
            <table className="w-full text-left border-collapse">
              <thead>
                <tr className="bg-slate-50 border-b border-slate-100 text-[10px] font-bold text-slate-400 uppercase tracking-wider">
                  <th className="px-6 py-3.5">PO #</th>
                  <th className="px-4 py-3.5">Order Date</th>
                  <th className="px-4 py-3.5">Vendor</th>
                  <th className="px-4 py-3.5">Warehouse</th>
                  <th className="px-4 py-3.5">Expected Delivery</th>
                  <th className="px-4 py-3.5 text-center">Items</th>
                  <th className="px-4 py-3.5 text-right">Total (PKR)</th>
                  <th className="px-4 py-3.5">Status</th>
                  <th className="px-6 py-3.5 text-right">Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-50 text-xs font-semibold text-slate-700">
                {items.map((po) => (
                  <tr key={po.id} className="hover:bg-slate-50/70 transition-colors">
                    <td className="px-6 py-4 font-mono font-bold text-blue-600">
                      <button
                        type="button"
                        onClick={() => navigate(`/purchases/${po.id}`)}
                        className="hover:underline cursor-pointer"
                      >
                        {po.purchaseOrderNumber}
                      </button>
                    </td>
                    <td className="px-4 py-4 text-slate-600">{formatDate(po.orderDate)}</td>
                    <td className="px-4 py-4">
                      <div className="font-bold text-slate-900">{po.vendorName}</div>
                      <div className="text-[11px] font-mono text-slate-400">{po.vendorCode}</div>
                    </td>
                    <td className="px-4 py-4 text-slate-600">{po.warehouseName}</td>
                    <td className="px-4 py-4 text-slate-500">
                      {formatDate(po.expectedDeliveryDate)}
                    </td>
                    <td className="px-4 py-4 text-center font-mono">{po.itemCount}</td>
                    <td className="px-4 py-4 text-right font-mono font-bold text-slate-900">
                      {formatMoney(po.totalAmount)}
                    </td>
                    <td className="px-4 py-4">
                      <Badge variant={getPurchaseOrderStatusVariant(po.status)}>
                        {formatPurchaseOrderStatusLabel(po.status)}
                      </Badge>
                    </td>
                    <td className="px-6 py-4">
                      <div className="flex items-center justify-end gap-1.5">
                        <button
                          type="button"
                          onClick={() => navigate(`/purchases/${po.id}`)}
                          title="View Purchase Order"
                          className="p-1.5 hover:bg-slate-100 text-slate-500 hover:text-slate-700 rounded-lg cursor-pointer"
                        >
                          <Eye className="w-3.5 h-3.5" />
                        </button>
                        {canManage && po.status === "Draft" && (
                          <>
                            <button
                              type="button"
                              onClick={() => navigate(`/purchases/${po.id}/edit`)}
                              title="Edit Draft"
                              className="p-1.5 hover:bg-blue-50 text-blue-600 rounded-lg cursor-pointer"
                            >
                              <Edit2 className="w-3.5 h-3.5" />
                            </button>
                            <button
                              type="button"
                              onClick={() => setToDelete(po)}
                              title="Delete Draft"
                              className="p-1.5 hover:bg-rose-50 text-slate-400 hover:text-rose-600 rounded-lg cursor-pointer"
                            >
                              <Trash2 className="w-3.5 h-3.5" />
                            </button>
                          </>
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

      {toDelete && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-slate-900/40 backdrop-blur-xs">
          <div
            role="dialog"
            aria-modal="true"
            className="bg-white rounded-2xl border border-slate-100 shadow-2xl max-w-md w-full p-6 space-y-4"
          >
            <h3 className="text-base font-bold text-slate-900">Delete Purchase Order Draft?</h3>
            <p className="text-xs text-slate-600">
              Delete draft <span className="font-mono font-bold">{toDelete.purchaseOrderNumber}</span>? Any linked bill of material items will immediately return to Pending.
            </p>
            <div className="flex justify-end gap-2">
              <button
                type="button"
                onClick={() => setToDelete(null)}
                className="px-4 py-2 rounded-lg border border-slate-200 text-xs font-bold text-slate-700 hover:bg-slate-50 cursor-pointer"
              >
                Cancel
              </button>
              <button
                type="button"
                disabled={deleteMutation.isPending}
                onClick={() =>
                  deleteMutation.mutate(toDelete.id, { onSuccess: () => setToDelete(null) })
                }
                className="px-4 py-2 rounded-lg bg-rose-600 text-white text-xs font-bold hover:bg-rose-700 disabled:opacity-50 cursor-pointer"
              >
                {deleteMutation.isPending ? "Deleting..." : "Delete"}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
