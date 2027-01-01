import { useEffect, useMemo, useState } from "react"
import { useNavigate, useParams, useSearchParams } from "react-router-dom"
import {
  ArrowLeft,
  CheckCircle2,
  FileText,
  Loader2,
  Package,
  PackageCheck,
  Plus,
  Printer,
  Save,
  Trash2,
  XCircle,
} from "lucide-react"
import { toast } from "sonner"
import { useDefinitionList } from "@/hooks"
import {
  useApprovePurchaseOrder,
  useCancelPurchaseOrder,
  useCreatePurchaseOrderDraft,
  useGetPurchaseOrderById,
  useNextPurchaseOrderNumber,
  useShortClosePurchaseOrder,
  useUpdatePurchaseOrderDraft,
} from "@/hooks/usePurchaseOrders"
import { useAuthStore } from "@/stores/auth.store"
import { Badge } from "@/components/ui/badge"
import { Card } from "@/components/ui/card"
import { formatDecimalQuantity, hasAtMostDecimalPlaces } from "@/lib/number-format"
import type { VendorDto, WarehouseDto } from "@/types/definition.types"
import {
  formatPurchaseOrderStatusLabel,
  getPurchaseOrderStatusVariant,
} from "@/types/purchase-order.types"
import { AddFromBomModal, type SelectedBomLine } from "./AddFromBomModal"
import { PurchaseOrderPrintModal } from "./PurchaseOrderPrintModal"

interface DraftLine {
  key: string
  productId: string
  productCode: string
  productName: string
  materialRequirementItemId: string | null
  materialRequirementNumber: string | null
  unitShortName: string
  pendingOnMrQty: number | null
  deliveryDate: string
  description: string
  orderedQuantity: string
  unitPrice: string
  receivedQuantity: number
  pendingToReceiveQty: number
}

const PAYMENT_TERMS_OPTIONS = [
  "Cash / Immediate",
  "7 days",
  "15 days",
  "30 days",
  "45 days",
  "60 days",
  "90 days",
]

