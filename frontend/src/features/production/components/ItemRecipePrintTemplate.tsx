import React from "react"
import type { CompanyProfileDto } from "@/api/system.api"
import type { ItemRecipeDto } from "@/types/item-recipe.types"
import { sanitizePrintText } from "@/lib/amount-words"
import { formatDecimalString } from "@/lib/number-format"

interface ItemRecipePrintTemplateProps {
  recipe: ItemRecipeDto
  company?: CompanyProfileDto
  printedBy?: string
  printedAt?: Date
}

function formatRecipeDate(dateStr: string | null | undefined): string {
  if (!dateStr) return "-"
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

export const ItemRecipePrintTemplate: React.FC<ItemRecipePrintTemplateProps> = ({
  recipe,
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
  const printedUser = sanitizePrintText(printedBy || recipe.createdBy)
  const effectiveDate = recipe.updatedAt ?? recipe.createdAt

  return (
    <div
      className="item-recipe-sheet bg-white text-slate-900 font-sans text-[9.5pt] leading-[1.45] w-full max-w-[210mm] mx-auto"
      data-printed-footer={`Printed: ${printedTimestamp}  |  By: ${printedUser}`}
    >
      {/* 1. Header */}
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

        {/* Right: Document Title + Recipe Code & Date */}
        <div className="text-right shrink-0">
          <h1 className="text-[17pt] font-bold tracking-tight text-[#0e2a47] uppercase leading-none">
            ITEM RECIPE
          </h1>
          <div className="mt-2.5 space-y-1 text-[9pt]">
            <div className="flex items-center justify-end gap-2">
              <span className="text-slate-500 font-medium">Recipe No.:</span>
              <span className="font-bold text-slate-900 tabular-nums">
                {sanitizePrintText(recipe.recipeCode)}
              </span>
            </div>
            <div className="flex items-center justify-end gap-2">
              <span className="text-slate-500 font-medium">Status:</span>
              <span className="font-semibold text-slate-900">
                {sanitizePrintText(recipe.status)}
              </span>
            </div>
            <div className="flex items-center justify-end gap-2">
              <span className="text-slate-500 font-medium">Date:</span>
              <span className="font-semibold text-slate-900 tabular-nums">
                {formatRecipeDate(effectiveDate)}
              </span>
            </div>
          </div>
        </div>
      </div>

      {/* 2. Two Product Information Blocks Side-by-Side */}
      <div className="grid grid-cols-2 gap-4 my-4">
        <div className="rounded border border-slate-300 px-3.5 py-2.5 space-y-1.5">
          <div className="grid grid-cols-[92px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Product Code</span>
            <span className="font-bold text-slate-900 tabular-nums">
              {sanitizePrintText(recipe.productCode)}
            </span>
          </div>
          <div className="grid grid-cols-[92px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Product Name</span>
            <span className="font-bold text-slate-900 break-words">
              {sanitizePrintText(recipe.productName)}
            </span>
          </div>
          <div className="grid grid-cols-[92px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Product Type</span>
            <span className="text-slate-800 break-words">
              {sanitizePrintText(recipe.productTypeName)}
            </span>
          </div>
        </div>

        <div className="rounded border border-slate-300 px-3.5 py-2.5 space-y-1.5">
          <div className="grid grid-cols-[96px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Unit</span>
            <span className="text-slate-900 font-semibold">
              {sanitizePrintText(
                recipe.unitShortName
                  ? `${recipe.unitName} (${recipe.unitShortName})`
                  : recipe.unitName
              )}
            </span>
          </div>
          <div className="grid grid-cols-[96px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Components</span>
            <span className="font-bold text-slate-900 tabular-nums">
              {recipe.items.length}
            </span>
          </div>
          <div className="grid grid-cols-[96px_1fr] gap-2">
            <span className="font-semibold text-slate-600">Created By</span>
            <span className="text-slate-800 break-words">
              {sanitizePrintText(recipe.createdBy)}
            </span>
          </div>
        </div>
      </div>

      {/* 3. Components Table (thead repeats on each printed page) */}
      <table className="w-full border-collapse text-[8.5pt]">
        <thead className="table-header-group">
          <tr className="bg-[#0e2a47]/10 border-y border-[#0e2a47] text-[#0e2a47] font-bold">
            <th className="py-2 px-2 text-left w-[32px]">S/N</th>
            <th className="py-2 px-2 text-left w-[78px]">Item Code</th>
            <th className="py-2 px-2 text-left">Item / Description</th>
            <th className="py-2 px-2 text-left w-[90px]">Type</th>
            <th className="py-2 px-2 text-left w-[48px]">Unit</th>
            <th className="py-2 px-2 text-right w-[112px]">Qty</th>
            <th className="py-2 px-2 text-right w-[90px]">Wastage</th>
          </tr>
        </thead>
        <tbody>
          {recipe.items.length === 0 ? (
            <tr>
              <td colSpan={7} className="py-6 text-center text-slate-500 border-b border-slate-200">
                No components on this recipe.
              </td>
            </tr>
          ) : (
            recipe.items.map((item, idx) => {
              const desc = item.description?.trim()
              const showDesc = Boolean(desc && desc !== item.itemName)
              return (
                <tr
                  key={item.id || `${item.itemId}-${idx}`}
                  className="border-b border-slate-200 align-top"
                >
                  <td className="py-1.5 px-2 text-left text-slate-600 tabular-nums">
                    {idx + 1}
                  </td>
                  <td className="py-1.5 px-2 text-left font-medium text-slate-900 tabular-nums whitespace-nowrap">
                    {sanitizePrintText(item.itemCode)}
                  </td>
                  <td className="py-1.5 px-2 text-left text-slate-900 whitespace-normal break-words">
                    <div className="font-semibold">{sanitizePrintText(item.itemName)}</div>
                    {showDesc && (
                      <div className="text-[8pt] text-slate-600">{sanitizePrintText(desc)}</div>
                    )}
                  </td>
                  <td className="py-1.5 px-2 text-left text-slate-700 whitespace-nowrap">
                    {sanitizePrintText(item.productTypeName)}
                  </td>
                  <td className="py-1.5 px-2 text-left text-slate-700 whitespace-nowrap">
                    {sanitizePrintText(item.unitShortName || item.unitName)}
                  </td>
                  <td className="py-1.5 px-2 text-right font-semibold text-slate-900 tabular-nums whitespace-nowrap">
                    {formatDecimalString(item.quantity, 15)}
                  </td>
                  <td className="py-1.5 px-2 text-right text-slate-900 tabular-nums whitespace-nowrap">
                    {formatDecimalString(item.wastage, 15)}
                  </td>
                </tr>
              )
            })
          )}
        </tbody>
      </table>

      {/* 4. Signatures */}
      <div className="avoid-break mt-6">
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

      {/* 5. Screen Preview Footer (print uses @page margin boxes for true Page X of Y) */}
      <div className="mt-8 pt-2.5 border-t border-slate-200 flex items-center justify-between text-[8pt] text-slate-500 print:hidden">
        <span>
          Printed: {printedTimestamp} &nbsp;|&nbsp; Printed By: {printedUser}
        </span>
        <span>Page 1 of 1 (Preview)</span>
      </div>
    </div>
  )
}
