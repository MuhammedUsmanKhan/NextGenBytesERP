import { useEffect, useMemo, useState } from "react"
import { Check, FileText, Loader2, PackageCheck, X } from "lucide-react"
import { useGetBomItems, useGetBomOptions } from "@/hooks/usePurchaseOrders"
import { formatDecimalQuantity, hasAtMostDecimalPlaces } from "@/lib/number-format"
import type { BomItemDto } from "@/types/purchase-order.types"

export interface SelectedBomLine {
  bomItem: BomItemDto
  orderQty: number
}

interface AddFromBomModalProps {
  isOpen: boolean
  onClose: () => void
  warehouseId: string | null
  excludePurchaseOrderId?: string | null
  alreadyAddedMrItemIds: Set<string>
  initialMaterialRequirementId?: string | null
  onAddItems: (selected: SelectedBomLine[]) => void
}

export function AddFromBomModal({
  isOpen,
  onClose,
  warehouseId,
  excludePurchaseOrderId,
  alreadyAddedMrItemIds,
  initialMaterialRequirementId,
  onAddItems,
}: AddFromBomModalProps) {
  const [selectedMrId, setSelectedMrId] = useState<string>("")
  const [selectedMap, setSelectedMap] = useState<Record<string, boolean>>({})
  const [qtyMap, setQtyMap] = useState<Record<string, string>>({})

  const { data: bomOptions = [], isLoading: isLoadingOptions } = useGetBomOptions(
    warehouseId,
    isOpen
  )

  useEffect(() => {
    if (!isOpen) return
    if (
      initialMaterialRequirementId &&
      bomOptions.some((o) => o.materialRequirementId === initialMaterialRequirementId)
    ) {
      setSelectedMrId(initialMaterialRequirementId)
      return
    }
    if (!selectedMrId && bomOptions.length > 0) {
      const firstWithPending =
        bomOptions.find((o) => o.pendingItemCount > 0) ?? bomOptions[0]
      setSelectedMrId(firstWithPending.materialRequirementId)
    }
  }, [isOpen, bomOptions, initialMaterialRequirementId, selectedMrId])

  const { data: bomItems = [], isLoading: isLoadingItems } = useGetBomItems(
    selectedMrId || null,
    excludePurchaseOrderId,
    isOpen
  )

  useEffect(() => {
    if (!isOpen) return
    const nextSelected: Record<string, boolean> = {}
    const nextQty: Record<string, string> = {}
    for (const item of bomItems) {
      const isAddedInDraft = alreadyAddedMrItemIds.has(item.materialRequirementItemId)
      const disabled = item.isFullyOrdered || isAddedInDraft
      nextSelected[item.materialRequirementItemId] = !disabled
      nextQty[item.materialRequirementItemId] = String(item.pendingQty)
    }
    setSelectedMap(nextSelected)
    setQtyMap(nextQty)
  }, [bomItems, alreadyAddedMrItemIds, isOpen])

  const selectableItems = useMemo(
    () =>
      bomItems.filter(
        (i) => !i.isFullyOrdered && !alreadyAddedMrItemIds.has(i.materialRequirementItemId)
      ),
    [bomItems, alreadyAddedMrItemIds]
  )

  const selectedCount = useMemo(
    () =>
      selectableItems.filter((i) => {
        if (!selectedMap[i.materialRequirementItemId]) return false
        const val = Number(qtyMap[i.materialRequirementItemId])
        return Number.isFinite(val) && val > 0 && hasAtMostDecimalPlaces(val, 15)
      }).length,
    [selectableItems, selectedMap, qtyMap]
  )

  const allSelectableChecked =
    selectableItems.length > 0 &&
    selectableItems.every((i) => Boolean(selectedMap[i.materialRequirementItemId]))

  if (!isOpen) return null

  const handleToggleAll = () => {
    const target = !allSelectableChecked
    const updated: Record<string, boolean> = { ...selectedMap }
    for (const item of selectableItems) {
      updated[item.materialRequirementItemId] = target
    }
    setSelectedMap(updated)
  }

  const handleConfirmAdd = () => {
    const picked: SelectedBomLine[] = []
    for (const item of selectableItems) {
      if (!selectedMap[item.materialRequirementItemId]) continue
      const qty = Number(qtyMap[item.materialRequirementItemId])
      if (!Number.isFinite(qty) || qty <= 0) continue
      picked.push({ bomItem: item, orderQty: qty })
    }
    if (picked.length === 0) return
    onAddItems(picked)
    onClose()
  }

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-slate-900/45 backdrop-blur-xs">
      <div
        role="dialog"
        aria-modal="true"
        aria-labelledby="add-from-bom-title"
        className="bg-white rounded-2xl border border-slate-200 shadow-2xl max-w-4xl w-full max-h-[90dvh] flex flex-col overflow-hidden"
      >
        {/* Header */}
        <div className="px-6 py-4 border-b border-slate-100 flex items-center justify-between">
          <h2 id="add-from-bom-title" className="text-base font-bold text-slate-900">
            Add from bill of material
          </h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close"
            className="p-1.5 rounded-lg text-slate-400 hover:text-slate-600 hover:bg-slate-100 transition-colors cursor-pointer"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        {/* Body */}
        <div className="p-6 space-y-5 overflow-y-auto flex-1">
          <div>
            <label className="block text-xs font-semibold text-slate-600 mb-1.5">
              Bill of material
            </label>
            {isLoadingOptions ? (
              <div className="flex items-center gap-2 text-xs text-slate-400 py-2">
                <Loader2 className="w-3.5 h-3.5 animate-spin" /> Loading confirmed bills of material...
              </div>
            ) : bomOptions.length === 0 ? (
              <div className="px-4 py-3 rounded-xl bg-amber-50 border border-amber-200 text-xs text-amber-800">
                No Confirmed bills of material with shortages found for the selected warehouse.
              </div>
            ) : (
              <div className="relative">
                <select
                  value={selectedMrId}
                  onChange={(e) => setSelectedMrId(e.target.value)}
                  className="w-full px-3.5 py-2.5 border border-slate-200 rounded-xl text-xs font-semibold text-slate-800 bg-white focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
                >
                  <option value="">Select bill of material...</option>
                  {bomOptions.map((opt) => (
                    <option key={opt.materialRequirementId} value={opt.materialRequirementId}>
                      {opt.requirementNumber} — {opt.salesOrderNumber} ({opt.customerName}) ·{" "}
                      {opt.pendingItemCount} pending
                    </option>
                  ))}
                </select>
              </div>
            )}
          </div>

          <div className="border border-slate-200 rounded-xl overflow-hidden">
            <div className="overflow-x-auto">
              <table className="w-full text-left border-collapse">
                <thead>
                  <tr className="bg-slate-50 border-b border-slate-200 text-[11px] font-bold text-slate-500">
                    <th className="px-4 py-3 w-10">
                      <input
                        type="checkbox"
                        checked={allSelectableChecked}
                        disabled={selectableItems.length === 0}
                        onChange={handleToggleAll}
                        aria-label="Select all pending materials"
                        className="w-4 h-4 rounded border-slate-300 text-blue-600 accent-blue-600 cursor-pointer disabled:opacity-40"
                      />
                    </th>
                    <th className="px-4 py-3">Material</th>
                    <th className="px-3 py-3 w-20">Unit</th>
                    <th className="px-3 py-3 text-right">To buy</th>
                    <th className="px-3 py-3 text-right">Already on PO</th>
                    <th className="px-3 py-3 text-right">Pending</th>
                    <th className="px-4 py-3 w-40">Order now</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100 text-xs">
                  {isLoadingItems ? (
                    <tr>
                      <td colSpan={7} className="py-10 text-center text-slate-400">
                        <Loader2 className="w-4 h-4 animate-spin inline mr-2" />
                        Loading materials...
                      </td>
                    </tr>
                  ) : bomItems.length === 0 ? (
                    <tr>
                      <td colSpan={7} className="py-10 text-center text-slate-400">
                        {selectedMrId
                          ? "No shortages to purchase on this bill of material."
                          : "Select a bill of material above."}
                      </td>
                    </tr>
                  ) : (
                    bomItems.map((item) => {
                      const inCurrentPo = alreadyAddedMrItemIds.has(item.materialRequirementItemId)
                      const disabled = item.isFullyOrdered || inCurrentPo
                      const checked = !disabled && Boolean(selectedMap[item.materialRequirementItemId])
                      const rawQty = qtyMap[item.materialRequirementItemId] ?? ""
                      const numQty = Number(rawQty)
                      const qtyInvalid =
                        checked &&
                        (!Number.isFinite(numQty) ||
                          numQty <= 0 ||
                          !hasAtMostDecimalPlaces(numQty, 15))

                      return (
                        <tr
                          key={item.materialRequirementItemId}
                          className={
                            disabled
                              ? "bg-slate-50/70 text-slate-400"
                              : "hover:bg-slate-50/60 text-slate-700"
                          }
                        >
                          <td className="px-4 py-3">
                            <input
                              type="checkbox"
                              checked={checked}
                              disabled={disabled}
                              onChange={(e) =>
                                setSelectedMap((prev) => ({
                                  ...prev,
                                  [item.materialRequirementItemId]: e.target.checked,
                                }))
                              }
                              aria-label={`Select ${item.productName}`}
                              className="w-4 h-4 rounded border-slate-300 text-blue-600 accent-blue-600 cursor-pointer disabled:opacity-40 disabled:cursor-not-allowed"
                            />
                          </td>
                          <td className="px-4 py-3">
                            <div className="flex items-center gap-2">
                              <FileText className="w-3.5 h-3.5 text-slate-400 shrink-0" />
                              <div>
                                <div
                                  className={`font-semibold ${
                                    disabled ? "text-slate-400" : "text-slate-900"
                                  }`}
                                >
                                  {item.productCode} {item.productName}
                                </div>
                              </div>
                            </div>
                          </td>
                          <td className="px-3 py-3">
                            <span className="inline-flex items-center px-2 py-0.5 rounded-md bg-slate-100 text-slate-600 font-semibold text-[11px]">
                              {item.unitShortName}
                            </span>
                          </td>
                          <td className="px-3 py-3 text-right font-mono">
                            {formatDecimalQuantity(item.toBuyQty)}
                          </td>
                          <td className="px-3 py-3 text-right font-mono">
                            {formatDecimalQuantity(item.alreadyOnPoQty)}
                          </td>
                          <td className="px-3 py-3 text-right font-mono font-semibold">
                            {formatDecimalQuantity(item.pendingQty)}
                          </td>
                          <td className="px-4 py-3">
                            {item.isFullyOrdered ? (
                              <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full bg-emerald-50 text-emerald-700 border border-emerald-200 text-[11px] font-bold">
                                <Check className="w-3 h-3" /> Fully ordered
                              </span>
                            ) : inCurrentPo ? (
                              <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full bg-blue-50 text-blue-700 border border-blue-200 text-[11px] font-bold">
                                <PackageCheck className="w-3 h-3" /> In this PO
                              </span>
                            ) : (
                              <div>
                                <input
                                  type="number"
                                  step="any"
                                  min="0.000000000000001"
                                  value={rawQty}
                                  disabled={!checked}
                                  onChange={(e) =>
                                    setQtyMap((prev) => ({
                                      ...prev,
                                      [item.materialRequirementItemId]: e.target.value,
                                    }))
                                  }
                                  className={`w-full px-2.5 py-1.5 border rounded-lg text-xs font-mono bg-white focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500 disabled:bg-slate-50 disabled:text-slate-400 ${
                                    qtyInvalid ? "border-rose-400" : "border-slate-200"
                                  }`}
                                />
                                {qtyInvalid && (
                                  <p className="text-[10px] text-rose-600 mt-0.5">
                                    Invalid quantity
                                  </p>
                                )}
                              </div>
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
        </div>

        {/* Footer */}
        <div className="px-6 py-4 bg-slate-50 border-t border-slate-100 flex items-center justify-between gap-3">
          <div className="flex items-center gap-2 text-xs text-slate-600 font-medium">
            <span>{selectedCount} items selected</span>
            <span className="inline-flex items-center justify-center w-5 h-5 rounded-full bg-blue-100 text-blue-700 font-bold text-[11px]">
              {selectedCount}
            </span>
          </div>
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={onClose}
              className="px-4 py-2 rounded-lg border border-slate-200 bg-white text-xs font-bold text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Cancel
            </button>
            <button
              type="button"
              disabled={selectedCount === 0}
              onClick={handleConfirmAdd}
              className="px-4 py-2 rounded-lg bg-blue-600 text-white text-xs font-bold hover:bg-blue-700 shadow-xs disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer"
            >
              Add {selectedCount} {selectedCount === 1 ? "item" : "items"} to PO
            </button>
          </div>
        </div>
      </div>
    </div>
  )
}
