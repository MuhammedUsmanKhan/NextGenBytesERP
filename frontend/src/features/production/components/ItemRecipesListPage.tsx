import { useEffect, useMemo, useState } from "react"
import { useNavigate } from "react-router-dom"
import {
  Copy,
  Edit2,
  Eye,
  Loader2,
  Plus,
  Printer,
  ScrollText,
  Search,
  Trash2,
} from "lucide-react"
import {
  useDeleteItemRecipe,
  useEligibleRecipeProducts,
  useGetItemRecipeById,
  useGetItemRecipes,
} from "@/hooks/useItemRecipes"
import { ItemRecipePrintModal } from "./ItemRecipePrintModal"
import { useAuthStore } from "@/stores/auth.store"
import {
  getProductTypeBadgeClasses,
  getRecipeStatusClasses,
  type ItemRecipeListDto,
} from "@/types/item-recipe.types"

const PAGE_SIZE = 20

const STATUS_OPTIONS = [
  { value: "", label: "All Statuses" },
  { value: "Draft", label: "Draft" },
  { value: "Active", label: "Active" },
  { value: "Inactive", label: "Inactive" },
]

export default function ItemRecipesListPage() {
  const navigate = useNavigate()
  const permissions = useAuthStore((s) => s.currentUser?.permissions ?? [])
  const canManage = permissions.includes("Production.Manage")

  const [searchQuery, setSearchQuery] = useState("")
  const [debouncedSearch, setDebouncedSearch] = useState("")
  const [productTypeFilter, setProductTypeFilter] = useState("")
  const [statusFilter, setStatusFilter] = useState("")
  const [page, setPage] = useState(1)
  const [recipeToDelete, setRecipeToDelete] = useState<ItemRecipeListDto | null>(null)
  const [printRecipeId, setPrintRecipeId] = useState<string | null>(null)
  const { data: recipeToPrint, isLoading: isLoadingPrintRecipe } = useGetItemRecipeById(printRecipeId)

  useEffect(() => {
    const timer = setTimeout(() => setDebouncedSearch(searchQuery), 300)
    return () => clearTimeout(timer)
  }, [searchQuery])

  const { data: pagedData, isLoading } = useGetItemRecipes({
    page,
    pageSize: PAGE_SIZE,
    search: debouncedSearch || undefined,
    productTypeId: productTypeFilter || undefined,
    status: statusFilter || undefined,
  })

  // Derive eligible parent product types (Finished Goods, Semi Finished) from eligible products lookup
  const { data: eligibleProducts = [] } = useEligibleRecipeProducts()
  const productTypeOptions = useMemo(() => {
    const map = new Map<string, string>()
    for (const product of eligibleProducts) {
      if (product.productTypeId && !map.has(product.productTypeId)) {
        map.set(product.productTypeId, product.productTypeName)
      }
    }
    return Array.from(map.entries()).map(([id, name]) => ({ id, name }))
  }, [eligibleProducts])

  const deleteMutation = useDeleteItemRecipe()

  const items = pagedData?.items ?? []
  const totalCount = pagedData?.totalCount ?? 0
  const totalPages = pagedData?.totalPages ?? 0
  const currentPage = pagedData?.page ?? 1

  const formatDateTime = (dateStr: string) => {
    const d = new Date(dateStr)
    return d.toLocaleDateString("en-US", {
      year: "numeric",
      month: "short",
      day: "numeric",
    })
  }

  const handleConfirmDelete = () => {
    if (!recipeToDelete) return
    deleteMutation.mutate(recipeToDelete.id, {
      onSuccess: () => setRecipeToDelete(null),
    })
  }

  return (
    <div className="space-y-6 select-none">
      {/* Breadcrumb */}
      <div className="flex items-center gap-2 text-xs text-slate-500 font-medium">
        <span>Home</span>
        <span>/</span>
        <span>Production</span>
        <span>/</span>
        <span className="text-slate-800">Item Recipes</span>
      </div>

      {/* Header */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 font-display">Item Recipes</h1>
          <p className="text-sm text-slate-500 mt-1">
            Manage Bills of Materials for Finished Goods and Semi Finished products.
          </p>
        </div>
        {canManage && (
          <button
            type="button"
            onClick={() => navigate("/production/item-recipes/new")}
            className="inline-flex items-center gap-2 px-4 py-2 bg-blue-600 text-white rounded-lg text-xs font-bold hover:bg-blue-700 shadow-sm transition-all active:scale-95 cursor-pointer self-start sm:self-auto"
          >
            <Plus className="w-4 h-4" /> New Recipe
          </button>
        )}
      </div>

      {/* Filters & Table Card */}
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
                placeholder="Search recipe ID, product code or name..."
                className="w-full pl-9 pr-4 py-2 border border-slate-200 rounded-lg text-xs text-slate-700 focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500 transition-all"
              />
            </div>

            <select
              aria-label="Filter by product type"
              value={productTypeFilter}
              onChange={(e) => {
                setProductTypeFilter(e.target.value)
                setPage(1)
              }}
              className="px-3 py-2 border border-slate-200 rounded-lg text-xs text-slate-700 focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500 transition-all bg-white"
            >
              <option value="">All Product Types</option>
              {productTypeOptions.map((pt) => (
                <option key={pt.id} value={pt.id}>
                  {pt.name}
                </option>
              ))}
            </select>

            <select
              aria-label="Filter by status"
              value={statusFilter}
              onChange={(e) => {
                setStatusFilter(e.target.value)
                setPage(1)
              }}
              className="px-3 py-2 border border-slate-200 rounded-lg text-xs text-slate-700 focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500 transition-all bg-white"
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
            <div className="px-6 py-14 text-center space-y-3">
              <div className="w-12 h-12 rounded-2xl bg-slate-50 border border-slate-200 flex items-center justify-center mx-auto text-slate-400">
                <ScrollText className="w-5 h-5" />
              </div>
              <div>
                <p className="text-sm font-bold text-slate-800">
                  {debouncedSearch || productTypeFilter || statusFilter
                    ? "No recipes match your filters"
                    : "No item recipes created yet"}
                </p>
                <p className="text-xs text-slate-500 mt-1">
                  {debouncedSearch || productTypeFilter || statusFilter
                    ? "Try clearing your search or selecting a different product type or status."
                    : "Create your first Bill of Materials recipe to define raw and packing ingredients."}
                </p>
              </div>
              {canManage && !(debouncedSearch || productTypeFilter || statusFilter) && (
                <button
                  type="button"
                  onClick={() => navigate("/production/item-recipes/new")}
                  className="inline-flex items-center gap-2 px-4 py-2 bg-blue-600 text-white rounded-lg text-xs font-bold hover:bg-blue-700 shadow-sm transition-all cursor-pointer"
                >
                  <Plus className="w-4 h-4" /> New Recipe
                </button>
              )}
            </div>
          ) : (
            <table className="w-full text-left border-collapse">
              <thead>
                <tr className="bg-slate-50 border-b border-slate-100 text-[10px] font-bold text-slate-400 uppercase tracking-wider">
                  <th className="px-6 py-4">Recipe ID</th>
                  <th className="px-6 py-4">Product Code</th>
                  <th className="px-6 py-4">Product Name</th>
                  <th className="px-6 py-4">Product Type</th>
                  <th className="px-6 py-4 text-center">No. of Items</th>
                  <th className="px-6 py-4">Status</th>
                  <th className="px-6 py-4">Last Updated</th>
                  <th className="px-6 py-4 text-right">Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-50 text-xs font-semibold text-slate-700">
                {items.map((item: ItemRecipeListDto) => (
                  <tr key={item.id} className="hover:bg-slate-50/60 transition-colors">
                    <td className="px-6 py-4 font-mono text-xs text-blue-600 font-bold">
                      {item.recipeCode}
                    </td>
                    <td className="px-6 py-4 font-mono text-xs text-slate-700">
                      {item.productCode}
                    </td>
                    <td className="px-6 py-4 font-bold text-slate-900">{item.productName}</td>
                    <td className="px-6 py-4">
                      <span
                        className={`inline-flex items-center px-2.5 py-0.5 rounded-full text-[11px] font-bold border ${getProductTypeBadgeClasses(
                          item.productTypeCode,
                          item.productTypeName
                        )}`}
                      >
                        {item.productTypeName}
                      </span>
                    </td>
                    <td className="px-6 py-4 text-center font-mono text-slate-700">
                      {item.itemCount}
                    </td>
                    <td className="px-6 py-4">
                      <span
                        className={`inline-flex items-center px-2.5 py-0.5 rounded-full text-[11px] font-extrabold border ${getRecipeStatusClasses(
                          item.status
                        )}`}
                      >
                        {item.status}
                      </span>
                    </td>
                    <td className="px-6 py-4 text-slate-500">{formatDateTime(item.lastUpdated)}</td>
                    <td className="px-6 py-4">
                      <div className="flex items-center justify-end gap-1.5">
                        <button
                          type="button"
                          onClick={() => navigate(`/production/item-recipes/${item.id}`)}
                          className="p-1.5 hover:bg-slate-100 text-slate-500 hover:text-slate-700 rounded-lg transition-colors cursor-pointer"
                          title="View Recipe"
                          aria-label={`View ${item.recipeCode}`}
                        >
                          <Eye className="w-3.5 h-3.5" />
                        </button>
                        <button
                          type="button"
                          onClick={() => setPrintRecipeId(item.id)}
                          className="p-1.5 hover:bg-slate-100 text-slate-500 hover:text-slate-700 rounded-lg transition-colors cursor-pointer"
                          title="Print Recipe"
                          aria-label={`Print ${item.recipeCode}`}
                        >
                          {printRecipeId === item.id && isLoadingPrintRecipe ? (
                            <Loader2 className="w-3.5 h-3.5 animate-spin" />
                          ) : (
                            <Printer className="w-3.5 h-3.5" />
                          )}
                        </button>
                        {canManage && (
                          <>
                            <button
                              type="button"
                              onClick={() => navigate(`/production/item-recipes/${item.id}/edit`)}
                              className="p-1.5 hover:bg-blue-50 text-blue-600 rounded-lg transition-colors cursor-pointer"
                              title="Edit Recipe"
                              aria-label={`Edit ${item.recipeCode}`}
                            >
                              <Edit2 className="w-3.5 h-3.5" />
                            </button>
                            <button
                              type="button"
                              onClick={() =>
                                navigate(`/production/item-recipes/new?duplicateFrom=${item.id}`)
                              }
                              className="p-1.5 hover:bg-indigo-50 text-indigo-600 rounded-lg transition-colors cursor-pointer"
                              title="Duplicate Recipe"
                              aria-label={`Duplicate ${item.recipeCode}`}
                            >
                              <Copy className="w-3.5 h-3.5" />
                            </button>
                            <button
                              type="button"
                              onClick={() => setRecipeToDelete(item)}
                              className="p-1.5 hover:bg-rose-50 text-slate-400 hover:text-rose-600 rounded-lg transition-colors cursor-pointer"
                              title="Delete Recipe"
                              aria-label={`Delete ${item.recipeCode}`}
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

      {recipeToPrint && (
        <ItemRecipePrintModal
          isOpen={!!printRecipeId}
          onClose={() => setPrintRecipeId(null)}
          recipe={recipeToPrint}
        />
      )}

      {/* Delete Confirmation Modal */}
      {recipeToDelete && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-slate-900/40 backdrop-blur-xs">
          <div
            role="dialog"
            aria-modal="true"
            aria-labelledby="delete-recipe-title"
            className="bg-white rounded-2xl border border-slate-100 shadow-2xl max-w-md w-full p-6 space-y-4"
          >
            <h3 id="delete-recipe-title" className="text-base font-bold text-slate-900">
              Delete Item Recipe?
            </h3>
            <p className="text-xs text-slate-600 leading-relaxed">
              Are you sure you want to delete recipe{" "}
              <strong className="font-mono text-slate-900">{recipeToDelete.recipeCode}</strong> for{" "}
              <strong className="text-slate-900">{recipeToDelete.productName}</strong>? Its Recipe ID
              will remain retired and never be reused.
            </p>
            <div className="flex items-center justify-end gap-2.5 pt-2">
              <button
                type="button"
                onClick={() => setRecipeToDelete(null)}
                disabled={deleteMutation.isPending}
                className="px-4 py-2 rounded-xl text-xs font-semibold text-slate-600 hover:bg-slate-100 cursor-pointer"
              >
                Cancel
              </button>
              <button
                type="button"
                onClick={handleConfirmDelete}
                disabled={deleteMutation.isPending}
                className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-rose-600 hover:bg-rose-700 text-white text-xs font-bold shadow-sm disabled:opacity-50 cursor-pointer"
              >
                {deleteMutation.isPending && <Loader2 className="w-3.5 h-3.5 animate-spin" />}
                Delete
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
