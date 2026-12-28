import { useMemo, useState } from "react"
import { useQuery } from "@tanstack/react-query"
import { useNavigate, useParams } from "react-router-dom"
import { ArrowLeft, Copy, Edit2, Loader2, Printer } from "lucide-react"
import { useGetItemRecipeById } from "@/hooks/useItemRecipes"
import { getCompanyProfile } from "@/api/system.api"
import { useAuthStore } from "@/stores/auth.store"
import { formatDecimalString } from "@/lib/number-format"
import {
  getProductTypeBadgeClasses,
  getRecipeStatusClasses,
} from "@/types/item-recipe.types"
import { ItemRecipePrintModal } from "./ItemRecipePrintModal"
import { ItemRecipePrintTemplate } from "./ItemRecipePrintTemplate"

export default function ItemRecipeViewPage() {
  const navigate = useNavigate()
  const { id } = useParams<{ id: string }>()
  const currentUser = useAuthStore((s) => s.currentUser)
  const permissions = currentUser?.permissions ?? []
  const canManage = permissions.includes("Production.Manage")

  const { data: recipe, isLoading } = useGetItemRecipeById(id ?? null)
  const [isPrintOpen, setIsPrintOpen] = useState(false)
  const { data: company } = useQuery({
    queryKey: ["system", "company-profile"],
    queryFn: getCompanyProfile,
    staleTime: 1000 * 60 * 10,
    enabled: !!recipe,
  })
  const printedAt = useMemo(() => new Date(), [recipe?.id])

  const formatQuantity = (value: string | number) => formatDecimalString(value, 15)

  const formatDate = (dateStr: string | null) => {
    if (!dateStr) return "—"
    return new Date(dateStr).toLocaleDateString("en-US", {
      year: "numeric",
      month: "short",
      day: "numeric",
    })
  }

  if (isLoading) {
    return (
      <div className="flex items-center justify-center py-20">
        <Loader2 className="w-6 h-6 text-slate-400 animate-spin" />
      </div>
    )
  }

  if (!recipe) {
    return (
      <div className="space-y-6 select-none">
        <div className="flex items-center gap-2 text-xs text-slate-500 font-medium">
          <span>Home</span>
          <span>/</span>
          <span>Production</span>
          <span>/</span>
          <span>Item Recipes</span>
          <span>/</span>
          <span className="text-slate-800">Not Found</span>
        </div>
        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-12 text-center space-y-3">
          <p className="text-sm font-semibold text-slate-500">Item Recipe not found.</p>
          <button
            type="button"
            onClick={() => navigate("/production/item-recipes")}
            className="px-4 py-2 bg-blue-600 text-white rounded-lg text-xs font-bold hover:bg-blue-700 cursor-pointer"
          >
            Back to Item Recipes
          </button>
        </div>
      </div>
    )
  }

  const printedBy = currentUser?.email || recipe.createdBy
  const printedAtFormatted = printedAt.toLocaleString("en-US", {
    year: "numeric",
    month: "short",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    hour12: true,
  })

  return (
    <>
      {!isPrintOpen && (
        <div
          className="printable-document item-recipe-print-root hidden print:block bg-white text-slate-900 w-full"
          style={
            {
              "--ir-printed-footer": `"Printed: ${printedAtFormatted.replace(/"/g, '\\"')}  |  Printed By: ${printedBy.replace(/"/g, '\\"')}"`,
            } as React.CSSProperties
          }
        >
          <ItemRecipePrintTemplate
            recipe={recipe}
            company={company}
            printedBy={printedBy}
            printedAt={printedAt}
          />
        </div>
      )}

      <div className="space-y-6 select-none print:hidden">
      {/* Breadcrumb */}
      <div className="flex items-center gap-2 text-xs text-slate-500 font-medium">
        <span>Home</span>
        <span>/</span>
        <span>Production</span>
        <span>/</span>
        <span>Item Recipes</span>
        <span>/</span>
        <span className="text-slate-800">{recipe.recipeCode}</span>
      </div>

      {/* Header */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div className="flex items-center gap-3">
          <button
            type="button"
            onClick={() => navigate("/production/item-recipes")}
            aria-label="Back to Item Recipes"
            className="p-2 hover:bg-slate-100 rounded-lg transition-colors cursor-pointer"
          >
            <ArrowLeft className="w-4 h-4 text-slate-600" />
          </button>
          <div className="flex items-center gap-3 flex-wrap">
            <h1 className="text-2xl font-bold text-slate-900 font-display font-mono">
              {recipe.recipeCode}
            </h1>
            <span
              className={`inline-flex items-center px-2.5 py-0.5 rounded-full text-[11px] font-extrabold border ${getRecipeStatusClasses(
                recipe.status
              )}`}
            >
              {recipe.status}
            </span>
          </div>
        </div>

        <div className="flex items-center gap-3 flex-wrap">
          <button
            type="button"
            onClick={() => setIsPrintOpen(true)}
            className="inline-flex items-center gap-1.5 px-4 py-2 border border-slate-200 bg-white text-slate-700 hover:bg-slate-50 rounded-lg text-xs font-bold transition-colors cursor-pointer"
          >
            <Printer className="w-3.5 h-3.5" /> Print
          </button>
          {canManage && (
            <>
              <button
                type="button"
                onClick={() =>
                  navigate(`/production/item-recipes/new?duplicateFrom=${recipe.id}`)
                }
                className="inline-flex items-center gap-1.5 px-4 py-2 border border-slate-200 bg-white text-slate-700 hover:bg-slate-50 rounded-lg text-xs font-bold transition-colors cursor-pointer"
              >
                <Copy className="w-3.5 h-3.5" /> Duplicate
              </button>
              <button
                type="button"
                onClick={() => navigate(`/production/item-recipes/${recipe.id}/edit`)}
                className="inline-flex items-center gap-1.5 px-4 py-2 bg-blue-600 text-white rounded-lg text-xs font-bold hover:bg-blue-700 shadow-sm transition-all active:scale-95 cursor-pointer"
              >
                <Edit2 className="w-3.5 h-3.5" /> Edit
              </button>
            </>
          )}
        </div>
      </div>

      {/* Header Details Card */}
      <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
        <h2 className="text-xs font-bold text-slate-400 uppercase tracking-wider mb-4">
          Product & Recipe Information
        </h2>
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
          <div>
            <label className="block text-[10px] font-bold text-slate-400 uppercase tracking-wider mb-1">
              Product Code
            </label>
            <p className="text-xs font-mono font-bold text-blue-600">{recipe.productCode}</p>
          </div>
          <div>
            <label className="block text-[10px] font-bold text-slate-400 uppercase tracking-wider mb-1">
              Product Name
            </label>
            <p className="text-xs font-bold text-slate-900">{recipe.productName}</p>
          </div>
          <div>
            <label className="block text-[10px] font-bold text-slate-400 uppercase tracking-wider mb-1">
              Product Type
            </label>
            <span
              className={`inline-flex items-center px-2.5 py-0.5 rounded-full text-[11px] font-bold border ${getProductTypeBadgeClasses(
                recipe.productTypeCode,
                recipe.productTypeName
              )}`}
            >
              {recipe.productTypeName}
            </span>
          </div>
          <div>
            <label className="block text-[10px] font-bold text-slate-400 uppercase tracking-wider mb-1">
              Unit
            </label>
            <p className="text-xs font-semibold text-slate-800">
              {recipe.unitName}
              {recipe.unitShortName ? ` (${recipe.unitShortName})` : ""}
            </p>
          </div>
        </div>
      </div>

      {/* Items Table */}
      <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
        <h2 className="text-xs font-bold text-slate-400 uppercase tracking-wider mb-4">
          Recipe Components ({recipe.items.length})
        </h2>
        <div className="overflow-x-auto">
          <table className="w-full text-left border-collapse">
            <thead>
              <tr className="bg-slate-50 border-b border-slate-100 text-[10px] font-bold text-slate-400 uppercase tracking-wider">
                <th className="px-4 py-3 w-10">#</th>
                <th className="px-4 py-3">Item Code</th>
                <th className="px-4 py-3">Item Name</th>
                <th className="px-4 py-3">Description</th>
                <th className="px-4 py-3">Type</th>
                <th className="px-4 py-3">Unit</th>
                <th className="px-4 py-3 text-right">Quantity</th>
                <th className="px-4 py-3 text-right">Wastage</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-50 text-xs font-semibold text-slate-700">
              {recipe.items.map((item, idx) => (
                <tr key={item.id} className="hover:bg-slate-50/50 transition-colors">
                  <td className="px-4 py-3 text-slate-400 font-mono">{idx + 1}</td>
                  <td className="px-4 py-3 font-mono text-blue-600 font-bold">{item.itemCode}</td>
                  <td className="px-4 py-3 font-bold text-slate-900">{item.itemName}</td>
                  <td className="px-4 py-3 text-slate-500">{item.description ?? "—"}</td>
                  <td className="px-4 py-3">
                    <span
                      className={`inline-flex items-center px-2 py-0.5 rounded-full text-[11px] font-bold border ${getProductTypeBadgeClasses(
                        item.productTypeCode,
                        item.productTypeName
                      )}`}
                    >
                      {item.productTypeName}
                    </span>
                  </td>
                  <td className="px-4 py-3 font-mono text-slate-600">
                    {item.unitShortName || item.unitName}
                  </td>
                  <td className="px-4 py-3 text-right font-mono text-slate-900">
                    {formatQuantity(item.quantity)}
                  </td>
                  <td className="px-4 py-3 text-right font-mono text-slate-600">
                    {formatQuantity(item.wastage)}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {/* Audit Trail */}
      <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
        <h2 className="text-xs font-bold text-slate-400 uppercase tracking-wider mb-2">
          Audit Trail
        </h2>
        <div className="grid grid-cols-1 md:grid-cols-2 gap-4 text-xs">
          <div>
            <span className="text-slate-400 font-semibold">Created: </span>
            <span className="text-slate-700 font-semibold">
              {formatDate(recipe.createdAt)} by {recipe.createdBy}
            </span>
          </div>
          {recipe.updatedAt && (
            <div>
              <span className="text-slate-400 font-semibold">Last Updated: </span>
              <span className="text-slate-700 font-semibold">
                {formatDate(recipe.updatedAt)} by {recipe.updatedBy}
              </span>
            </div>
          )}
        </div>
      </div>
      </div>

      <ItemRecipePrintModal
        isOpen={isPrintOpen}
        onClose={() => setIsPrintOpen(false)}
        recipe={recipe}
      />
    </>
  )
}
