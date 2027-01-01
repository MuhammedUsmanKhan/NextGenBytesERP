import React from "react"
import type { CompanyProfileDto } from "@/api/system.api"
import type { PurchaseOrderDto } from "@/types/purchase-order.types"
import { amountToWordsPKR, sanitizePrintText } from "@/lib/amount-words"
import { formatDecimalQuantity } from "@/lib/number-format"

interface PurchaseOrderPrintTemplateProps {
  order: PurchaseOrderDto
  company?: CompanyProfileDto
  printedBy?: string
  printedAt?: Date
}

function formatDate(dateStr: string | null | undefined): string {
  if (!dateStr) return "-"
  const d = new Date(dateStr)
  if (Number.isNaN(d.getTime())) return "-"
  const day = String(d.getDate()).padStart(2, "0")
  const month = d.toLocaleString("en-US", { month: "short" })
  const year = String(d.getFullYear()).slice(-2)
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

function formatMoney(value: number): string {
  return new Intl.NumberFormat("en-US", {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(value)
}

export const PurchaseOrderPrintTemplate: React.FC<PurchaseOrderPrintTemplateProps> = ({
  order,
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
  const printedUser = sanitizePrintText(printedBy || order.createdBy)

  return (
    <div
      className="purchase-order-sheet bg-white text-slate-900 font-sans text-[9.5pt] leading-[1.45] w-full max-w-[210mm] mx-auto"
      data-printed-footer={`Printed: ${printedTimestamp}  |  By: ${printedUser}`}
    >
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
          <h1 className="text-[17pt] font-bold tracking-tight text-[#0e2a47] uppercase leading-none">
            PURCHASE ORDER
          </h1>
          <div className="mt-2.5 space-y-1 text-[9pt]">
            <div className="flex items-center justify-end gap-2">
              <span className="text-slate-500 font-medium">PO No.:</span>
              <span className="font-bold text-slate-900 tabular-nums">
                {sanitizePrintText(order.purchaseOrderNumber)}
              </span>
            </div>
            <div className="flex items-center justify-end gap-2">
              <span className="text-slate-500 font-medium">Date:</span>
              <span className="font-semibold text-slate-900 tabular-nums">
                {formatDate(order.orderDate)}
              </span>
            </div>
            <div className="flex items-center justify-end gap-2">
              <span className="text-slate-500 font-medium">Status:</span>
              <span className="font-semibold text-slate-900">{order.status}</span>
            </div>
          </div>
        </div>
      </div>

      <div className="grid grid-cols-2 gap-4 my-4">
        <div className="rounded border border-slate-300 px-3.5 py-2.5 space-y-1.5">
          <div className="grid grid-cols-[84px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Vendor</span>
            <span className="font-bold text-slate-900 break-words">
              {sanitizePrintText(order.vendorName)}
            </span>
          </div>
          <div className="grid grid-cols-[84px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Address</span>
            <span className="text-slate-800 break-words">
              {sanitizePrintText(order.vendorAddress, true)}
            </span>
          </div>
          <div className="grid grid-cols-[84px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Deliver To</span>
            <span className="text-slate-800">{sanitizePrintText(order.warehouseName)}</span>
          </div>
        </div>

        <div className="rounded border border-slate-300 px-3.5 py-2.5 space-y-1.5">
          <div className="grid grid-cols-[100px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Expected</span>
            <span className="text-slate-900 tabular-nums">
              {formatDate(order.expectedDeliveryDate)}
            </span>
          </div>
          <div className="grid grid-cols-[100px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Payment Terms</span>
            <span className="text-slate-800">{sanitizePrintText(order.paymentTerms)}</span>
          </div>
          <div className="grid grid-cols-[100px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Reference</span>
            <span className="text-slate-800 break-words">{sanitizePrintText(order.reference)}</span>
          </div>
        </div>
      </div>

      <table className="w-full border-collapse text-[8.5pt]">
        <thead className="table-header-group">
          <tr className="bg-[#0e2a47]/10 border-y border-[#0e2a47] text-[#0e2a47] font-bold">
            <th className="py-2 px-2 text-left w-[32px]">S/N</th>
            <th className="py-2 px-2 text-left w-[82px]">Item Code</th>
            <th className="py-2 px-2 text-left">Description</th>
            <th className="py-2 px-2 text-left w-[48px]">Unit</th>
            <th className="py-2 px-2 text-right w-[82px]">Qty</th>
            <th className="py-2 px-2 text-right w-[80px]">Rate</th>
            <th className="py-2 px-2 text-right w-[100px]">Amount</th>
          </tr>
        </thead>
        <tbody>
          {order.items.map((item, idx) => (
            <tr key={item.id} className="border-b border-slate-200 align-top">
              <td className="py-1.5 px-2 text-slate-600 tabular-nums">{idx + 1}</td>
              <td className="py-1.5 px-2 font-medium text-slate-900 tabular-nums whitespace-nowrap">
                {sanitizePrintText(item.productCode)}
              </td>
              <td className="py-1.5 px-2 text-slate-900 break-words">
                {sanitizePrintText(item.description || item.productName)}
              </td>
              <td className="py-1.5 px-2 text-slate-700 whitespace-nowrap">
                {sanitizePrintText(item.unitShortName)}
              </td>
              <td className="py-1.5 px-2 text-right text-slate-900 tabular-nums whitespace-nowrap">
                {formatDecimalQuantity(item.orderedQuantity)}
              </td>
              <td className="py-1.5 px-2 text-right text-slate-900 tabular-nums whitespace-nowrap">
                {formatMoney(item.unitPrice)}
              </td>
              <td className="py-1.5 px-2 text-right font-semibold text-slate-900 tabular-nums whitespace-nowrap">
                {formatMoney(item.lineAmount)}
              </td>
            </tr>
          ))}
        </tbody>
      </table>

      <div className="avoid-break mt-4 space-y-4">
        <div className="flex justify-end">
          <div className="w-[260px] border border-slate-300 rounded overflow-hidden text-[9pt]">
            <div className="flex items-center justify-between px-3 py-2 bg-[#0e2a47]/10 text-[#0e2a47] font-bold text-[10pt]">
              <span>Total Amount</span>
              <span className="tabular-nums">PKR {formatMoney(order.totalAmount)}</span>
            </div>
          </div>
        </div>

        <div className="border-y border-slate-300 py-2 px-3 bg-slate-50 text-[9pt]">
          <span className="font-semibold text-slate-600 mr-2">Amount in Words:</span>
          <span className="font-bold text-slate-900">{amountToWordsPKR(order.totalAmount)}</span>
        </div>

        <div className="pt-8 grid grid-cols-3 gap-8 text-center text-[9pt]">
          <div>
            <div className="border-b border-slate-400 h-10 mb-1.5 mx-2" />
            <div className="font-semibold text-slate-800">Prepared By</div>
          </div>
          <div>
            <div className="border-b border-slate-400 h-10 mb-1.5 mx-2" />
            <div className="font-semibold text-slate-800">Checked By</div>
          </div>
          <div>
            <div className="border-b border-slate-400 h-10 mb-1.5 mx-2" />
            <div className="font-semibold text-slate-800">Approved By</div>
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
