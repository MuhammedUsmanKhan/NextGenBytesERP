import { useEffect, useMemo, useRef, useState } from "react"
import { useLocation, useNavigate, useParams, useSearchParams } from "react-router-dom"
import {
  AlertTriangle,
  ArrowLeft,
  CheckCircle2,
  CopyPlus,
  Edit2,
  Loader2,
  Lock,
  Plus,
  Printer,
  Trash2,
  X,
} from "lucide-react"
import { toast } from "sonner"
import { checkDuplicateDc, getGoodsReceiptForPrint } from "@/api/goods-receipts.api"
import { useDefinitionList } from "@/hooks"
import {
  useCreateGoodsReceipt,
  useDeleteGoodsReceipt,
  useEligiblePurchaseOrders,
  useGetGoodsReceiptById,
  useNextGoodsReceiptNumber,
  useUpdateGoodsReceipt,
} from "@/hooks/useGoodsReceipts"
import {
  formatDecimalQuantity,
  hasAtMostDecimalPlacesStr,
  MAX_QUANTITY_DECIMAL_PLACES,
} from "@/lib/number-format"
import { useAuthStore } from "@/stores/auth.store"
import { Badge } from "@/components/ui/badge"
import { Card } from "@/components/ui/card"
import type { VendorDto } from "@/types/definition.types"
import type {
  EligiblePurchaseOrderDto,
  GoodsReceiptPrintDto,
} from "@/types/goods-receipt.types"
import { GoodsReceiptPrintModal } from "./GoodsReceiptPrintModal"

interface DraftGrnLine {
  key: string
  purchaseOrderItemId: string
  productId: string
  productCode: string
  productName: string
  description: string
  unitShortName: string
  orderedQuantity: number
  orderBalanceQuantity: number
  lotNumber: string
  receivedQuantity: string
}

function toPlainDecimalInput(value: number): string {
  if (!Number.isFinite(value)) return "0"
  return value.toLocaleString("en-US", {
    useGrouping: false,
    maximumFractionDigits: MAX_QUANTITY_DECIMAL_PLACES,
  })
}

function todayDateInputValue(): string {
  const now = new Date()
  const y = now.getFullYear()
  const m = String(now.getMonth() + 1).padStart(2, "0")
  const d = String(now.getDate()).padStart(2, "0")
  return `${y}-${m}-${d}`
}

function toDateInputValue(dateStr: string | null | undefined): string {
  if (!dateStr) return todayDateInputValue()
  return dateStr.slice(0, 10)
}