export default function PurchaseOrderFormPage() {
  const navigate = useNavigate()
  const { id } = useParams<{ id: string }>()
  const [searchParams] = useSearchParams()
  const preselectedMrId = searchParams.get("materialRequirementId")
  const preselectedWarehouseId = searchParams.get("warehouseId")

  const isNew = !id
  const permissions = useAuthStore((s) => s.currentUser?.permissions ?? [])
  const canManage = permissions.includes("Purchases.Manage")
  const canApprove = permissions.includes("Purchases.Approve")
  const canCreateGrn = permissions.includes("GoodsReceipts.Create") || permissions.includes("Purchases.Receive")
  const canViewGrn = permissions.includes("GoodsReceipts.View")

  const { data: existingOrder, isLoading: isLoadingOrder } = useGetPurchaseOrderById(id ?? null)
  const { data: nextPoNumber } = useNextPurchaseOrderNumber(isNew)
  const { data: vendorsData } = useDefinitionList("vendors", { pageSize: 100 })
  const { data: warehousesData } = useDefinitionList("warehouses", { pageSize: 100 })

  const vendors = ((vendorsData?.items ?? []) as unknown as VendorDto[]).filter(
    (v) => v.status === "Active"
  )
  const warehouses = ((warehousesData?.items ?? []) as unknown as WarehouseDto[]).filter(
    (w) => w.status === "Active"
  )

  const createMutation = useCreatePurchaseOrderDraft()
  const updateMutation = useUpdatePurchaseOrderDraft()
  const approveMutation = useApprovePurchaseOrder()
  const shortCloseMutation = useShortClosePurchaseOrder()
  const cancelMutation = useCancelPurchaseOrder()

  const [vendorId, setVendorId] = useState("")
  const [vendorAddress, setVendorAddress] = useState("")
  const [warehouseId, setWarehouseId] = useState(preselectedWarehouseId ?? "")
  const [orderDate, setOrderDate] = useState(new Date().toISOString().split("T")[0])
  const [expectedDeliveryDate, setExpectedDeliveryDate] = useState("")
  const [paymentTerms, setPaymentTerms] = useState("30 days")
  const [reference, setReference] = useState("")
  const [remarks, setRemarks] = useState("")
  const [lines, setLines] = useState<DraftLine[]>([])

  const [isBomModalOpen, setIsBomModalOpen] = useState(false)
  const [isPrintOpen, setIsPrintOpen] = useState(false)
  const [showCancelConfirm, setShowCancelConfirm] = useState(false)
  const [showShortCloseModal, setShowShortCloseModal] = useState(false)
  const [shortCloseReason, setShortCloseReason] = useState("")
  const [initializedForId, setInitializedForId] = useState<string | null>(null)
  const [didAutoOpenBom, setDidAutoOpenBom] = useState(false)

  useEffect(() => {
    if (!existingOrder || initializedForId === existingOrder.id) return
    setVendorId(existingOrder.vendorId)
    setVendorAddress(existingOrder.vendorAddress ?? "")
    setWarehouseId(existingOrder.warehouseId)
    setOrderDate(existingOrder.orderDate.split("T")[0])
    setExpectedDeliveryDate(
      existingOrder.expectedDeliveryDate ? existingOrder.expectedDeliveryDate.split("T")[0] : ""
    )
    setPaymentTerms(existingOrder.paymentTerms ?? "30 days")
    setReference(existingOrder.reference ?? "")
    setRemarks(existingOrder.remarks ?? "")
    setLines(
      existingOrder.items.map((item) => ({
        key: item.id,
        productId: item.productId,
        productCode: item.productCode,
        productName: item.productName,
        materialRequirementItemId: item.materialRequirementItemId,
        materialRequirementNumber: item.materialRequirementNumber,
        unitShortName: item.unitShortName,
        pendingOnMrQty: item.pendingOnMrQty,
        deliveryDate: item.deliveryDate ? item.deliveryDate.split("T")[0] : "",
        description: item.description ?? item.productName,
        orderedQuantity: String(item.orderedQuantity),
        unitPrice: String(item.unitPrice),
        receivedQuantity: item.receivedQuantity,
        pendingToReceiveQty: item.pendingToReceiveQty,
      }))
    )
    setInitializedForId(existingOrder.id)
  }, [existingOrder, initializedForId])

  useEffect(() => {
    if (isNew && preselectedMrId && !didAutoOpenBom && warehouseId) {
      setIsBomModalOpen(true)
      setDidAutoOpenBom(true)
    }
  }, [isNew, preselectedMrId, didAutoOpenBom, warehouseId])

  const status = existingOrder?.status ?? "Draft"
  const isEditable = (isNew || status === "Draft") && canManage
  const displayPoNumber = existingOrder?.purchaseOrderNumber ?? nextPoNumber ?? "PO-NEW"

  const alreadyAddedMrItemIds = useMemo(
    () =>
      new Set(
        lines
          .map((l) => l.materialRequirementItemId)
          .filter((v): v is string => Boolean(v))
      ),
    [lines]
  )

  const totalAmount = useMemo(
    () =>
      lines.reduce((sum, l) => {
        const qty = Number(l.orderedQuantity) || 0
        const rate = Number(l.unitPrice) || 0
        return sum + qty * rate
      }, 0),
    [lines]
  )

  const handleVendorChange = (nextVendorId: string) => {
    setVendorId(nextVendorId)
    const v = vendors.find((x) => x.id === nextVendorId)
    if (v) {
      setVendorAddress(v.address ?? "")
    }
  }

  const handleAddBomItems = (selected: SelectedBomLine[]) => {
    const additions: DraftLine[] = selected.map(({ bomItem, orderQty }) => ({
      key: `${bomItem.materialRequirementItemId}-${Date.now()}`,
      productId: bomItem.productId,
      productCode: bomItem.productCode,
      productName: bomItem.productName,
      materialRequirementItemId: bomItem.materialRequirementItemId,
      materialRequirementNumber: bomItem.requirementNumber,
      unitShortName: bomItem.unitShortName,
      pendingOnMrQty: bomItem.pendingQty,
      deliveryDate: expectedDeliveryDate || "",
      description: bomItem.defaultDescription || bomItem.productName,
      orderedQuantity: String(orderQty),
      unitPrice: "0",
      receivedQuantity: 0,
      pendingToReceiveQty: orderQty,
    }))
    setLines((prev) => [...prev, ...additions])
  }

  const handleUpdateLine = (key: string, field: keyof DraftLine, value: string) => {
    setLines((prev) => prev.map((l) => (l.key === key ? { ...l, [field]: value } : l)))
  }

  const handleRemoveLine = (key: string) => {
    setLines((prev) => prev.filter((l) => l.key !== key))
  }

  const buildSavePayload = () => {
    if (!vendorId) {
      toast.error("Select a vendor first")
      return null
    }
    if (!warehouseId) {
      toast.error("Select a destination warehouse")
      return null
    }
    if (!orderDate) {
      toast.error("Order date is required")
      return null
    }
    if (lines.length === 0) {
      toast.error("Add at least one item from a bill of material")
      return null
    }

    const reqItems = []
    for (const line of lines) {
      const qty = Number(line.orderedQuantity)
      const rate = Number(line.unitPrice)
      if (!Number.isFinite(qty) || qty <= 0 || !hasAtMostDecimalPlaces(qty, 15)) {
        toast.error(`Enter a valid quantity (max 15 decimals) for ${line.productName}`)
        return null
      }
      if (!Number.isFinite(rate) || rate < 0) {
        toast.error(`Enter a valid non-negative rate for ${line.productName}`)
        return null
      }
      reqItems.push({
        productId: line.productId,
        materialRequirementItemId: line.materialRequirementItemId,
        deliveryDate: line.deliveryDate || expectedDeliveryDate || null,
        description: line.description.trim() || line.productName,
        orderedQuantity: qty,
        unitPrice: rate,
      })
    }

    return {
      vendorId,
      vendorAddress: vendorAddress.trim() || null,
      warehouseId,
      orderDate,
      expectedDeliveryDate: expectedDeliveryDate || null,
      paymentTerms: paymentTerms.trim() || null,
      reference: reference.trim() || null,
      remarks: remarks.trim() || null,
      items: reqItems,
    }
  }

  const handleSaveDraft = () => {
    const payload = buildSavePayload()
    if (!payload) return
    if (isNew) {
      createMutation.mutate(payload, {
        onSuccess: (created) => navigate(`/purchases/${created.id}`),
      })
    } else if (id) {
      updateMutation.mutate({ id, data: payload })
    }
  }

  const handleApprove = () => {
    if (!id) return
    approveMutation.mutate(id)
  }

  const formatMoney = (value: number) =>
    new Intl.NumberFormat("en-US", {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    }).format(value)

  if (!isNew && isLoadingOrder) {
    return (
      <div className="flex items-center justify-center py-20">
        <Loader2 className="w-6 h-6 text-slate-400 animate-spin" />
      </div>
    )
  }

  const isBusy =
    createMutation.isPending ||
    updateMutation.isPending ||
    approveMutation.isPending ||
    shortCloseMutation.isPending ||
    cancelMutation.isPending

  return (
    <div className="space-y-6 select-none print:hidden">
      {/* Breadcrumb */}
      <div className="flex items-center gap-2 text-xs text-slate-500 font-medium">
        <span>Purchasing</span>
        <span>/</span>
        <button
          type="button"
          onClick={() => navigate("/purchases")}
          className="hover:text-slate-800 cursor-pointer"
        >
          Purchase Orders
        </button>
        <span>/</span>
        <span className="text-slate-800">{isNew ? "New" : displayPoNumber}</span>
      </div>

      {/* Header */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div className="flex items-center gap-3">
          <button
            type="button"
            onClick={() => navigate("/purchases")}
            aria-label="Back to Purchase Orders"
            className="p-2 hover:bg-slate-100 rounded-lg transition-colors cursor-pointer"
          >
            <ArrowLeft className="w-4 h-4 text-slate-600" />
          </button>
          <div className="flex items-center gap-3 flex-wrap">
            <h1 className="text-2xl font-bold text-slate-900 font-display font-mono">
              {displayPoNumber}
            </h1>
            <Badge variant={getPurchaseOrderStatusVariant(status)}>
              {formatPurchaseOrderStatusLabel(status)}
            </Badge>
            {existingOrder?.isShortClosed && (
              <Badge variant="warning">Short-Closed</Badge>
            )}
          </div>
        </div>

        <div className="flex items-center gap-2 flex-wrap">
          {existingOrder && (
            <button
              type="button"
              onClick={() => setIsPrintOpen(true)}
              className="inline-flex items-center gap-1.5 px-4 py-2 border border-slate-200 bg-white text-slate-700 hover:bg-slate-50 rounded-lg text-xs font-bold cursor-pointer"
            >
              <Printer className="w-3.5 h-3.5" /> Print
            </button>
          )}

          {isEditable && (
            <button
              type="button"
              disabled={isBusy}
              onClick={handleSaveDraft}
              className="inline-flex items-center gap-1.5 px-4 py-2 border border-slate-200 bg-white text-slate-700 hover:bg-slate-50 rounded-lg text-xs font-bold disabled:opacity-50 cursor-pointer"
            >
              {createMutation.isPending || updateMutation.isPending ? (
                <Loader2 className="w-3.5 h-3.5 animate-spin" />
              ) : (
                <Save className="w-3.5 h-3.5" />
              )}
              Save draft
            </button>
          )}

          {!isNew && status === "Draft" && canApprove && (
            <button
              type="button"
              disabled={isBusy}
              onClick={handleApprove}
              className="inline-flex items-center gap-1.5 px-4 py-2 bg-blue-600 text-white hover:bg-blue-700 rounded-lg text-xs font-bold shadow-sm disabled:opacity-50 cursor-pointer"
            >
              {approveMutation.isPending ? (
                <Loader2 className="w-3.5 h-3.5 animate-spin" />
              ) : (
                <CheckCircle2 className="w-3.5 h-3.5" />
              )}
              Approve order
            </button>
          )}

          {!isNew && (status === "Approved" || status === "PartiallyReceived") && canCreateGrn && (
            <button
              type="button"
              disabled={isBusy}
              onClick={() => navigate(`/purchases/grns/new?purchaseOrderId=${existingOrder!.id}`)}
              className="inline-flex items-center gap-1.5 px-4 py-2 bg-emerald-600 text-white hover:bg-emerald-700 rounded-lg text-xs font-bold shadow-sm disabled:opacity-50 cursor-pointer"
            >
              <PackageCheck className="w-3.5 h-3.5" /> Receive goods
            </button>
          )}

          {!isNew && (status === "Approved" || status === "PartiallyReceived") && canApprove && (
            <button
              type="button"
              disabled={isBusy}
              onClick={() => {
                setShortCloseReason("")
                setShowShortCloseModal(true)
              }}
              className="inline-flex items-center gap-1.5 px-4 py-2 border border-amber-200 bg-amber-50 text-amber-800 hover:bg-amber-100 rounded-lg text-xs font-bold disabled:opacity-50 cursor-pointer"
            >
              <XCircle className="w-3.5 h-3.5" /> Short-close
            </button>
          )}

          {!isNew &&
            (status === "Draft" ||
              (status === "Approved" && lines.every((l) => l.receivedQuantity === 0))) &&
            canApprove && (
              <button
                type="button"
                disabled={isBusy}
                onClick={() => setShowCancelConfirm(true)}
                className="inline-flex items-center gap-1.5 px-4 py-2 border border-rose-200 bg-rose-50 text-rose-700 hover:bg-rose-100 rounded-lg text-xs font-bold disabled:opacity-50 cursor-pointer"
              >
                <XCircle className="w-3.5 h-3.5" /> Cancel order
              </button>
            )}
        </div>
      </div>

      {/* Header Fields Card */}
      <Card className="p-6">
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Vendor <span className="text-rose-500">*</span>
            </label>
            <select
              value={vendorId}
              disabled={!isEditable}
              onChange={(e) => handleVendorChange(e.target.value)}
              className="w-full px-3 py-2 border border-slate-200 rounded-lg text-xs font-semibold text-slate-800 bg-white disabled:bg-slate-50"
            >
              <option value="">Select vendor...</option>
              {vendors.map((v) => (
                <option key={v.id} value={v.id}>
                  {v.companyName}
                </option>
              ))}
            </select>
          </div>

          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Vendor address
            </label>
            <input
              type="text"
              value={vendorAddress}
              disabled={!isEditable}
              onChange={(e) => setVendorAddress(e.target.value)}
              placeholder="Auto-filled from vendor"
              className="w-full px-3 py-2 border border-slate-200 rounded-lg text-xs text-slate-700 bg-white disabled:bg-slate-50"
            />
          </div>

          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Order date <span className="text-rose-500">*</span>
            </label>
            <input
              type="date"
              value={orderDate}
              disabled={!isEditable}
              onChange={(e) => setOrderDate(e.target.value)}
              className="w-full px-3 py-2 border border-slate-200 rounded-lg text-xs text-slate-700 bg-white disabled:bg-slate-50"
            />
          </div>

          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Deliver to warehouse <span className="text-rose-500">*</span>
            </label>
            <select
              value={warehouseId}
              disabled={!isEditable}
              onChange={(e) => setWarehouseId(e.target.value)}
              className="w-full px-3 py-2 border border-slate-200 rounded-lg text-xs font-semibold text-slate-800 bg-white disabled:bg-slate-50"
            >
              <option value="">Select warehouse...</option>
              {warehouses.map((w) => (
                <option key={w.id} value={w.id}>
                  {w.name}
                </option>
              ))}
            </select>
          </div>

          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Expected delivery
            </label>
            <input
              type="date"
              value={expectedDeliveryDate}
              disabled={!isEditable}
              onChange={(e) => setExpectedDeliveryDate(e.target.value)}
              className="w-full px-3 py-2 border border-slate-200 rounded-lg text-xs text-slate-700 bg-white disabled:bg-slate-50"
            />
          </div>

          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Payment terms
            </label>
            <select
              value={paymentTerms}
              disabled={!isEditable}
              onChange={(e) => setPaymentTerms(e.target.value)}
              className="w-full px-3 py-2 border border-slate-200 rounded-lg text-xs font-semibold text-slate-800 bg-white disabled:bg-slate-50"
            >
              {PAYMENT_TERMS_OPTIONS.map((t) => (
                <option key={t} value={t}>
                  {t}
                </option>
              ))}
            </select>
          </div>

          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Reference
            </label>
            <input
              type="text"
              value={reference}
              disabled={!isEditable}
              onChange={(e) => setReference(e.target.value)}
              placeholder="Quote / ref #"
              className="w-full px-3 py-2 border border-slate-200 rounded-lg text-xs text-slate-700 bg-white disabled:bg-slate-50"
            />
          </div>

          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Remarks
            </label>
            <input
              type="text"
              value={remarks}
              disabled={!isEditable}
              onChange={(e) => setRemarks(e.target.value)}
              placeholder="Purchase notes..."
              className="w-full px-3 py-2 border border-slate-200 rounded-lg text-xs text-slate-700 bg-white disabled:bg-slate-50"
            />
          </div>
        </div>
      </Card>

      {/* Order Items Card */}
      <Card className="overflow-hidden">
        <div className="px-6 py-4 border-b border-slate-100 flex flex-wrap items-center justify-between gap-3">
          <h2 className="text-sm font-bold text-slate-900">Order items</h2>
          {isEditable && (
            <div className="flex items-center gap-2">
              {/* Kept in UI structure and hidden via CSS for future standalone item entry */}
              <button
                type="button"
                className="hidden inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg border border-slate-200 bg-white text-slate-700 text-xs font-bold hover:bg-slate-50 cursor-pointer"
              >
                <Plus className="w-3.5 h-3.5" /> Add item
              </button>
              <button
                type="button"
                onClick={() => {
                  if (!warehouseId) {
                    toast.error("Select a destination warehouse first")
                    return
                  }
                  setIsBomModalOpen(true)
                }}
                className="inline-flex items-center gap-1.5 px-4 py-2 rounded-lg bg-blue-600 text-white text-xs font-bold hover:bg-blue-700 shadow-xs cursor-pointer"
              >
                <FileText className="w-3.5 h-3.5" /> Add from bill of material
              </button>
            </div>
          )}
        </div>

        <div className="overflow-x-auto">
          <table className="w-full text-left border-collapse min-w-[920px]">
            <thead>
              <tr className="bg-slate-50 border-b border-slate-100 text-[11px] font-bold text-slate-500">
                <th className="px-6 py-3">Item</th>
                <th className="px-3 py-3 w-36">Delivery date</th>
                <th className="px-3 py-3 min-w-[180px]">Description</th>
                <th className="px-3 py-3 w-20">Unit</th>
                <th className="px-3 py-3 text-right w-28">Pending on BOM</th>
                <th className="px-3 py-3 text-right w-32">Order qty</th>
                {!isNew && status !== "Draft" && (
                  <th className="px-3 py-3 text-right w-28">Received</th>
                )}
                <th className="px-3 py-3 text-right w-28">Rate</th>
                <th className="px-6 py-3 text-right w-32">Amount</th>
                {isEditable && <th className="px-3 py-3 w-12"></th>}
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100 text-xs">
              {lines.length === 0 ? (
                <tr>
                  <td colSpan={10} className="py-12 text-center text-slate-400">
                    No items added yet. Click &quot;Add from bill of material&quot; above to add shortages.
                  </td>
                </tr>
              ) : (
                lines.map((line) => {
                  const qty = Number(line.orderedQuantity) || 0
                  const rate = Number(line.unitPrice) || 0
                  const amount = qty * rate

                  return (
                    <tr key={line.key} className="hover:bg-slate-50/50">
                      <td className="px-6 py-3">
                        <div className="flex items-start gap-2.5">
                          <Package className="w-4 h-4 text-slate-400 mt-0.5 shrink-0" />
                          <div>
                            <div className="font-bold text-slate-900">
                              {line.productCode} {line.productName}
                            </div>
                            {line.materialRequirementNumber && (
                              <span className="inline-block mt-0.5 px-2 py-0.5 rounded bg-slate-100 text-slate-600 text-[10px] font-semibold">
                                From {line.materialRequirementNumber}
                              </span>
                            )}
                          </div>
                        </div>
                      </td>
                      <td className="px-3 py-3">
                        <input
                          type="date"
                          value={line.deliveryDate}
                          disabled={!isEditable}
                          onChange={(e) => handleUpdateLine(line.key, "deliveryDate", e.target.value)}
                          className="w-full px-2.5 py-1.5 border border-slate-200 rounded-lg text-xs text-slate-700 bg-white disabled:bg-slate-50"
                        />
                      </td>
                      <td className="px-3 py-3">
                        <input
                          type="text"
                          value={line.description}
                          disabled={!isEditable}
                          onChange={(e) => handleUpdateLine(line.key, "description", e.target.value)}
                          placeholder={line.productName}
                          className="w-full px-2.5 py-1.5 border border-slate-200 rounded-lg text-xs text-slate-700 bg-white disabled:bg-slate-50"
                        />
                      </td>
                      <td className="px-3 py-3">
                        <span className="inline-flex items-center px-2 py-0.5 rounded bg-slate-100 text-slate-600 font-semibold text-[11px]">
                          {line.unitShortName}
                        </span>
                      </td>
                      <td className="px-3 py-3 text-right font-mono text-slate-600">
                        {line.pendingOnMrQty !== null
                          ? formatDecimalQuantity(line.pendingOnMrQty)
                          : "—"}
                      </td>
                      <td className="px-3 py-3">
                        <input
                          type="number"
                          step="any"
                          min="0.000000000000001"
                          value={line.orderedQuantity}
                          disabled={!isEditable}
                          onChange={(e) =>
                            handleUpdateLine(line.key, "orderedQuantity", e.target.value)
                          }
                          className="w-full px-2.5 py-1.5 border border-slate-200 rounded-lg text-xs font-mono text-right text-slate-900 bg-white disabled:bg-slate-50"
                        />
                      </td>
                      {!isNew && status !== "Draft" && (
                        <td className="px-3 py-3 text-right font-mono text-emerald-700 font-semibold">
                          {formatDecimalQuantity(line.receivedQuantity)}
                        </td>
                      )}
                      <td className="px-3 py-3">
                        <input
                          type="number"
                          step="0.01"
                          min="0"
                          value={line.unitPrice}
                          disabled={!isEditable}
                          onChange={(e) => handleUpdateLine(line.key, "unitPrice", e.target.value)}
                          className="w-full px-2.5 py-1.5 border border-slate-200 rounded-lg text-xs font-mono text-right text-slate-900 bg-white disabled:bg-slate-50"
                        />
                      </td>
                      <td className="px-6 py-3 text-right font-mono font-bold text-slate-900">
                        {formatMoney(amount)}
                      </td>
                      {isEditable && (
                        <td className="px-3 py-3 text-right">
                          <button
                            type="button"
                            onClick={() => handleRemoveLine(line.key)}
                            aria-label={`Remove ${line.productName}`}
                            className="p-1.5 hover:bg-rose-50 text-slate-400 hover:text-rose-600 rounded-lg cursor-pointer"
                          >
                            <Trash2 className="w-3.5 h-3.5" />
                          </button>
                        </td>
                      )}
                    </tr>
                  )
                })
              )}
            </tbody>
          </table>
        </div>

        <div className="px-6 py-4 bg-slate-50/70 border-t border-slate-100 flex items-center justify-end gap-4 text-xs">
          <span className="text-slate-500 font-semibold">
            {lines.length} {lines.length === 1 ? "item" : "items"} · Total
          </span>
          <span className="text-base font-bold font-mono text-slate-900">
            PKR {formatMoney(totalAmount)}
          </span>
        </div>
      </Card>

      {/* Goods Receipts History */}
      {existingOrder && existingOrder.goodsReceipts.length > 0 && (
        <Card className="p-6 space-y-4">
          <h2 className="text-sm font-bold text-slate-900">Goods Receipts</h2>
          <div className="space-y-3">
            {existingOrder.goodsReceipts.map((grn) => (
              <div
                key={grn.id}
                className="border border-slate-200 rounded-xl p-4 bg-slate-50/50 space-y-2"
              >
                <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
                  {canViewGrn ? (
                    <button
                      type="button"
                      onClick={() => navigate(`/purchases/grns/${grn.id}`)}
                      className="font-mono font-bold text-emerald-700 hover:underline cursor-pointer"
                    >
                      {grn.receiptNumber}
                    </button>
                  ) : (
                    <span className="font-mono font-bold text-emerald-700">
                      {grn.receiptNumber}
                    </span>
                  )}
                  <span className="text-slate-500">
                    {new Date(grn.receiptDate).toLocaleDateString()} · Received by {grn.createdBy}
                  </span>
                </div>
                <div className="flex flex-wrap gap-3 text-xs text-slate-700">
                  {grn.items.map((gi) => (
                    <span
                      key={gi.id}
                      className="px-2.5 py-1 rounded-lg bg-white border border-slate-200 font-medium"
                    >
                      {gi.productCode} {gi.productName}:{" "}
                      <strong className="font-mono">
                        {formatDecimalQuantity(gi.receivedQuantity)} {gi.unitShortName}
                      </strong>
                    </span>
                  ))}
                </div>
              </div>
            ))}
          </div>
        </Card>
      )}

      {/* Modals */}
      <AddFromBomModal
        isOpen={isBomModalOpen}
        onClose={() => setIsBomModalOpen(false)}
        warehouseId={warehouseId || null}
        excludePurchaseOrderId={id ?? null}
        alreadyAddedMrItemIds={alreadyAddedMrItemIds}
        initialMaterialRequirementId={preselectedMrId}
        onAddItems={handleAddBomItems}
      />

      {existingOrder && (
        <PurchaseOrderPrintModal
          isOpen={isPrintOpen}
          onClose={() => setIsPrintOpen(false)}
          order={existingOrder}
        />
      )}

      {showShortCloseModal && existingOrder && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-slate-900/40 backdrop-blur-xs">
          <div
            role="dialog"
            aria-modal="true"
            className="bg-white rounded-2xl border border-slate-100 shadow-2xl max-w-md w-full p-6 space-y-4"
          >
            <h3 className="text-base font-bold text-slate-900">Short-close Purchase Order?</h3>
            <p className="text-xs text-slate-600">
              Short-closing <span className="font-mono font-bold">{existingOrder.purchaseOrderNumber}</span>{" "}
              closes the PO, releases unreceived BOM claims, and returns the unreceived quantity to Material Requirements.
            </p>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">
                Reason <span className="text-rose-500">*</span>
              </label>
              <input
                type="text"
                value={shortCloseReason}
                onChange={(e) => setShortCloseReason(e.target.value)}
                placeholder="e.g., Vendor unable to supply remaining balance"
                className="w-full px-3 py-2 text-sm border border-slate-200 rounded-xl focus:outline-none focus:ring-2 focus:ring-amber-500/20 focus:border-amber-500"
              />
            </div>
            <div className="flex justify-end gap-2">
              <button
                type="button"
                onClick={() => setShowShortCloseModal(false)}
                className="px-4 py-2 rounded-lg border border-slate-200 text-xs font-bold text-slate-700 hover:bg-slate-50 cursor-pointer"
              >
                Cancel
              </button>
              <button
                type="button"
                disabled={shortCloseMutation.isPending || !shortCloseReason.trim()}
                onClick={() =>
                  shortCloseMutation.mutate(
                    { id: existingOrder.id, data: { reason: shortCloseReason.trim() } },
                    { onSuccess: () => setShowShortCloseModal(false) }
                  )
                }
                className="px-4 py-2 rounded-lg bg-amber-600 text-white text-xs font-bold hover:bg-amber-700 disabled:opacity-50 cursor-pointer"
              >
                {shortCloseMutation.isPending ? "Closing..." : "Confirm Short-close"}
              </button>
            </div>
          </div>
        </div>
      )}

      {showCancelConfirm && existingOrder && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-slate-900/40 backdrop-blur-xs">
          <div
            role="dialog"
            aria-modal="true"
            className="bg-white rounded-2xl border border-slate-100 shadow-2xl max-w-md w-full p-6 space-y-4"
          >
            <h3 className="text-base font-bold text-slate-900">Cancel Purchase Order?</h3>
            <p className="text-xs text-slate-600">
              Cancelling <span className="font-mono font-bold">{existingOrder.purchaseOrderNumber}</span> releases all linked bill of material claims and returns those items to Pending.
            </p>
            <div className="flex justify-end gap-2">
              <button
                type="button"
                onClick={() => setShowCancelConfirm(false)}
                className="px-4 py-2 rounded-lg border border-slate-200 text-xs font-bold text-slate-700 hover:bg-slate-50 cursor-pointer"
              >
                Keep Order
              </button>
              <button
                type="button"
                disabled={cancelMutation.isPending}
                onClick={() =>
                  cancelMutation.mutate(existingOrder.id, {
                    onSuccess: () => setShowCancelConfirm(false),
                  })
                }
                className="px-4 py-2 rounded-lg bg-rose-600 text-white text-xs font-bold hover:bg-rose-700 disabled:opacity-50 cursor-pointer"
              >
                {cancelMutation.isPending ? "Cancelling..." : "Confirm Cancel"}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
