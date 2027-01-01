import { useEffect, useState } from "react"
import { Link, useNavigate } from "react-router-dom"
import {
  Edit2,
  Eye,
  Loader2,
  PackageCheck,
  Plus,
  Printer,
  RotateCcw,
  Search,
  Trash2,
} from "lucide-react"
import { toast } from "sonner"
import { getGoodsReceiptForPrint } from "@/api/goods-receipts.api"
import { useDefinitionList } from "@/hooks"
import {
  useDeleteGoodsReceipt,
  useGetGoodsReceipts,
} from "@/hooks/useGoodsReceipts"
import { formatDecimalQuantity } from "@/lib/number-format"
import { useAuthStore } from "@/stores/auth.store"
import { Badge } from "@/components/ui/badge"
import type { WarehouseDto } from "@/types/definition.types"
import type { GoodsReceiptListDto, GoodsReceiptPrintDto } from "@/types/goods-receipt.types"
import { GoodsReceiptPrintModal } from "./GoodsReceiptPrintModal"

const PAGE_SIZE = 20

export default function GoodsReceiptsListPage() {
  const navigate = useNavigate()
  const permissions = useAuthStore((s) => s.currentUser?.permissions ?? [])
  const canCreate = permissions.includes("GoodsReceipts.Create")
  const canEdit = permissions.includes("GoodsReceipts.Edit")
  const canDelete = permissions.includes("GoodsReceipts.Delete")
  const canPrint = permissions.includes("GoodsReceipts.Print")

  const [searchQuery, setSearchQuery] = useState("")
  const [debouncedSearch, setDebouncedSearch] = useState("")
  const [warehouseId, setWarehouseId] = useState("")
  const [dateFrom, setDateFrom] = useState("")
  const [dateTo, setDateTo] = useState("")
  const [page, setPage] = useState(1)

  const [toDelete, setToDelete] = useState<GoodsReceiptListDto | null>(null)
  const [deleteReason, setDeleteReason] = useState("")
  const [printData, setPrintData] = useState<GoodsReceiptPrintDto | null>(null)
  const [printingId, setPrintingId] = useState<string | null>(null)

  useEffect(() => {
    const t = setTimeout(() => {
      setDebouncedSearch(searchQuery)
      setPage(1)
    }, 300)
    return () => clearTimeout(t)
  }, [searchQuery])

  // Keyboard shortcut: Alt+N or Ctrl+Shift+N -> New GRN
  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if (!canCreate) return
      if ((e.altKey && e.key.toLowerCase() === "n") || (e.ctrlKey && e.shiftKey && e.key.toLowerCase() === "n")) {
        e.preventDefault()
        navigate("/purchases/grns/new")
      }
    }
    window.addEventListener("keydown", onKeyDown)
    return () => window.removeEventListener("keydown", onKeyDown)
  }, [canCreate, navigate])

  const { data: warehousesData } = useDefinitionList("warehouses", { pageSize: 100 })
  const warehouses = ((warehousesData?.items ?? []) as unknown as WarehouseDto[]).filter(
    (w) => w.status === "Active"
  )

  const { data: pagedData, isLoading } = useGetGoodsReceipts({
    page,
    pageSize: PAGE_SIZE,
    search: debouncedSearch || undefined,
    warehouseId: warehouseId || undefined,
    dateFrom: dateFrom || undefined,
    dateTo: dateTo || undefined,
  })

  const deleteMutation = useDeleteGoodsReceipt()

  const items = pagedData?.items ?? []
  const totalCount = pagedData?.totalCount ?? 0
  const totalPages = Math.max(1, Math.ceil(totalCount / PAGE_SIZE))

  const handleOpenPrint = async (id: string) => {
    setPrintingId(id)
    try {
      const dto = await getGoodsReceiptForPrint(id)
      setPrintData(dto)
    } catch (err: unknown) {
      const msg =
        (err as { response?: { data?: { message?: string } } })?.response?.data?.message ||
        "Failed to load GRN for print"
      toast.error(msg)
    } finally {
      setPrintingId(null)
    }
  }

  const resetFilters = () => {
    setSearchQuery("")
    setDebouncedSearch("")
    setWarehouseId("")
    setDateFrom("")
    setDateTo("")
    setPage(1)
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div>
          <p className="text-xs font-medium text-slate-400">
            Purchasing / Goods Receiving Notes
          </p>
          <div className="flex items-center gap-3 mt-1">
            <h1 className="text-2xl font-bold text-slate-900 tracking-tight">
              Goods Receiving Notes
            </h1>
            <span className="px-2.5 py-0.5 text-xs font-semibold rounded-full bg-slate-100 text-slate-600">
              {totalCount} total
            </span>
          </div>
        </div>

        {canCreate && (
          <button
            type="button"
            onClick={() => navigate("/purchases/grns/new")}
            title="New GRN (Alt+N)"
            className="inline-flex items-center gap-2 px-4 py-2.5 bg-blue-600 hover:bg-blue-700 text-white rounded-xl text-sm font-semibold shadow-sm transition-colors cursor-pointer"
          >
            <Plus className="w-4 h-4" />
            <span>New GRN</span>
            <kbd className="hidden sm:inline-block ml-1 px-1.5 py-0.5 text-[10px] font-mono bg-blue-500/50 rounded">
              Alt+N
            </kbd>
          </button>
        )}
      </div>

      {/* Filters */}
      <div className="bg-white border border-slate-200 rounded-2xl p-4 shadow-xs flex flex-col lg:flex-row gap-3">
        <div className="relative flex-1">
          <Search className="w-4 h-4 text-slate-400 absolute left-3.5 top-1/2 -translate-y-1/2" />
          <input
            type="text"
            value={searchQuery}
            onChange={(e) => setSearchQuery(e.target.value)}
            placeholder="Search GRN, PO, vendor or DC no..."
            className="w-full pl-10 pr-4 py-2 text-sm border border-slate-200 rounded-xl focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
          />
        </div>

        <select
          value={warehouseId}
          onChange={(e) => {
            setWarehouseId(e.target.value)
            setPage(1)
          }}
          className="px-3.5 py-2 text-sm border border-slate-200 rounded-xl bg-white focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
        >
          <option value="">All Warehouses</option>
          {warehouses.map((w) => (
            <option key={w.id} value={w.id}>
              {w.name}
            </option>
          ))}
        </select>

        <input
          type="date"
          value={dateFrom}
          onChange={(e) => {
            setDateFrom(e.target.value)
            setPage(1)
          }}
          aria-label="Date from"
          className="px-3 py-2 text-sm border border-slate-200 rounded-xl bg-white focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
        />

        <input
          type="date"
          value={dateTo}
          onChange={(e) => {
            setDateTo(e.target.value)
            setPage(1)
          }}
          aria-label="Date to"
          className="px-3 py-2 text-sm border border-slate-200 rounded-xl bg-white focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
        />

        {(searchQuery || warehouseId || dateFrom || dateTo) && (
          <button
            type="button"
            onClick={resetFilters}
            className="inline-flex items-center gap-1.5 px-3 py-2 text-xs font-semibold text-slate-600 hover:text-slate-900 border border-slate-200 rounded-xl hover:bg-slate-50 cursor-pointer"
          >
            <RotateCcw className="w-3.5 h-3.5" /> Reset
          </button>
        )}
      </div>

      {/* Table */}
      <div className="bg-white border border-slate-200 rounded-2xl shadow-xs overflow-hidden">
        {isLoading ? (
          <div className="flex items-center justify-center py-16 text-slate-400">
            <Loader2 className="w-6 h-6 animate-spin mr-2" /> Loading goods receiving notes...
          </div>
        ) : items.length === 0 ? (
          <div className="text-center py-16 px-4">
            <PackageCheck className="w-10 h-10 text-slate-300 mx-auto mb-3" />
            <p className="text-sm font-semibold text-slate-700">No goods receiving notes found</p>
            <p className="text-xs text-slate-400 mt-1">
              {canCreate
                ? "Create a new GRN or receive goods from an approved Purchase Order."
                : "Adjust your search or filters to find matching GRNs."}
            </p>
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left border-collapse text-sm">
              <thead>
                <tr className="bg-slate-50 border-b border-slate-200 text-[11px] font-bold uppercase tracking-wider text-slate-500">
                  <th className="py-3 px-4">GRN No.</th>
                  <th className="py-3 px-4">Date</th>
                  <th className="py-3 px-4">Purchase Order</th>
                  <th className="py-3 px-4">Vendor</th>
                  <th className="py-3 px-4">Delivery Challan (DC)</th>
                  <th className="py-3 px-4">Warehouse</th>
                  <th className="py-3 px-4 text-right">Total Qty</th>
                  <th className="py-3 px-4">Status</th>
                  <th className="py-3 px-4 text-right">Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {items.map((grn) => (
                  <tr key={grn.id} className="hover:bg-slate-50/70 transition-colors">
                    <td className="py-3 px-4 font-mono font-bold text-blue-600 whitespace-nowrap">
                      <Link to={`/purchases/grns/${grn.id}`} className="hover:underline">
                        {grn.receiptNumber}
                      </Link>
                    </td>
                    <td className="py-3 px-4 text-slate-600 whitespace-nowrap">
                      {new Date(grn.receiptDate).toLocaleDateString()}
                    </td>
                    <td className="py-3 px-4 whitespace-nowrap">
                      <Link
                        to={`/purchases/${grn.purchaseOrderId}`}
                        className="font-mono text-xs font-semibold px-2 py-1 rounded-md bg-slate-100 text-slate-700 hover:bg-blue-50 hover:text-blue-700"
                      >
                        {grn.purchaseOrderNumber}
                      </Link>
                    </td>
                    <td className="py-3 px-4">
                      <div className="font-medium text-slate-900">{grn.vendorName}</div>
                      <div className="text-[11px] text-slate-400 font-mono">{grn.vendorCode}</div>
                    </td>
                    <td className="py-3 px-4 font-mono text-xs text-slate-800 whitespace-nowrap">
                      {grn.dcNumber}
                    </td>
                    <td className="py-3 px-4 text-slate-700 whitespace-nowrap">
                      <span className="px-2 py-0.5 rounded-md bg-slate-100 text-xs font-medium">
                        {grn.warehouseName}
                      </span>
                    </td>
                    <td className="py-3 px-4 text-right font-mono font-semibold text-slate-900 whitespace-nowrap">
                      {grn.unitTotals
                        .map((ut) => `${formatDecimalQuantity(ut.totalQuantity)} ${ut.unitShortName}`)
                        .join(" · ")}
                    </td>
                    <td className="py-3 px-4 whitespace-nowrap">
                      <div className="flex items-center gap-1.5">
                        <Badge variant="success">{grn.status}</Badge>
                        {grn.isInvoiced && <Badge variant="info">Invoiced</Badge>}
                      </div>
                    </td>
                    <td className="py-3 px-4 text-right whitespace-nowrap">
                      <div className="inline-flex items-center gap-1">
                        <button
                          type="button"
                          onClick={() => navigate(`/purchases/grns/${grn.id}`)}
                          title="View GRN"
                          className="p-1.5 rounded-lg text-slate-500 hover:text-blue-600 hover:bg-blue-50 cursor-pointer"
                        >
                          <Eye className="w-4 h-4" />
                        </button>

                        {canPrint && (
                          <button
                            type="button"
                            disabled={printingId === grn.id}
                            onClick={() => handleOpenPrint(grn.id)}
                            title="Print GRN"
                            className="p-1.5 rounded-lg text-slate-500 hover:text-slate-900 hover:bg-slate-100 disabled:opacity-50 cursor-pointer"
                          >
                            {printingId === grn.id ? (
                              <Loader2 className="w-4 h-4 animate-spin" />
                            ) : (
                              <Printer className="w-4 h-4" />
                            )}
                          </button>
                        )}

                        {canEdit && (
                          <button
                            type="button"
                            disabled={!grn.canModify}
                            onClick={() => navigate(`/purchases/grns/${grn.id}/edit`)}
                            title={
                              grn.canModify
                                ? "Edit GRN"
                                : grn.modifyBlockedReason || "Cannot edit this GRN"
                            }
                            className="p-1.5 rounded-lg text-slate-500 hover:text-amber-600 hover:bg-amber-50 disabled:opacity-35 disabled:cursor-not-allowed cursor-pointer"
                          >
                            <Edit2 className="w-4 h-4" />
                          </button>
                        )}

                        {canDelete && (
                          <button
                            type="button"
                            disabled={!grn.canModify}
                            onClick={() => {
                              setToDelete(grn)
                              setDeleteReason("")
                            }}
                            title={
                              grn.canModify
                                ? "Delete GRN"
                                : grn.modifyBlockedReason || "Cannot delete this GRN"
                            }
                            className="p-1.5 rounded-lg text-slate-500 hover:text-rose-600 hover:bg-rose-50 disabled:opacity-35 disabled:cursor-not-allowed cursor-pointer"
                          >
                            <Trash2 className="w-4 h-4" />
                          </button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {totalPages > 1 && (
          <div className="px-4 py-3 border-t border-slate-200 flex items-center justify-between text-xs text-slate-500 bg-slate-50/50">
            <span>
              Showing {(page - 1) * PAGE_SIZE + 1} to {Math.min(page * PAGE_SIZE, totalCount)} of{" "}
              {totalCount} entries
            </span>
            <div className="flex items-center gap-1.5">
              <button
                type="button"
                disabled={page <= 1}
                onClick={() => setPage((p) => p - 1)}
                className="px-3 py-1.5 border border-slate-200 rounded-lg bg-white disabled:opacity-40 cursor-pointer"
              >
                Previous
              </button>
              <span className="px-2 font-semibold text-slate-700">
                Page {page} / {totalPages}
              </span>
              <button
                type="button"
                disabled={page >= totalPages}
                onClick={() => setPage((p) => p + 1)}
                className="px-3 py-1.5 border border-slate-200 rounded-lg bg-white disabled:opacity-40 cursor-pointer"
              >
                Next
              </button>
            </div>
          </div>
        )}
      </div>

      {/* Delete Confirmation Modal */}
      {toDelete && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4">
          <div className="bg-white rounded-2xl border border-slate-200 max-w-md w-full p-6 space-y-4 shadow-xl">
            <h3 className="text-lg font-bold text-slate-900">Delete Goods Receiving Note</h3>
            <p className="text-xs text-slate-600 leading-relaxed">
              Deleting <span className="font-mono font-bold">{toDelete.receiptNumber}</span> will
              reverse received stock, average cost, reservations, and restore pending balances on{" "}
              <span className="font-mono font-bold">{toDelete.purchaseOrderNumber}</span>. The
              deleted record is retained for audit history.
            </p>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">
                Reason (optional)
              </label>
              <input
                type="text"
                value={deleteReason}
                onChange={(e) => setDeleteReason(e.target.value)}
                placeholder="e.g., Incorrect DC or wrong quantity entered"
                className="w-full px-3 py-2 text-sm border border-slate-200 rounded-xl focus:outline-none focus:ring-2 focus:ring-rose-500/20 focus:border-rose-500"
              />
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <button
                type="button"
                onClick={() => setToDelete(null)}
                className="px-4 py-2 text-xs font-semibold text-slate-600 border border-slate-200 rounded-xl hover:bg-slate-50 cursor-pointer"
              >
                Cancel
              </button>
              <button
                type="button"
                disabled={deleteMutation.isPending}
                onClick={() => {
                  deleteMutation.mutate(
                    {
                      id: toDelete.id,
                      data: { reason: deleteReason.trim() || null },
                    },
                    { onSuccess: () => setToDelete(null) }
                  )
                }}
                className="inline-flex items-center gap-1.5 px-4 py-2 text-xs font-bold text-white bg-rose-600 hover:bg-rose-700 rounded-xl disabled:opacity-50 cursor-pointer"
              >
                {deleteMutation.isPending && <Loader2 className="w-3.5 h-3.5 animate-spin" />}
                Delete & Reverse
              </button>
            </div>
          </div>
        </div>
      )}

      <GoodsReceiptPrintModal
        isOpen={!!printData}
        onClose={() => setPrintData(null)}
        grn={printData}
      />
    </div>
  )
}