export default function GoodsReceiptFormPage() {
  const navigate = useNavigate()
  const location = useLocation()
  const { id } = useParams<{ id: string }>()
  const [searchParams] = useSearchParams()
  const preselectedPoId = searchParams.get("purchaseOrderId")

  const isNew = !id
  const isEditRoute = Boolean(id && location.pathname.endsWith("/edit"))
  const isReadOnly = Boolean(id && !isEditRoute)

  const permissions = useAuthStore((s) => s.currentUser?.permissions ?? [])
  const canCreate = permissions.includes("GoodsReceipts.Create")
  const canEdit = permissions.includes("GoodsReceipts.Edit")
  const canDelete = permissions.includes("GoodsReceipts.Delete")
  const canPrint = permissions.includes("GoodsReceipts.Print")

  const { data: existingGrn, isLoading: isLoadingGrn } = useGetGoodsReceiptById(id ?? null)
  const { data: nextGrnNumber } = useNextGoodsReceiptNumber(isNew)
  const { data: vendorsData } = useDefinitionList("vendors", { pageSize: 100 })
  const activeVendors = ((vendorsData?.items ?? []) as unknown as VendorDto[]).filter(
    (v) => v.status === "Active"
  )

  const [vendorId, setVendorId] = useState("")
  const [vendorAddress, setVendorAddress] = useState("")
  const [purchaseOrderId, setPurchaseOrderId] = useState("")
  const [purchaseOrderDate, setPurchaseOrderDate] = useState("")
  const [purchaseOrderRowVersion, setPurchaseOrderRowVersion] = useState<string | null>(null)
  const [warehouseName, setWarehouseName] = useState("")
  const [receiptDate, setReceiptDate] = useState(todayDateInputValue())
  const [dcNumber, setDcNumber] = useState("")
  const [vehicleNumber, setVehicleNumber] = useState("")
  const [containerNumber, setContainerNumber] = useState("")
  const [sealNumber, setSealNumber] = useState("")
  const [remarks, setRemarks] = useState("")
  const [lines, setLines] = useState<DraftGrnLine[]>([])
  const [selectedRowKey, setSelectedRowKey] = useState<string | null>(null)

  const [duplicateDcReceipts, setDuplicateDcReceipts] = useState<string[]>([])
  const [pendingChangeConfirm, setPendingChangeConfirm] = useState<{
    type: "vendor" | "po"
    nextId: string
  } | null>(null)
  const [showDeleteConfirm, setShowDeleteConfirm] = useState(false)
  const [deleteReason, setDeleteReason] = useState("")
  const [printData, setPrintData] = useState<GoodsReceiptPrintDto | null>(null)
  const [isLoadingPrint, setIsLoadingPrint] = useState(false)

  const submitLockRef = useRef(false)
  const hydratedRef = useRef(false)
  const prefilledPoRef = useRef(false)

  const { data: eligiblePos = [], isLoading: isLoadingPos } = useEligiblePurchaseOrders(
    null,
    existingGrn?.purchaseOrderId ?? null,
    !isReadOnly
  )

  const createMutation = useCreateGoodsReceipt()
  const updateMutation = useUpdateGoodsReceipt()
  const deleteMutation = useDeleteGoodsReceipt()

  const filteredEligiblePos = useMemo(() => {
    if (!vendorId) return eligiblePos
    return eligiblePos.filter((po) => po.vendorId === vendorId)
  }, [eligiblePos, vendorId])

  const selectedVendor = useMemo(
    () => activeVendors.find((v) => v.id === vendorId) ?? null,
    [activeVendors, vendorId]
  )

  // Hydrate View / Edit from existingGrn
  useEffect(() => {
    if (!existingGrn || hydratedRef.current) return
    hydratedRef.current = true
    setVendorId(existingGrn.vendorId)
    setVendorAddress(existingGrn.vendorAddress ?? "")
    setPurchaseOrderId(existingGrn.purchaseOrderId)
    setPurchaseOrderDate(toDateInputValue(existingGrn.purchaseOrderDate))
    setWarehouseName(existingGrn.warehouseName)
    setReceiptDate(toDateInputValue(existingGrn.receiptDate))
    setDcNumber(existingGrn.dcNumber)
    setVehicleNumber(existingGrn.vehicleNumber ?? "")
    setContainerNumber(existingGrn.containerNumber ?? "")
    setSealNumber(existingGrn.sealNumber ?? "")
    setRemarks(existingGrn.remarks ?? "")
    setLines(
      existingGrn.items.map((item, idx) => ({
        key: item.id || `${item.purchaseOrderItemId}-${idx}`,
        purchaseOrderItemId: item.purchaseOrderItemId,
        productId: item.productId,
        productCode: item.productCode,
        productName: item.productName,
        description: item.description ?? item.productName,
        unitShortName: item.unitShortName,
        orderedQuantity: item.orderedQuantity,
        orderBalanceQuantity: item.orderBalanceQuantity,
        lotNumber: item.lotNumber ?? "",
        receivedQuantity: toPlainDecimalInput(item.receivedQuantity),
      }))
    )
  }, [existingGrn])

  const applyPurchaseOrderSelection = (po: EligiblePurchaseOrderDto) => {
    setPurchaseOrderId(po.id)
    setPurchaseOrderDate(toDateInputValue(po.orderDate))
    setPurchaseOrderRowVersion(po.rowVersion)
    setVendorId(po.vendorId)
    setVendorAddress(po.vendorAddress ?? "")
    setWarehouseName(po.warehouseName)
    const nextLines: DraftGrnLine[] = po.items.map((item, idx) => ({
      key: `${item.purchaseOrderItemId}-${Date.now()}-${idx}`,
      purchaseOrderItemId: item.purchaseOrderItemId,
      productId: item.productId,
      productCode: item.productCode,
      productName: item.productName,
      description: item.description || item.productName,
      unitShortName: item.unitShortName,
      orderedQuantity: item.orderedQuantity,
      orderBalanceQuantity: item.orderBalanceQuantity,
      lotNumber: "",
      receivedQuantity: toPlainDecimalInput(item.orderBalanceQuantity),
    }))
    setLines(nextLines)
    setSelectedRowKey(nextLines[0]?.key ?? null)
  }

  // Auto-populate when navigated from Purchase Order "Receive goods" button (?purchaseOrderId=...)
  useEffect(() => {
    if (!isNew || !preselectedPoId || prefilledPoRef.current || eligiblePos.length === 0) return
    const match = eligiblePos.find((p) => p.id === preselectedPoId)
    if (match) {
      prefilledPoRef.current = true
      applyPurchaseOrderSelection(match)
    }
  }, [isNew, preselectedPoId, eligiblePos])

  // Duplicate DC check (non-blocking warning)
  useEffect(() => {
    if (isReadOnly || !vendorId || !dcNumber.trim()) {
      setDuplicateDcReceipts([])
      return
    }
    const timer = setTimeout(async () => {
      try {
        const res = await checkDuplicateDc(vendorId, dcNumber.trim(), id ?? null)
        setDuplicateDcReceipts(res.exists ? res.matchingReceiptNumbers : [])
      } catch {
        setDuplicateDcReceipts([])
      }
    }, 350)
    return () => clearTimeout(timer)
  }, [vendorId, dcNumber, id, isReadOnly])

  const handleVendorChange = (nextVendorId: string) => {
    if (nextVendorId === vendorId) return
    if (lines.length > 0) {
      setPendingChangeConfirm({ type: "vendor", nextId: nextVendorId })
      return
    }
    applyVendorClear(nextVendorId)
  }

  const applyVendorClear = (nextVendorId: string) => {
    setVendorId(nextVendorId)
    const v = activeVendors.find((x) => x.id === nextVendorId)
    setVendorAddress(v?.address ?? "")
    setPurchaseOrderId("")
    setPurchaseOrderDate("")
    setPurchaseOrderRowVersion(null)
    setWarehouseName("")
    setLines([])
    setSelectedRowKey(null)
  }

  const handlePoChange = (nextPoId: string) => {
    if (nextPoId === purchaseOrderId) return
    if (lines.length > 0) {
      setPendingChangeConfirm({ type: "po", nextId: nextPoId })
      return
    }
    applyPoChange(nextPoId)
  }

  const applyPoChange = (nextPoId: string) => {
    if (!nextPoId) {
      setPurchaseOrderId("")
      setPurchaseOrderDate("")
      setPurchaseOrderRowVersion(null)
      setWarehouseName("")
      setLines([])
      setSelectedRowKey(null)
      return
    }
    const po = eligiblePos.find((p) => p.id === nextPoId)
    if (po) applyPurchaseOrderSelection(po)
  }

  const handleSplitRow = (lineToSplit: DraftGrnLine) => {
    const idx = lines.findIndex((l) => l.key === lineToSplit.key)
    const clone: DraftGrnLine = {
      ...lineToSplit,
      key: `${lineToSplit.purchaseOrderItemId}-${Date.now()}-${Math.random().toString(36).slice(2, 6)}`,
      lotNumber: "",
      receivedQuantity: "0",
    }
    setLines((prev) => {
      const next = [...prev]
      next.splice(idx + 1, 0, clone)
      return next
    })
    setSelectedRowKey(clone.key)
  }

  const handleRemoveRow = (key: string) => {
    setLines((prev) => prev.filter((l) => l.key !== key))
  }

  // Combined Rec Qty per PO item for split-lot validation & over-receipt warnings
  const combinedByPoItem = useMemo(() => {
    const map = new Map<string, { productLabel: string; unit: string; ordBal: number; totalRec: number }>()
    for (const l of lines) {
      const qty = Number(l.receivedQuantity) || 0
      const existing = map.get(l.purchaseOrderItemId)
      if (existing) {
        existing.totalRec += qty
      } else {
        map.set(l.purchaseOrderItemId, {
          productLabel: `${l.productCode} ${l.productName}`,
          unit: l.unitShortName,
          ordBal: l.orderBalanceQuantity,
          totalRec: qty,
        })
      }
    }
    return map
  }, [lines])

  const overReceiptWarnings = useMemo(() => {
    const warnings: string[] = []
    combinedByPoItem.forEach((info) => {
      if (info.totalRec > info.ordBal) {
        warnings.push(
          `${info.productLabel}: Rec Qty ${formatDecimalQuantity(info.totalRec)} ${info.unit} exceeds Ord Bal ${formatDecimalQuantity(info.ordBal)} ${info.unit}. Full quantity will be saved and balance will stay 0.`
        )
      }
    })
    return warnings
  }, [combinedByPoItem])

  // Unit totals for received & balance-after-saving
  const footerSummary = useMemo(() => {
    const recByUnit = new Map<string, number>()
    const balAfterByUnit = new Map<string, number>()

    for (const l of lines) {
      const qty = Number(l.receivedQuantity)
      if (Number.isFinite(qty) && qty > 0) {
        recByUnit.set(l.unitShortName, (recByUnit.get(l.unitShortName) ?? 0) + qty)
      }
    }
    combinedByPoItem.forEach((info) => {
      const rem = Math.max(0, info.ordBal - info.totalRec)
      balAfterByUnit.set(info.unit, (balAfterByUnit.get(info.unit) ?? 0) + rem)
    })

    return {
      receivedText: Array.from(recByUnit.entries())
        .map(([u, q]) => `${formatDecimalQuantity(q)} ${u}`)
        .join(" · ") || "0",
      balanceText: Array.from(balAfterByUnit.entries())
        .map(([u, q]) => `${formatDecimalQuantity(q)} ${u}`)
        .join(" · ") || "0",
    }
  }, [lines, combinedByPoItem])

  const handleOpenPrint = async () => {
    if (!id || !canPrint || isLoadingPrint) return
    setIsLoadingPrint(true)
    try {
      const dto = await getGoodsReceiptForPrint(id)
      setPrintData(dto)
    } catch (err: unknown) {
      const msg =
        (err as { response?: { data?: { message?: string } } })?.response?.data?.message ||
        "Failed to load GRN for print"
      toast.error(msg)
    } finally {
      setIsLoadingPrint(false)
    }
  }

  const handleSave = () => {
    if (submitLockRef.current || createMutation.isPending || updateMutation.isPending) return
    if (existingGrn && !existingGrn.canModify) {
      toast.error(existingGrn.modifyBlockedReason || "Cannot modify this GRN.")
      return
    }

    if (!vendorId) {
      toast.error("Please select a Vendor.")
      return
    }
    if (!purchaseOrderId) {
      toast.error("Please select a Purchase Order.")
      return
    }
    if (!dcNumber.trim()) {
      toast.error("Delivery Challan (DC) no. is required.")
      return
    }
    const today = todayDateInputValue()
    if (!receiptDate) {
      toast.error("Receipt date is required.")
      return
    }
    if (receiptDate > today) {
      toast.error("Receipt date cannot be in the future.")
      return
    }
    if (purchaseOrderDate && receiptDate < purchaseOrderDate) {
      toast.error(`Receipt date cannot be before Purchase Order date (${purchaseOrderDate}).`)
      return
    }
    if (lines.length === 0) {
      toast.error("Cannot save an empty GRN. At least one item row is required.")
      return
    }

    for (const l of lines) {
      const trimmed = l.receivedQuantity.trim()
      if (!trimmed || !hasAtMostDecimalPlacesStr(trimmed, MAX_QUANTITY_DECIMAL_PLACES)) {
        toast.error(
          `Rec Qty for ${l.productName} supports up to ${MAX_QUANTITY_DECIMAL_PLACES} decimal places.`
        )
        return
      }
      const parsed = Number(trimmed)
      if (!Number.isFinite(parsed) || parsed <= 0) {
        toast.error(`Rec Qty must be greater than 0 for ${l.productName}.`)
        return
      }
    }

    submitLockRef.current = true
    const payload = {
      receiptDate,
      purchaseOrderId,
      vendorId,
      vendorAddress: vendorAddress.trim() || null,
      dcNumber: dcNumber.trim(),
      vehicleNumber: vehicleNumber.trim() || null,
      containerNumber: containerNumber.trim() || null,
      sealNumber: sealNumber.trim() || null,
      remarks: remarks.trim() || null,
      purchaseOrderRowVersion: isNew ? purchaseOrderRowVersion : null,
      rowVersion: existingGrn?.rowVersion ?? null,
      items: lines.map((l) => ({
        purchaseOrderItemId: l.purchaseOrderItemId,
        description: l.description.trim() || null,
        lotNumber: l.lotNumber.trim() || null,
        receivedQuantity: Number(l.receivedQuantity),
      })),
    }

    if (isNew) {
      createMutation.mutate(payload, {
        onSuccess: (created) => navigate(`/purchases/grns/${created.id}`),
        onSettled: () => {
          submitLockRef.current = false
        },
      })
    } else if (id) {
      updateMutation.mutate(
        { id, data: payload },
        {
          onSuccess: (updated) => navigate(`/purchases/grns/${updated.id}`),
          onSettled: () => {
            submitLockRef.current = false
          },
        }
      )
    }
  }

  // Keyboard shortcuts: Ctrl+S (Save), Ctrl+P (Print on View), Alt+N (New on View)
  const saveHandlerRef = useRef(handleSave)
  saveHandlerRef.current = handleSave
  const printHandlerRef = useRef(handleOpenPrint)
  printHandlerRef.current = handleOpenPrint

  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "s") {
        if (!isReadOnly) {
          e.preventDefault()
          saveHandlerRef.current()
        }
      } else if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "p") {
        if (isReadOnly && canPrint && !printData) {
          e.preventDefault()
          printHandlerRef.current()
        }
      } else if (
        (e.altKey && e.key.toLowerCase() === "n") ||
        (e.ctrlKey && e.shiftKey && e.key.toLowerCase() === "n")
      ) {
        if (isReadOnly && canCreate) {
          e.preventDefault()
          navigate("/purchases/grns/new")
        }
      }
    }
    window.addEventListener("keydown", onKeyDown)
    return () => window.removeEventListener("keydown", onKeyDown)
  }, [isReadOnly, canPrint, canCreate, printData, navigate])

  if (!isNew && isLoadingGrn) {
    return (
      <div className="flex items-center justify-center py-24 text-slate-400">
        <Loader2 className="w-6 h-6 animate-spin mr-2" /> Loading Goods Receiving Note...
      </div>
    )
  }

  const displayGrnNumber = isNew ? nextGrnNumber ?? "GRN-..." : existingGrn?.receiptNumber ?? ""
  const isBusy =
    createMutation.isPending ||
    updateMutation.isPending ||
    deleteMutation.isPending ||
    isLoadingPrint

  const splitTargetLine =
    lines.find((l) => l.key === selectedRowKey) ?? lines[0] ?? null

  return (
    <div className="space-y-6">
      {/* Top Bar */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div className="space-y-1">
          <p className="text-xs font-medium text-slate-400">
            Purchasing / Goods Receiving Notes /{" "}
            {isNew ? "New" : isEditRoute ? `Edit ${displayGrnNumber}` : displayGrnNumber}
          </p>
          <div className="flex items-center gap-3 flex-wrap">
            <button
              type="button"
              onClick={() => navigate("/purchases/grns")}
              className="p-1.5 rounded-lg border border-slate-200 text-slate-500 hover:text-slate-900 hover:bg-slate-50 cursor-pointer"
              title="Back to list"
            >
              <ArrowLeft className="w-4 h-4" />
            </button>
            <h1 className="text-2xl font-bold text-slate-900 tracking-tight">
              {isNew
                ? "New Goods Receiving Note"
                : isEditRoute
                  ? `Edit ${displayGrnNumber}`
                  : displayGrnNumber}
            </h1>
            {isNew ? (
              <Badge variant="default">New</Badge>
            ) : (
              <Badge variant="success">{existingGrn?.status ?? "Received"}</Badge>
            )}
            {existingGrn?.isInvoiced && <Badge variant="info">Invoiced</Badge>}
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={() =>
              isEditRoute && id ? navigate(`/purchases/grns/${id}`) : navigate("/purchases/grns")
            }
            className="px-4 py-2 border border-slate-200 bg-white text-slate-700 hover:bg-slate-50 rounded-xl text-xs font-bold cursor-pointer"
          >
            {isReadOnly ? "Back" : "Cancel"}
          </button>

          {isReadOnly && canCreate && (
            <button
              type="button"
              onClick={() => navigate("/purchases/grns/new")}
              title="New GRN (Alt+N)"
              className="inline-flex items-center gap-1.5 px-3.5 py-2 border border-slate-200 bg-white text-slate-700 hover:bg-slate-50 rounded-xl text-xs font-bold cursor-pointer"
            >
              <Plus className="w-3.5 h-3.5" /> New GRN
            </button>
          )}

          {isReadOnly && canPrint && (
            <button
              type="button"
              disabled={isBusy}
              onClick={handleOpenPrint}
              title="Print GRN (Ctrl+P)"
              className="inline-flex items-center gap-1.5 px-4 py-2 border border-slate-200 bg-white text-slate-700 hover:bg-slate-50 rounded-xl text-xs font-bold disabled:opacity-50 cursor-pointer"
            >
              {isLoadingPrint ? (
                <Loader2 className="w-3.5 h-3.5 animate-spin" />
              ) : (
                <Printer className="w-3.5 h-3.5" />
              )}
              Print
            </button>
          )}

          {isReadOnly && canEdit && existingGrn && (
            <button
              type="button"
              disabled={!existingGrn.canModify}
              onClick={() => navigate(`/purchases/grns/${existingGrn.id}/edit`)}
              title={
                existingGrn.canModify
                  ? "Edit GRN"
                  : existingGrn.modifyBlockedReason || "Cannot edit this GRN"
              }
              className="inline-flex items-center gap-1.5 px-4 py-2 bg-amber-600 text-white hover:bg-amber-700 rounded-xl text-xs font-bold disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer"
            >
              <Edit2 className="w-3.5 h-3.5" /> Edit
            </button>
          )}

          {isReadOnly && canDelete && existingGrn && (
            <button
              type="button"
              disabled={!existingGrn.canModify}
              onClick={() => {
                setDeleteReason("")
                setShowDeleteConfirm(true)
              }}
              title={
                existingGrn.canModify
                  ? "Delete GRN"
                  : existingGrn.modifyBlockedReason || "Cannot delete this GRN"
              }
              className="inline-flex items-center gap-1.5 px-4 py-2 border border-rose-200 bg-rose-50 text-rose-700 hover:bg-rose-100 rounded-xl text-xs font-bold disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer"
            >
              <Trash2 className="w-3.5 h-3.5" /> Delete
            </button>
          )}

          {!isReadOnly && (
            <button
              type="button"
              disabled={isBusy || (isEditRoute && existingGrn && !existingGrn.canModify)}
              onClick={handleSave}
              title="Save GRN (Ctrl+S)"
              className="inline-flex items-center gap-1.5 px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-xl text-xs font-bold shadow-sm disabled:opacity-50 cursor-pointer"
            >
              {createMutation.isPending || updateMutation.isPending ? (
                <Loader2 className="w-3.5 h-3.5 animate-spin" />
              ) : (
                <CheckCircle2 className="w-3.5 h-3.5" />
              )}
              <span>Save GRN</span>
              <kbd className="hidden sm:inline-block ml-1 px-1.5 py-0.5 text-[10px] font-mono bg-blue-500/50 rounded">
                Ctrl+S
              </kbd>
            </button>
          )}
        </div>
      </div>

      {/* Blocked Warning Banner */}
      {existingGrn && !existingGrn.canModify && (
        <div className="rounded-2xl border border-amber-200 bg-amber-50 px-4 py-3 flex items-start gap-2.5 text-xs text-amber-800">
          <AlertTriangle className="w-4 h-4 shrink-0 mt-0.5 text-amber-600" />
          <div>
            <span className="font-bold">Edit / Delete Locked: </span>
            {existingGrn.modifyBlockedReason}
          </div>
        </div>
      )}

      {/* Duplicate DC Non-Blocking Warning */}
      {!isReadOnly && duplicateDcReceipts.length > 0 && (
        <div className="rounded-2xl border border-amber-200 bg-amber-50 px-4 py-3 flex items-start gap-2.5 text-xs text-amber-800">
          <AlertTriangle className="w-4 h-4 shrink-0 mt-0.5 text-amber-600" />
          <div>
            <span className="font-bold">Duplicate DC Warning: </span>
            DC no. <span className="font-mono font-semibold">{dcNumber}</span> has already been used
            for this vendor on{" "}
            <span className="font-mono font-semibold">{duplicateDcReceipts.join(", ")}</span>. You
            can still proceed if intentional.
          </div>
        </div>
      )}

      {/* Over-Receipt Non-Blocking Warning */}
      {!isReadOnly && overReceiptWarnings.length > 0 && (
        <div className="rounded-2xl border border-amber-200 bg-amber-50 px-4 py-3 space-y-1 text-xs text-amber-800">
          <div className="flex items-center gap-2 font-bold">
            <AlertTriangle className="w-4 h-4 text-amber-600" />
            <span>Over-Receipt Warning</span>
          </div>
          {overReceiptWarnings.map((w, i) => (
            <div key={i} className="pl-6">
              {w}
            </div>
          ))}
        </div>
      )}

      {/* Header Fields Card */}
      <Card className="p-6">
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
          {/* GRN No */}
          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              GRN no.
            </label>
            <div className="relative">
              <Lock className="w-3.5 h-3.5 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2" />
              <input
                type="text"
                readOnly
                value={displayGrnNumber}
                className="w-full pl-8 pr-3 py-2 text-sm font-mono font-semibold bg-slate-100 border border-slate-200 rounded-xl text-slate-700"
              />
            </div>
          </div>

          {/* Receipt Date */}
          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Receipt date <span className="text-rose-500">*</span>
            </label>
            <input
              type="date"
              disabled={isReadOnly}
              max={todayDateInputValue()}
              min={purchaseOrderDate || undefined}
              value={receiptDate}
              onChange={(e) => setReceiptDate(e.target.value)}
              className="w-full px-3 py-2 text-sm border border-slate-200 rounded-xl bg-white disabled:bg-slate-50 focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
            />
          </div>

          {/* Purchase Order */}
          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Purchase order <span className="text-rose-500">*</span>
            </label>
            {isReadOnly ? (
              <input
                type="text"
                readOnly
                value={existingGrn?.purchaseOrderNumber ?? ""}
                className="w-full px-3 py-2 text-sm font-mono font-semibold bg-slate-50 border border-slate-200 rounded-xl text-slate-800"
              />
            ) : (
              <select
                value={purchaseOrderId}
                disabled={isLoadingPos}
                onChange={(e) => handlePoChange(e.target.value)}
                className="w-full px-3 py-2 text-sm border border-slate-200 rounded-xl bg-white focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
              >
                <option value="">
                  {isLoadingPos ? "Loading open POs..." : "Select Purchase Order..."}
                </option>
                {filteredEligiblePos.map((po) => (
                  <option key={po.id} value={po.id}>
                    {po.purchaseOrderNumber} · {po.vendorName} ({po.warehouseName})
                  </option>
                ))}
              </select>
            )}
          </div>

          {/* Vendor + Supplier ID */}
          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Vendor <span className="text-rose-500">*</span>
              {(existingGrn?.vendorCode || selectedVendor?.vendorCode) && (
                <span className="ml-1.5 font-mono text-[10px] text-slate-400">
                  Supplier ID: {existingGrn?.vendorCode || selectedVendor?.vendorCode}
                </span>
              )}
            </label>
            {isReadOnly ? (
              <input
                type="text"
                readOnly
                value={existingGrn?.vendorName ?? ""}
                className="w-full px-3 py-2 text-sm font-medium bg-slate-50 border border-slate-200 rounded-xl text-slate-800"
              />
            ) : (
              <select
                value={vendorId}
                onChange={(e) => handleVendorChange(e.target.value)}
                className="w-full px-3 py-2 text-sm border border-slate-200 rounded-xl bg-white focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
              >
                <option value="">Select Vendor...</option>
                {activeVendors.map((v) => (
                  <option key={v.id} value={v.id}>
                    {v.vendorCode} — {v.companyName}
                  </option>
                ))}
              </select>
            )}
          </div>

          {/* Address */}
          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Address
            </label>
            <input
              type="text"
              readOnly={isReadOnly}
              value={vendorAddress}
              onChange={(e) => setVendorAddress(e.target.value)}
              placeholder="Vendor address"
              className="w-full px-3 py-2 text-sm border border-slate-200 rounded-xl bg-white read-only:bg-slate-50 focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
            />
          </div>

          {/* Warehouse */}
          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Warehouse
            </label>
            <input
              type="text"
              readOnly
              value={warehouseName}
              placeholder="Derived from Purchase Order"
              className="w-full px-3 py-2 text-sm bg-slate-100 border border-slate-200 rounded-xl text-slate-700"
            />
          </div>

          {/* DC No */}
          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              DC no. <span className="text-rose-500">*</span>
            </label>
            <input
              type="text"
              readOnly={isReadOnly}
              value={dcNumber}
              onChange={(e) => setDcNumber(e.target.value)}
              placeholder="Delivery Challan no."
              className="w-full px-3 py-2 text-sm font-mono border border-slate-200 rounded-xl bg-white read-only:bg-slate-50 focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
            />
          </div>

          {/* Vehicle No */}
          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Vehicle no.
            </label>
            <input
              type="text"
              readOnly={isReadOnly}
              value={vehicleNumber}
              onChange={(e) => setVehicleNumber(e.target.value)}
              placeholder="Vehicle no."
              className="w-full px-3 py-2 text-sm border border-slate-200 rounded-xl bg-white read-only:bg-slate-50 focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
            />
          </div>

          {/* Container No */}
          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Container no.
            </label>
            <input
              type="text"
              readOnly={isReadOnly}
              value={containerNumber}
              onChange={(e) => setContainerNumber(e.target.value)}
              placeholder="Container no."
              className="w-full px-3 py-2 text-sm border border-slate-200 rounded-xl bg-white read-only:bg-slate-50 focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
            />
          </div>

          {/* Seal No */}
          <div>
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Seal no.
            </label>
            <input
              type="text"
              readOnly={isReadOnly}
              value={sealNumber}
              onChange={(e) => setSealNumber(e.target.value)}
              placeholder="Seal no."
              className="w-full px-3 py-2 text-sm border border-slate-200 rounded-xl bg-white read-only:bg-slate-50 focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
            />
          </div>

          {/* Remarks */}
          <div className="md:col-span-2">
            <label className="block text-[11px] font-semibold text-slate-600 mb-1.5">
              Remarks
            </label>
            <input
              type="text"
              readOnly={isReadOnly}
              value={remarks}
              onChange={(e) => setRemarks(e.target.value)}
              placeholder="Optional remarks (e.g., Off grade)"
              className="w-full px-3 py-2 text-sm border border-slate-200 rounded-xl bg-white read-only:bg-slate-50 focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
            />
          </div>
        </div>
      </Card>

      {/* Items Received Card — NO prices or amounts */}
      <Card className="p-6 space-y-4">
        <div className="flex items-center justify-between gap-4">
          <h2 className="text-base font-bold text-slate-900">Items received</h2>
          {!isReadOnly && splitTargetLine && (
            <button
              type="button"
              onClick={() => handleSplitRow(splitTargetLine)}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-semibold text-slate-700 border border-slate-200 bg-white hover:bg-slate-50 rounded-xl cursor-pointer"
            >
              <Plus className="w-3.5 h-3.5" /> Split by lot
            </button>
          )}
        </div>

        {lines.length === 0 ? (
          <div className="py-10 text-center text-xs text-slate-400 border border-dashed border-slate-200 rounded-xl">
            Select a Purchase Order above to load pending line items.
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left border-collapse text-sm">
              <thead>
                <tr className="border-b border-slate-200 text-[11px] font-bold uppercase tracking-wider text-slate-500">
                  <th className="py-2.5 px-3">Item</th>
                  <th className="py-2.5 px-3">Description</th>
                  <th className="py-2.5 px-3 text-right">Ord Bal</th>
                  <th className="py-2.5 px-3">Lot no.</th>
                  <th className="py-2.5 px-3 text-right">Rec Qty</th>
                  {!isReadOnly && <th className="py-2.5 px-2 text-right w-[72px]"></th>}
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {lines.map((line) => {
                  const group = combinedByPoItem.get(line.purchaseOrderItemId)
                  const isOver = Boolean(group && group.totalRec > group.ordBal)
                  return (
                    <tr
                      key={line.key}
                      onClick={() => setSelectedRowKey(line.key)}
                      className={
                        selectedRowKey === line.key && !isReadOnly ? "bg-blue-50/30" : ""
                      }
                    >
                      <td className="py-3 px-3 align-top">
                        <div className="font-semibold text-slate-900">
                          <span className="font-mono text-slate-700 mr-1.5">
                            {line.productCode}
                          </span>
                          {line.productName}
                        </div>
                        <span className="inline-block mt-0.5 text-[11px] font-semibold text-slate-500">
                          {line.unitShortName}
                        </span>
                      </td>

                      <td className="py-3 px-3 align-top">
                        {isReadOnly ? (
                          <span className="text-slate-700">{line.description || "—"}</span>
                        ) : (
                          <input
                            type="text"
                            value={line.description}
                            onChange={(e) =>
                              setLines((prev) =>
                                prev.map((x) =>
                                  x.key === line.key ? { ...x, description: e.target.value } : x
                                )
                              )
                            }
                            className="w-full min-w-[160px] px-2.5 py-1.5 text-sm border border-slate-200 rounded-lg focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
                          />
                        )}
                      </td>

                      <td className="py-3 px-3 text-right font-mono text-slate-700 align-top whitespace-nowrap">
                        {formatDecimalQuantity(line.orderBalanceQuantity)}
                      </td>

                      <td className="py-3 px-3 align-top">
                        {isReadOnly ? (
                          <span className="font-mono text-slate-700">{line.lotNumber || "—"}</span>
                        ) : (
                          <input
                            type="text"
                            value={line.lotNumber}
                            onChange={(e) =>
                              setLines((prev) =>
                                prev.map((x) =>
                                  x.key === line.key ? { ...x, lotNumber: e.target.value } : x
                                )
                              )
                            }
                            placeholder="Lot no."
                            className="w-full min-w-[120px] px-2.5 py-1.5 text-sm font-mono border border-slate-200 rounded-lg focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
                          />
                        )}
                      </td>

                      <td className="py-3 px-3 text-right align-top">
                        {isReadOnly ? (
                          <span className="font-mono font-bold text-slate-900">
                            {formatDecimalQuantity(Number(line.receivedQuantity) || 0)}
                          </span>
                        ) : (
                          <input
                            type="text"
                            inputMode="decimal"
                            value={line.receivedQuantity}
                            onChange={(e) => {
                              const val = e.target.value
                              if (val !== "" && !/^\d*(\.\d*)?$/.test(val)) return
                              setLines((prev) =>
                                prev.map((x) =>
                                  x.key === line.key ? { ...x, receivedQuantity: val } : x
                                )
                              )
                            }}
                            className={`w-32 text-right px-2.5 py-1.5 text-sm font-mono font-semibold border rounded-lg focus:outline-none focus:ring-2 ${
                              isOver
                                ? "border-amber-400 bg-amber-50/40 focus:ring-amber-500/20 focus:border-amber-500"
                                : "border-slate-200 focus:ring-blue-500/20 focus:border-blue-500"
                            }`}
                          />
                        )}
                      </td>

                      {!isReadOnly && (
                        <td className="py-3 px-2 text-right align-top whitespace-nowrap">
                          <div className="inline-flex items-center gap-1">
                            <button
                              type="button"
                              onClick={(e) => {
                                e.stopPropagation()
                                handleSplitRow(line)
                              }}
                              title="Split this item by lot"
                              className="p-1.5 rounded-lg text-slate-400 hover:text-blue-600 hover:bg-blue-50 cursor-pointer"
                            >
                              <CopyPlus className="w-3.5 h-3.5" />
                            </button>
                            <button
                              type="button"
                              onClick={(e) => {
                                e.stopPropagation()
                                handleRemoveRow(line.key)
                              }}
                              title="Remove row"
                              className="p-1.5 rounded-lg text-slate-400 hover:text-rose-600 hover:bg-rose-50 cursor-pointer"
                            >
                              <X className="w-3.5 h-3.5" />
                            </button>
                          </div>
                        </td>
                      )}
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        )}

        {/* Footer Totals */}
        {lines.length > 0 && (
          <div className="pt-3 border-t border-slate-100 flex flex-wrap items-center justify-end gap-3 text-xs text-slate-600">
            <span>
              Received{" "}
              <strong className="font-mono text-slate-900">{footerSummary.receivedText}</strong>
            </span>
            <span>·</span>
            <span>
              Balance after saving{" "}
              <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full bg-emerald-50 text-emerald-700 font-mono font-bold">
                ✓ {footerSummary.balanceText}
              </span>
            </span>
          </div>
        )}
      </Card>

      {/* Vendor / PO Change Confirmation Modal */}
      {pendingChangeConfirm && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4">
          <div className="bg-white rounded-2xl border border-slate-200 max-w-md w-full p-6 space-y-4 shadow-xl">
            <h3 className="text-base font-bold text-slate-900">
              Clear current line items?
            </h3>
            <p className="text-xs text-slate-600">
              Changing the {pendingChangeConfirm.type === "vendor" ? "Vendor" : "Purchase Order"}{" "}
              will clear the current received lines. Continue?
            </p>
            <div className="flex justify-end gap-2">
              <button
                type="button"
                onClick={() => setPendingChangeConfirm(null)}
                className="px-4 py-2 text-xs font-semibold text-slate-600 border border-slate-200 rounded-xl hover:bg-slate-50 cursor-pointer"
              >
                Keep lines
              </button>
              <button
                type="button"
                onClick={() => {
                  const target = pendingChangeConfirm
                  setPendingChangeConfirm(null)
                  if (target.type === "vendor") applyVendorClear(target.nextId)
                  else applyPoChange(target.nextId)
                }}
                className="px-4 py-2 text-xs font-bold text-white bg-blue-600 hover:bg-blue-700 rounded-xl cursor-pointer"
              >
                Clear & Continue
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Delete Confirmation Modal */}
      {showDeleteConfirm && existingGrn && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4">
          <div className="bg-white rounded-2xl border border-slate-200 max-w-md w-full p-6 space-y-4 shadow-xl">
            <h3 className="text-lg font-bold text-slate-900">Delete Goods Receiving Note</h3>
            <p className="text-xs text-slate-600 leading-relaxed">
              Deleting <span className="font-mono font-bold">{existingGrn.receiptNumber}</span>{" "}
              reverses stock, average cost, reservations, and restores pending balance on{" "}
              <span className="font-mono font-bold">{existingGrn.purchaseOrderNumber}</span>.
            </p>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">
                Reason (optional)
              </label>
              <input
                type="text"
                value={deleteReason}
                onChange={(e) => setDeleteReason(e.target.value)}
                placeholder="Reason for deleting this GRN"
                className="w-full px-3 py-2 text-sm border border-slate-200 rounded-xl focus:outline-none focus:ring-2 focus:ring-rose-500/20 focus:border-rose-500"
              />
            </div>
            <div className="flex justify-end gap-2">
              <button
                type="button"
                onClick={() => setShowDeleteConfirm(false)}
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
                      id: existingGrn.id,
                      data: {
                        reason: deleteReason.trim() || null,
                        rowVersion: existingGrn.rowVersion,
                      },
                    },
                    { onSuccess: () => navigate("/purchases/grns") }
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
