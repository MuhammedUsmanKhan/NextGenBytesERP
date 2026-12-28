import React from "react"
import type { CompanyProfileDto } from "@/api/system.api"
import type { SalesOrderDto } from "@/types/sales-order.types"
import {
  amountToWordsPKR,
  computeOrderTotals,
  sanitizePrintText,
} from "@/lib/amount-words"

interface CustomerOrderPrintTemplateProps {
  order: SalesOrderDto
  company?: CompanyProfileDto
  printedBy?: string
  printedAt?: Date
}

function formatOrderDate(dateStr: string): string {
  const date = new Date(dateStr)
  if (Number.isNaN(date.getTime())) return "-"
  const day = String(date.getDate()).padStart(2, "0")
  const month = date.toLocaleString("en-US", { month: "short" })
  const year = String(date.getFullYear()).slice(-2)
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

function formatQty(value: number): string {
  return new Intl.NumberFormat("en-US", {
    minimumFractionDigits: 0,
    maximumFractionDigits: 15,
  }).format(value)
}

function formatMoney(value: number): string {
  return new Intl.NumberFormat("en-US", {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(value)
}

export const CustomerOrderPrintTemplate: React.FC<CustomerOrderPrintTemplateProps> = ({
  order,
  company,
  printedBy,
  printedAt = new Date(),
}) => {
  const { subTotal, discount, tax, netAmount } = computeOrderTotals(
    order.items,
    order.discountAmount,
    order.taxAmount
  )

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
      className="customer-order-sheet bg-white text-slate-900 font-sans text-[9.5pt] leading-[1.45] w-full max-w-[210mm] mx-auto"
      data-printed-footer={`Printed: ${printedTimestamp}  |  By: ${printedUser}`}
    >
      {/* 1. Header */}
      <div
        className={`flex items-start gap-6 pb-4 border-b-2 border-[#0e2a47] ${
          hasCompanyDetails ? "justify-between" : "justify-end"
        }`}
      >
        {/* Left: Company Logo + Details (hidden when Company Settings are not configured) */}
        {hasCompanyDetails && (
          <div className="flex items-start gap-3.5 min-w-0">
            {logoUrl ? (
              <img
                src={logoUrl}
                alt={`${companyName} logo`}
                className="w-14 h-14 object-contain shrink-0 rounded border border-slate-200 bg-white p-1"
              />
            ) : (
              <div
                aria-label="Company logo placeholder"
                className="w-14 h-14 shrink-0 rounded border border-[#0e2a47]/30 bg-[#0e2a47]/5 flex items-center justify-center text-[#0e2a47] font-bold text-sm tracking-wider"
              >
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

        {/* Right: Document Title + Order No. & Date */}
        <div className="text-right shrink-0">
          <h1 className="text-[17pt] font-bold tracking-tight text-[#0e2a47] uppercase leading-none">
            CUSTOMER ORDER
          </h1>
          <div className="mt-2.5 space-y-1 text-[9pt]">
            <div className="flex items-center justify-end gap-2">
              <span className="text-slate-500 font-medium">Order No.:</span>
              <span className="font-bold text-slate-900 tabular-nums">
                {sanitizePrintText(order.salesOrderNumber)}
              </span>
            </div>
            <div className="flex items-center justify-end gap-2">
              <span className="text-slate-500 font-medium">Date:</span>
              <span className="font-semibold text-slate-900 tabular-nums">
                {formatOrderDate(order.orderDate)}
              </span>
            </div>
          </div>
        </div>
      </div>

      {/* 2. Two Information Blocks Side-by-Side */}
      <div className="grid grid-cols-2 gap-4 my-4">
        <div className="rounded border border-slate-300 px-3.5 py-2.5 space-y-1.5">
          <div className="grid grid-cols-[72px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Party</span>
            <span className="font-bold text-slate-900 break-words">
              {sanitizePrintText(order.customerName)}
            </span>
          </div>
          <div className="grid grid-cols-[72px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Address</span>
            <span className="text-slate-800 break-words">
              {sanitizePrintText(order.address || order.customerAddress, true)}
            </span>
          </div>
        </div>

        <div className="rounded border border-slate-300 px-3.5 py-2.5 space-y-1.5">
          <div className="grid grid-cols-[92px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Entry #</span>
            <span className="font-bold text-slate-900 tabular-nums">
              {sanitizePrintText(order.salesOrderNumber)}
            </span>
          </div>
          <div className="grid grid-cols-[92px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Customer PO</span>
            <span className="text-slate-800 break-words">
              {sanitizePrintText(order.customerPurchaseOrderNumber)}
            </span>
          </div>
          <div className="grid grid-cols-[92px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Remarks</span>
            <span className="text-slate-800 break-words">
              {sanitizePrintText(order.remarks)}
            </span>
          </div>
        </div>
      </div>

      {/* 3. Items Table (thead repeats on each printed page) */}
      <table className="w-full border-collapse text-[9pt]">
        <thead className="table-header-group">
          <tr className="bg-[#0e2a47]/10 border-y border-[#0e2a47] text-[#0e2a47] font-bold">
            <th className="py-2 px-2 text-left w-[36px]">S/N</th>
            <th className="py-2 px-2 text-left w-[84px]">Item Code</th>
            <th className="py-2 px-2 text-left">Description</th>
            <th className="py-2 px-2 text-left w-[58px]">Unit</th>
            <th className="py-2 px-2 text-right w-[82px]">Qty</th>
            <th className="py-2 px-2 text-right w-[82px]">Rate</th>
            <th className="py-2 px-2 text-right w-[104px]">Amount</th>
          </tr>
        </thead>
        <tbody>
          {order.items.length === 0 ? (
            <tr>
              <td colSpan={7} className="py-6 text-center text-slate-500 border-b border-slate-200">
                No items on this order.
              </td>
            </tr>
          ) : (
            order.items.map((item, idx) => {
              const lineAmount = item.quantity * item.unitPrice
              const description = sanitizePrintText(item.description || item.productName)
              return (
                <tr
                  key={item.id || `${item.productId}-${idx}`}
                  className="border-b border-slate-200 align-top"
                >
                  <td className="py-1.5 px-2 text-left text-slate-600 tabular-nums">
                    {idx + 1}
                  </td>
                  <td className="py-1.5 px-2 text-left font-medium text-slate-900 tabular-nums whitespace-nowrap">
                    {sanitizePrintText(item.productCode)}
                  </td>
                  <td className="py-1.5 px-2 text-left text-slate-900 whitespace-normal break-words">
                    {description}
                  </td>
                  <td className="py-1.5 px-2 text-left text-slate-700 whitespace-nowrap">
                    {sanitizePrintText(item.unitShortName)}
                  </td>
                  <td className="py-1.5 px-2 text-right text-slate-900 tabular-nums whitespace-nowrap">
                    {formatQty(item.quantity)}
                  </td>
                  <td className="py-1.5 px-2 text-right text-slate-900 tabular-nums whitespace-nowrap">
                    {formatMoney(item.unitPrice)}
                  </td>
                  <td className="py-1.5 px-2 text-right font-semibold text-slate-900 tabular-nums whitespace-nowrap">
                    {formatMoney(lineAmount)}
                  </td>
                </tr>
              )
            })
          )}
        </tbody>
      </table>

      {/* 4, 5 & 6. Totals, Amount in Words & Signatures (keep together on page) */}
      <div className="avoid-break mt-4 space-y-4">
        {/* 4. Totals Box on the Right */}
        <div className="flex justify-end">
          <div className="w-[260px] border border-slate-300 rounded overflow-hidden text-[9pt]">
            <div className="flex items-center justify-between px-3 py-1.5 border-b border-slate-200">
              <span className="text-slate-600 font-medium">Subtotal</span>
              <span className="font-semibold text-slate-900 tabular-nums">
                {formatMoney(subTotal)}
              </span>
            </div>
            {discount > 0 && (
              <div className="flex items-center justify-between px-3 py-1.5 border-b border-slate-200">
                <span className="text-slate-600 font-medium">Discount</span>
                <span className="font-semibold text-slate-900 tabular-nums">
                  -{formatMoney(discount)}
                </span>
              </div>
            )}
            {tax > 0 && (
              <div className="flex items-center justify-between px-3 py-1.5 border-b border-slate-200">
                <span className="text-slate-600 font-medium">Tax</span>
                <span className="font-semibold text-slate-900 tabular-nums">
                  {formatMoney(tax)}
                </span>
              </div>
            )}
            <div className="flex items-center justify-between px-3 py-2 bg-[#0e2a47]/10 text-[#0e2a47] font-bold text-[10pt]">
              <span>Net Amount</span>
              <span className="tabular-nums">{formatMoney(netAmount)}</span>
            </div>
          </div>
        </div>

        {/* 5. Amount in Words (Full-Width Line) */}
        <div className="border-y border-slate-300 py-2 px-3 bg-slate-50 text-[9pt]">
          <span className="font-semibold text-slate-600 mr-2">Amount in Words:</span>
          <span className="font-bold text-slate-900">{amountToWordsPKR(netAmount)}</span>
        </div>

        {/* 6. Signatures */}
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

      {/* 7. Screen Preview Footer (print uses @page margin boxes for true Page X of Y) */}
      <div className="mt-8 pt-2.5 border-t border-slate-200 flex items-center justify-between text-[8pt] text-slate-500 print:hidden">
        <span>
          Printed: {printedTimestamp} &nbsp;|&nbsp; Printed By: {printedUser}
        </span>
        <span>Page 1 of 1 (Preview)</span>
      </div>
    </div>
  )
}
