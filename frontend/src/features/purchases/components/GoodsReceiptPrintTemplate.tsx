import React from "react"
import type { CompanyProfileDto } from "@/api/system.api"
import type { GoodsReceiptPrintDto } from "@/types/goods-receipt.types"
import { sanitizePrintText } from "@/lib/amount-words"
import { formatDecimalQuantity } from "@/lib/number-format"

interface GoodsReceiptPrintTemplateProps {
  grn: GoodsReceiptPrintDto
  company?: CompanyProfileDto
  printedBy?: string
  printedAt?: Date
}

function formatDate(dateStr: string | null | undefined): string {
  if (!dateStr) return "—"
  const d = new Date(dateStr)
  if (Number.isNaN(d.getTime())) return "—"
  const day = String(d.getDate()).padStart(2, "0")
  const month = d.toLocaleString("en-US", { month: "short" })
  const year = d.getFullYear()
  return `${day}-${month}-${year}`
}

function formatPrintedTimestamp(date: Date): string {
  return date.toLocaleString("en-US", {
    year: "numeric",
    month: "short",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    hour12: true,
  })
}

export const GoodsReceiptPrintTemplate: React.FC<GoodsReceiptPrintTemplateProps> = ({
  grn,
  company,
  printedBy,
  printedAt = new Date(),
}) => {
  const hasCompanyDetails = Boolean(company?.name?.trim())
  const companyName = company?.name?.trim() || ""
  const companyAddress = sanitizePrintText(company?.address, true)
  const companyPhone = sanitizePrintText(company?.phone)
  const companyEmail = sanitizePrintText(company?.email)
  const companyNtn = sanitizePrintText(company?.ntn)
  const companyStrn = sanitizePrintText(company?.strn)
  const logoUrl = company?.logoUrl?.trim() || null

  const printedTimestamp = formatPrintedTimestamp(printedAt)
  const printedUser = sanitizePrintText(printedBy || grn.preparedBy)

  const seenPoItemIds = new Set<string>()

  return (
    <div
      className="goods-receipt-sheet bg-white text-slate-900 font-sans text-[9.5pt] leading-[1.45] w-full max-w-[210mm] mx-auto"
      data-printed-footer={`Printed: ${printedTimestamp}  |  By: ${printedUser}`}
    >
      {/* Header */}
      <div
        className={`flex items-start gap-6 pb-4 border-b-2 border-[#0e2a47] ${
          hasCompanyDetails ? "justify-between" : "justify-end"
        }`}
      >
        {hasCompanyDetails && (
          <div className="flex items-start gap-3.5 min-w-0">
            {logoUrl ? (
              <img
                src={logoUrl}
                alt={`${companyName} logo`}
                className="w-14 h-14 object-contain shrink-0 rounded border border-slate-200 bg-white p-1"
              />
            ) : (
              <div className="w-14 h-14 shrink-0 rounded border border-[#0e2a47]/30 bg-[#0e2a47]/5 flex items-center justify-center text-[#0e2a47] font-bold text-sm">
                {companyName
                  .split(/\s+/)
                  .slice(0, 2)
                  .map((w) => w[0]?.toUpperCase() ?? "")
                  .join("") || "CO"}
              </div>
            )}

            <div className="space-y-0.5 text-[8.5pt] text-slate-700 min-w-0">
              <div className="text-[12pt] font-bold text-[#0e2a47] leading-tight">
                {companyName}
              </div>
              <div className="text-slate-700 break-words">{companyAddress}</div>
              <div className="flex flex-wrap gap-x-4 gap-y-0.5">
                <span>
                  <span className="font-semibold text-slate-800">Phone:</span> {companyPhone}
                </span>
                <span>
                  <span className="font-semibold text-slate-800">Email:</span> {companyEmail}
                </span>
              </div>
              <div className="flex flex-wrap gap-x-4 gap-y-0.5">
                <span>
                  <span className="font-semibold text-slate-800">NTN:</span> {companyNtn}
                </span>
                <span>
                  <span className="font-semibold text-slate-800">STRN:</span> {companyStrn}
                </span>
              </div>
            </div>
          </div>
        )}

        <div className="text-right shrink-0">
          <div className="text-[15pt] font-extrabold tracking-tight text-[#0e2a47] uppercase leading-none">
            Goods Receiving Note
          </div>
          <div className="mt-1.5 text-[11pt] font-bold font-mono text-slate-900">
            {grn.receiptNumber}
          </div>
          <div className="mt-1 inline-block px-2 py-0.5 rounded bg-emerald-100 text-emerald-800 text-[8pt] font-semibold">
            {grn.status}
          </div>
        </div>
      </div>

      {/* Metadata 2-Column Block */}
      <div className="grid grid-cols-2 gap-6 py-4 text-[8.8pt] border-b border-slate-200">
        <div className="space-y-1.5">
          <div className="grid grid-cols-[100px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Vendor:</span>
            <span className="font-bold text-slate-900 break-words">{sanitizePrintText(grn.vendorName)}</span>
          </div>
          <div className="grid grid-cols-[100px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Address:</span>
            <span className="text-slate-800 break-words">{sanitizePrintText(grn.vendorAddress, true)}</span>
          </div>
          <div className="grid grid-cols-[100px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Warehouse:</span>
            <span className="font-medium text-slate-900">{sanitizePrintText(grn.warehouseName)}</span>
          </div>
          <div className="grid grid-cols-[100px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Container no.:</span>
            <span className="text-slate-800 font-mono">{sanitizePrintText(grn.containerNumber)}</span>
          </div>
          <div className="grid grid-cols-[100px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Remarks:</span>
            <span className="text-slate-800 break-words">{sanitizePrintText(grn.remarks)}</span>
          </div>
        </div>

        <div className="space-y-1.5">
          <div className="grid grid-cols-[95px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Date:</span>
            <span className="font-medium text-slate-900">{formatDate(grn.receiptDate)}</span>
          </div>
          <div className="grid grid-cols-[95px_1fr] gap-2">
            <span className="font-semibold text-slate-600">PO no.:</span>
            <span className="font-mono font-semibold text-slate-900">{sanitizePrintText(grn.purchaseOrderNumber)}</span>
          </div>
          <div className="grid grid-cols-[95px_1fr] gap-2">
            <span className="font-semibold text-slate-600">DC no.:</span>
            <span className="font-mono font-bold text-slate-900">{sanitizePrintText(grn.dcNumber)}</span>
          </div>
          <div className="grid grid-cols-[95px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Vehicle no.:</span>
            <span className="text-slate-800 font-mono">{sanitizePrintText(grn.vehicleNumber)}</span>
          </div>
          <div className="grid grid-cols-[95px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Seal no.:</span>
            <span className="text-slate-800 font-mono">{sanitizePrintText(grn.sealNumber)}</span>
          </div>
        </div>
      </div>

      {/* Items Table — No rates/prices/amounts */}
      <table className="w-full border-collapse text-[8.5pt] mt-4">
        <thead className="table-header-group">
          <tr className="bg-[#0e2a47]/10 border-y border-[#0e2a47] text-[#0e2a47] font-bold">
            <th className="py-2 px-2 text-left">Item</th>
            <th className="py-2 px-2 text-left">Description</th>
            <th className="py-2 px-2 text-left w-[110px]">Lot no.</th>
            <th className="py-2 px-2 text-center w-[54px]">Unit</th>
            <th className="py-2 px-2 text-right w-[90px]">Ord Bal</th>
            <th className="py-2 px-2 text-right w-[90px]">Rec Qty</th>
          </tr>
        </thead>
        <tbody>
          {grn.items.map((item) => {
            const isFirstLotForPoLine = !seenPoItemIds.has(item.purchaseOrderItemId)
            if (isFirstLotForPoLine) seenPoItemIds.add(item.purchaseOrderItemId)

            return (
              <tr key={item.id} className="border-b border-slate-200 align-top">
                <td className="py-2 px-2 text-slate-900 font-medium">
                  <span className="font-mono text-slate-700 mr-1.5">{sanitizePrintText(item.productCode)}</span>
                  <span>{sanitizePrintText(item.productName)}</span>
                </td>
                <td className="py-2 px-2 text-slate-700 break-words">
                  {sanitizePrintText(item.description)}
                </td>
                <td className="py-2 px-2 font-mono text-slate-700">
                  {sanitizePrintText(item.lotNumber)}
                </td>
                <td className="py-2 px-2 text-center text-slate-700 font-medium whitespace-nowrap">
                  {sanitizePrintText(item.unitShortName)}
                </td>
                <td className="py-2 px-2 text-right text-slate-700 tabular-nums whitespace-nowrap">
                  {isFirstLotForPoLine ? formatDecimalQuantity(item.orderBalanceQuantity) : "—"}
                </td>
                <td className="py-2 px-2 text-right font-bold text-slate-900 tabular-nums whitespace-nowrap">
                  {formatDecimalQuantity(item.receivedQuantity)}
                </td>
              </tr>
            )
          })}
        </tbody>
      </table>

      {/* Totals per unit & Signatures */}
      <div className="avoid-break mt-4 space-y-6">
        <div className="rounded-lg bg-[#0e2a47]/5 border border-[#0e2a47]/20 px-4 py-2.5 flex flex-wrap items-center justify-end gap-4 text-[9.5pt]">
          <span className="text-slate-600 font-medium">Total received:</span>
          <div className="flex flex-wrap gap-4 font-bold text-[#0e2a47] tabular-nums">
            {grn.unitTotals.map((ut) => (
              <span key={ut.unitShortName}>
                {formatDecimalQuantity(ut.totalQuantity)} {ut.unitShortName}
              </span>
            ))}
          </div>
        </div>

        <div className="pt-8 grid grid-cols-3 gap-8 text-center text-[9pt]">
          <div>
            <div className="border-b border-slate-400 h-10 mb-1.5 mx-2" />
            <div className="font-semibold text-slate-800">Prepared by</div>
          </div>
          <div>
            <div className="border-b border-slate-400 h-10 mb-1.5 mx-2" />
            <div className="font-semibold text-slate-800">Checked by</div>
          </div>
          <div>
            <div className="border-b border-slate-400 h-10 mb-1.5 mx-2" />
            <div className="font-semibold text-slate-800">Approved by</div>
          </div>
        </div>
      </div>

      <div className="mt-8 pt-2.5 border-t border-slate-200 flex items-center justify-between text-[8pt] text-slate-500 print:hidden">
        <span>
          Printed: {printedTimestamp} &nbsp;|&nbsp; Printed By: {printedUser}
        </span>
        <span>Page 1 of 1 (Preview)</span>
      </div>
    </div>
  )
}
