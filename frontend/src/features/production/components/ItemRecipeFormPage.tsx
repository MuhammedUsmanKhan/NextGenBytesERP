import { useEffect, useMemo, useState } from "react"
import { useNavigate, useParams, useSearchParams } from "react-router-dom"
import { useFieldArray, useForm, type Resolver } from "react-hook-form"
import { zodResolver } from "@hookform/resolvers/zod"
import { z } from "zod"
import {
  AlertTriangle,
  ArrowLeft,
  Loader2,
  Plus,
  Save,
  Trash2,
} from "lucide-react"
import {
  useCreateItemRecipe,
  useEligibleRecipeIngredients,
  useEligibleRecipeProducts,
  useGetItemRecipeById,
  useNextItemRecipeCode,
  useUpdateItemRecipe,
} from "@/hooks/useItemRecipes"
import {
  classifyRecipeProductType,
  getProductTypeBadgeClasses,
  type ItemRecipeProductOptionDto,
  type ItemRecipeStatus,
} from "@/types/item-recipe.types"
import { SearchableProductCombobox } from "./SearchableProductCombobox"
import { hasAtMostDecimalPlacesStr } from "@/lib/number-format"

const DECIMAL_15_REGEX = /^\d+(\.\d{1,15})?$/

function isPositiveDecimalString(value: string): boolean {
  if (!DECIMAL_15_REGEX.test(value)) return false
  const [intPart, fracPart = ""] = value.split(".")
  return Number(intPart) > 0 || /[1-9]/.test(fracPart)
}

const itemRowSchema = z.object({
  itemId: z.string().min(1, "Item is required"),
  description: z.string().max(500).optional().nullable(),
  quantity: z
    .string()
    .trim()
    .min(1, "Quantity is required")
    .regex(DECIMAL_15_REGEX, "Enter a valid number with at most 15 decimal places")
    .refine((v) => hasAtMostDecimalPlacesStr(v, 15), "Max 15 decimal places")
    .refine(isPositiveDecimalString, "Quantity must be greater than 0"),
  wastage: z
    .string()
    .trim()
    .min(1, "Wastage is required")
    .regex(DECIMAL_15_REGEX, "Enter a valid number with at most 15 decimal places")
    .refine((v) => hasAtMostDecimalPlacesStr(v, 15), "Max 15 decimal places"),
  // Display-only metadata stored in form state so existing rows render even before async lookup settles
  itemCode: z.string().optional(),
  itemName: z.string().optional(),
  productTypeCode: z.string().optional(),
  productTypeName: z.string().optional(),
  unitShortName: z.string().optional(),
})

const recipeSchema = z
  .object({
    productId: z.string().min(1, "Product is required"),
    status: z.enum(["Draft", "Active", "Inactive"]),
    items: z.array(itemRowSchema).min(1, "At least one item is required"),
  })
  .superRefine((val, ctx) => {
    const seen = new Set<string>()
    val.items.forEach((row, idx) => {
      if (row.itemId && row.itemId === val.productId) {
        ctx.addIssue({
          code: z.ZodIssueCode.custom,
          message: "Product cannot be added as its own ingredient",
          path: ["items", idx, "itemId"],
        })
      }
      if (row.itemId) {
        if (seen.has(row.itemId)) {
          ctx.addIssue({
            code: z.ZodIssueCode.custom,
            message: "Duplicate item in recipe",
            path: ["items", idx, "itemId"],
          })
        }
        seen.add(row.itemId)
      }
    })
  })

type FormValues = z.infer<typeof recipeSchema>

const createEmptyRow = () => ({
  itemId: "",
  description: "",
  quantity: "1",
  wastage: "0",
  itemCode: "",
  itemName: "",
  productTypeCode: "",
  productTypeName: "",
  unitShortName: "",
})

export default function ItemRecipeFormPage() {
  "use no memo"

  const navigate = useNavigate()
  const { id } = useParams<{ id: string }>()
  const [searchParams] = useSearchParams()
  const duplicateFromId = searchParams.get("duplicateFrom")

  const isEdit = !!id
  const sourceRecipeId = id ?? duplicateFromId ?? null

  const { data: sourceRecipe, isLoading: isLoadingRecipe } = useGetItemRecipeById(sourceRecipeId)
  const { data: nextRecipeCode } = useNextItemRecipeCode(!isEdit)
  const { data: eligibleProducts = [], isLoading: isLoadingProducts } = useEligibleRecipeProducts()

  const createMutation = useCreateItemRecipe()
  const updateMutation = useUpdateItemRecipe()

  const [pendingProductChange, setPendingProductChange] = useState<{
    productId: string
    option: ItemRecipeProductOptionDto | null
  } | null>(null)
  const [showLeaveConfirm, setShowLeaveConfirm] = useState(false)
  const [newlyAddedIndex, setNewlyAddedIndex] = useState<number | null>(null)
  const [initializedForSourceId, setInitializedForSourceId] = useState<string | null>(null)

  const {
    register,
    control,
    handleSubmit,
    watch,
    setValue,
    reset,
    formState: { errors, isDirty },
  } = useForm<FormValues>({
    resolver: zodResolver(recipeSchema) as Resolver<FormValues>,
    defaultValues: {
      productId: "",
      status: "Draft",
      items: [createEmptyRow()],
    },
  })

  const { fields, append, remove, replace } = useFieldArray({ control, name: "items" })

  useEffect(() => {
    if (!sourceRecipe || initializedForSourceId === sourceRecipe.id) return

    reset({
      productId: sourceRecipe.productId,
      status: (isEdit ? sourceRecipe.status : "Draft") as ItemRecipeStatus,
      items:
        sourceRecipe.items.length > 0
          ? sourceRecipe.items.map((item) => ({
              itemId: item.itemId,
              description: item.description ?? "",
              quantity: String(item.quantity ?? "1"),
              wastage: String(item.wastage ?? "0"),
              itemCode: item.itemCode,
              itemName: item.itemName,
              productTypeCode: item.productTypeCode,
              productTypeName: item.productTypeName,
              unitShortName: item.unitShortName,
            }))
          : [createEmptyRow()],
    })
    setInitializedForSourceId(sourceRecipe.id)
  }, [sourceRecipe, isEdit, initializedForSourceId, reset])

  const selectedProductId = watch("productId")
  const watchedItems = watch("items")

  const { data: eligibleIngredients = [], isLoading: isLoadingIngredients } =
    useEligibleRecipeIngredients(selectedProductId || null)

  const selectedProduct = useMemo(() => {
    const fromOptions = eligibleProducts.find((p) => p.id === selectedProductId)
    if (fromOptions) return fromOptions
    if (sourceRecipe && sourceRecipe.productId === selectedProductId) {
      return {
        id: sourceRecipe.productId,
        productCode: sourceRecipe.productCode,
        name: sourceRecipe.productName,
        productTypeId: sourceRecipe.productTypeId,
        productTypeCode: sourceRecipe.productTypeCode,
        productTypeName: sourceRecipe.productTypeName,
        unitId: sourceRecipe.unitId,
        unitName: sourceRecipe.unitName,
        unitShortName: sourceRecipe.unitShortName,
        colorScheme: null,
        status: "Active",
      } satisfies ItemRecipeProductOptionDto
    }
    return null
  }, [eligibleProducts, selectedProductId, sourceRecipe])

  const parentProductKind = classifyRecipeProductType(
    selectedProduct?.productTypeCode,
    selectedProduct?.productTypeName
  )

  const isSubmitting = createMutation.isPending || updateMutation.isPending

  // Warn browser on tab close/refresh when there are unsaved changes
  useEffect(() => {
    if (!isDirty || isSubmitting) return
    const handleBeforeUnload = (e: BeforeUnloadEvent) => {
      e.preventDefault()
      e.returnValue = ""
    }
    window.addEventListener("beforeunload", handleBeforeUnload)
    return () => window.removeEventListener("beforeunload", handleBeforeUnload)
  }, [isDirty, isSubmitting])

  const applyProductChange = (productId: string) => {
    setValue("productId", productId, { shouldDirty: true, shouldValidate: true })
    replace([createEmptyRow()])
    setNewlyAddedIndex(null)
  }

  const handleProductChange = (
    nextProductId: string,
    option: ItemRecipeProductOptionDto | null
  ) => {
    if (nextProductId === selectedProductId) return

    const hasEnteredRows = watchedItems.some(
      (row) =>
        Boolean(row.itemId) ||
        Boolean(row.description?.trim()) ||
        row.quantity.trim() !== "1" ||
        row.wastage.trim() !== "0"
    )

    if (selectedProductId && hasEnteredRows) {
      setPendingProductChange({ productId: nextProductId, option })
      return
    }

    applyProductChange(nextProductId)
  }

  const handleIngredientSelect = (
    index: number,
    itemId: string,
    option: ItemRecipeProductOptionDto | null
  ) => {
    setValue(`items.${index}.itemId`, itemId, { shouldDirty: true, shouldValidate: true })
    setValue(`items.${index}.description`, option?.name ?? "", { shouldDirty: true })
    setValue(`items.${index}.itemCode`, option?.productCode ?? "")
    setValue(`items.${index}.itemName`, option?.name ?? "")
    setValue(`items.${index}.productTypeCode`, option?.productTypeCode ?? "")
    setValue(`items.${index}.productTypeName`, option?.productTypeName ?? "")
    setValue(`items.${index}.unitShortName`, option?.unitShortName ?? "")
  }

  const handleAddRow = (focusNew = true) => {
    const nextIdx = fields.length
    append(createEmptyRow())
    if (focusNew) setNewlyAddedIndex(nextIdx)
  }

  const handleRowKeyDown = (e: React.KeyboardEvent, index: number) => {
    if (e.key === "Enter" && index === fields.length - 1) {
      e.preventDefault()
      handleAddRow(true)
    }
  }

  const handleCancelClick = () => {
    if (isDirty) {
      setShowLeaveConfirm(true)
      return
    }
    navigate("/production/item-recipes")
  }

  const onSubmit = (data: FormValues) => {
    const payload = {
      productId: data.productId,
      status: data.status,
      items: data.items.map((item) => ({
        itemId: item.itemId,
        description: item.description?.trim() ? item.description.trim() : null,
        quantity: item.quantity.trim(),
        wastage: item.wastage.trim(),
      })),
    }

    if (isEdit && id) {
      updateMutation.mutate(
        { id, data: payload },
        {
          onSuccess: (updated) => {
            reset(data)
            navigate(`/production/item-recipes/${updated.id}`)
          },
        }
      )
    } else {
      createMutation.mutate(payload, {
        onSuccess: (created) => {
          reset(data)
          navigate(`/production/item-recipes/${created.id}`)
        },
      })
    }
  }

  if (sourceRecipeId && isLoadingRecipe) {
    return (
      <div className="flex items-center justify-center py-20">
        <Loader2 className="w-6 h-6 text-slate-400 animate-spin" />
      </div>
    )
  }

  const selectedIngredientIds = new Set(watchedItems.map((r) => r.itemId).filter(Boolean))

  return (
    <div className="space-y-6 select-none">
      {/* Breadcrumb */}
      <div className="flex items-center gap-2 text-xs text-slate-500 font-medium">
        <span>Home</span>
        <span>/</span>
        <span>Production</span>
        <span>/</span>
        <span>Item Recipes</span>
        <span>/</span>
        <span className="text-slate-800">
          {isEdit ? `Edit ${sourceRecipe?.recipeCode ?? ""}` : duplicateFromId ? "Duplicate Recipe" : "New Recipe"}
        </span>
      </div>

      {/* Header */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div className="flex items-center gap-3">
          <button
            type="button"
            onClick={handleCancelClick}
            aria-label="Back to Item Recipes"
            className="p-2 hover:bg-slate-100 rounded-lg transition-colors cursor-pointer"
          >
            <ArrowLeft className="w-4 h-4 text-slate-600" />
          </button>
          <div>
            <h1 className="text-2xl font-bold text-slate-900 font-display">
              {isEdit
                ? `Edit Item Recipe — ${sourceRecipe?.recipeCode ?? ""}`
                : duplicateFromId
                  ? "Duplicate Item Recipe"
                  : "New Item Recipe"}
            </h1>
            <p className="text-xs text-slate-500 mt-0.5">
              Define the Bill of Materials and component quantities with wastage.
            </p>
          </div>
        </div>

        <div className="flex items-center gap-3">
          <button
            type="button"
            onClick={handleCancelClick}
            disabled={isSubmitting}
            className="px-4 py-2 border border-slate-200 bg-white text-xs font-semibold text-slate-700 hover:bg-slate-50 rounded-lg transition-colors cursor-pointer disabled:opacity-50"
          >
            Cancel
          </button>
          <button
            type="submit"
            form="item-recipe-form"
            disabled={isSubmitting}
            className="inline-flex items-center gap-2 px-5 py-2 bg-blue-600 text-white rounded-lg text-xs font-bold hover:bg-blue-700 shadow-sm transition-all active:scale-95 cursor-pointer disabled:opacity-50"
          >
            {isSubmitting ? (
              <Loader2 className="w-3.5 h-3.5 animate-spin" />
            ) : (
              <Save className="w-3.5 h-3.5" />
            )}
            Save
          </button>
        </div>
      </div>

      <form id="item-recipe-form" onSubmit={handleSubmit(onSubmit)} className="space-y-6">
        {/* Recipe Header Card */}
        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6 space-y-5">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <h2 className="text-xs font-bold text-slate-400 uppercase tracking-wider">
              Recipe Header
            </h2>
            {selectedProduct && (
              <span className="text-[11px] font-medium text-slate-500">
                Allowed components:{" "}
                <strong className="text-slate-700">
                  {parentProductKind === "finished"
                    ? "Semi Finished, Raw Material, Packing Material"
                    : "Raw Material, Packing Material only"}
                </strong>
              </span>
            )}
          </div>

          <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
            {/* Recipe ID */}
            <div>
              <label className="block text-[10px] font-bold text-slate-400 uppercase tracking-wider mb-1.5">
                Recipe ID
              </label>
              <input
                type="text"
                readOnly
                value={isEdit ? (sourceRecipe?.recipeCode ?? "") : (nextRecipeCode ?? "Loading...")}
                className="w-full px-3 py-2 border border-slate-200 rounded-lg text-xs font-mono font-bold text-slate-600 bg-slate-50 focus:outline-none"
              />
            </div>

            {/* Product Searchable Dropdown */}
            <div className="lg:col-span-2">
              <label className="block text-[10px] font-bold text-slate-400 uppercase tracking-wider mb-1.5">
                Product <span className="text-rose-500">*</span>
              </label>
              <SearchableProductCombobox
                options={eligibleProducts}
                value={selectedProductId}
                onChange={handleProductChange}
                isLoading={isLoadingProducts}
                placeholder="Search active Finished Goods or Semi Finished..."
                emptyMessage="No active Finished Goods or Semi Finished products found."
                error={errors.productId?.message}
                ariaLabel="Select recipe product"
              />
              {errors.productId && (
                <p className="text-xs text-rose-600 mt-1">{errors.productId.message}</p>
              )}
            </div>

            {/* Status */}
            <div>
              <label
                htmlFor="recipe-status"
                className="block text-[10px] font-bold text-slate-400 uppercase tracking-wider mb-1.5"
              >
                Status <span className="text-rose-500">*</span>
              </label>
              <select
                id="recipe-status"
                {...register("status")}
                className="w-full px-3 py-2 border border-slate-200 rounded-lg text-xs font-semibold text-slate-700 bg-white focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
              >
                <option value="Draft">Draft</option>
                <option value="Active">Active</option>
                <option value="Inactive">Inactive</option>
              </select>
            </div>

            {/* Auto-filled Product Code */}
            <div>
              <label className="block text-[10px] font-bold text-slate-400 uppercase tracking-wider mb-1.5">
                Product Code
              </label>
              <input
                type="text"
                readOnly
                value={selectedProduct?.productCode ?? "—"}
                className="w-full px-3 py-2 border border-slate-200 rounded-lg text-xs font-mono text-slate-600 bg-slate-50 focus:outline-none"
              />
            </div>

            {/* Auto-filled Product Name */}
            <div>
              <label className="block text-[10px] font-bold text-slate-400 uppercase tracking-wider mb-1.5">
                Product Name
              </label>
              <input
                type="text"
                readOnly
                value={selectedProduct?.name ?? "—"}
                className="w-full px-3 py-2 border border-slate-200 rounded-lg text-xs text-slate-700 bg-slate-50 focus:outline-none"
              />
            </div>

            {/* Auto-filled Product Type */}
            <div>
              <label className="block text-[10px] font-bold text-slate-400 uppercase tracking-wider mb-1.5">
                Product Type
              </label>
              <div className="w-full px-3 py-1.5 border border-slate-200 rounded-lg bg-slate-50 min-h-[34px] flex items-center">
                {selectedProduct ? (
                  <span
                    className={`inline-flex items-center px-2 py-0.5 rounded-full text-[11px] font-bold border ${getProductTypeBadgeClasses(
                      selectedProduct.productTypeCode,
                      selectedProduct.productTypeName
                    )}`}
                  >
                    {selectedProduct.productTypeName}
                  </span>
                ) : (
                  <span className="text-xs text-slate-400">—</span>
                )}
              </div>
            </div>

            {/* Auto-filled Unit */}
            <div>
              <label className="block text-[10px] font-bold text-slate-400 uppercase tracking-wider mb-1.5">
                Unit
              </label>
              <input
                type="text"
                readOnly
                value={
                  selectedProduct
                    ? `${selectedProduct.unitName}${selectedProduct.unitShortName ? ` (${selectedProduct.unitShortName})` : ""}`
                    : "—"
                }
                className="w-full px-3 py-2 border border-slate-200 rounded-lg text-xs text-slate-700 bg-slate-50 focus:outline-none"
              />
            </div>
          </div>
        </div>

        {/* Recipe Items Table Card */}
        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6 space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div>
              <h2 className="text-xs font-bold text-slate-400 uppercase tracking-wider">
                Recipe Components <span className="text-rose-500">*</span>
              </h2>
              <p className="text-[11px] text-slate-500 mt-0.5">
                Press <kbd className="px-1.5 py-0.5 bg-slate-100 border border-slate-200 rounded text-[10px] font-mono">Enter</kbd> on the last row&apos;s Quantity or Wastage to add another row inline.
              </p>
            </div>
            <button
              type="button"
              disabled={!selectedProductId}
              onClick={() => handleAddRow(true)}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-bold text-blue-600 bg-blue-50 hover:bg-blue-100 rounded-lg transition-colors cursor-pointer disabled:opacity-40 disabled:cursor-not-allowed"
            >
              <Plus className="w-3.5 h-3.5" /> Add Item
            </button>
          </div>

          {!selectedProductId && (
            <div className="p-4 rounded-xl bg-amber-50/70 border border-amber-200 text-xs text-amber-800">
              Select a Product above first so eligible component items can be filtered by product type.
            </div>
          )}

          <div className="overflow-x-visible">
            <div className="overflow-x-auto pb-2">
              <table className="w-full text-left border-collapse min-w-[820px]">
                <thead>
                  <tr className="bg-slate-50 border-b border-slate-100 text-[10px] font-bold text-slate-400 uppercase tracking-wider">
                    <th className="px-3 py-3 w-10">#</th>
                    <th className="px-3 py-3 min-w-[260px]">Item</th>
                    <th className="px-3 py-3 min-w-[180px]">Description</th>
                    <th className="px-3 py-3 w-36">Type</th>
                    <th className="px-3 py-3 w-24">Unit</th>
                    <th className="px-3 py-3 w-32">Quantity</th>
                    <th className="px-3 py-3 w-32">Wastage</th>
                    <th className="px-3 py-3 w-12 text-right"></th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-50 text-xs font-semibold text-slate-700">
                  {fields.length === 0 ? (
                    <tr>
                      <td colSpan={8} className="px-4 py-8 text-center text-slate-400">
                        No items added. Click &quot;Add Item&quot; to begin.
                      </td>
                    </tr>
                  ) : (
                    fields.map((field, index) => {
                      const rowValue = watchedItems[index]
                      const matchedOption = eligibleIngredients.find(
                        (opt) => opt.id === rowValue?.itemId
                      )
                      const typeCode =
                        matchedOption?.productTypeCode ?? rowValue?.productTypeCode ?? ""
                      const typeName =
                        matchedOption?.productTypeName ?? rowValue?.productTypeName ?? ""
                      const unitShort =
                        matchedOption?.unitShortName ?? rowValue?.unitShortName ?? "—"

                      const rowOptions = eligibleIngredients.filter(
                        (opt) =>
                          opt.id === rowValue?.itemId || !selectedIngredientIds.has(opt.id)
                      )

                      const rowErrors = errors.items?.[index]

                      return (
                        <tr key={field.id} className="align-top hover:bg-slate-50/40">
                          <td className="px-3 py-3 text-slate-400 font-mono">{index + 1}</td>

                          <td className="px-3 py-2">
                            <SearchableProductCombobox
                              options={rowOptions}
                              value={rowValue?.itemId ?? ""}
                              onChange={(itemId, opt) =>
                                handleIngredientSelect(index, itemId, opt)
                              }
                              disabled={!selectedProductId}
                              isLoading={isLoadingIngredients}
                              placeholder={
                                selectedProductId
                                  ? "Search item by code or name..."
                                  : "Select header product first"
                              }
                              emptyMessage="No eligible component items found."
                              error={rowErrors?.itemId?.message}
                              ariaLabel={`Recipe item row ${index + 1}`}
                              autoFocus={newlyAddedIndex === index}
                            />
                            {rowErrors?.itemId && (
                              <p className="text-[11px] text-rose-600 mt-1">
                                {rowErrors.itemId.message}
                              </p>
                            )}
                          </td>

                          <td className="px-3 py-2">
                            <input
                              type="text"
                              {...register(`items.${index}.description`)}
                              placeholder="Auto-filled description"
                              className="w-full px-2.5 py-2 border border-slate-200 rounded-lg text-xs text-slate-700 bg-white focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
                            />
                          </td>

                          <td className="px-3 py-2.5">
                            {typeName ? (
                              <span
                                className={`inline-flex items-center px-2 py-0.5 rounded-full text-[11px] font-bold border whitespace-nowrap ${getProductTypeBadgeClasses(
                                  typeCode,
                                  typeName
                                )}`}
                              >
                                {typeName}
                              </span>
                            ) : (
                              <span className="text-slate-400 text-xs">—</span>
                            )}
                          </td>

                          <td className="px-3 py-3 font-mono text-xs text-slate-600">
                            {unitShort || "—"}
                          </td>

                          <td className="px-3 py-2">
                            <input
                              type="text"
                              inputMode="decimal"
                              {...register(`items.${index}.quantity`)}
                              onKeyDown={(e) => handleRowKeyDown(e, index)}
                              className={`w-full px-2.5 py-2 border rounded-lg text-xs font-mono text-slate-800 bg-white focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500 ${
                                rowErrors?.quantity ? "border-rose-400" : "border-slate-200"
                              }`}
                            />
                            {rowErrors?.quantity && (
                              <p className="text-[11px] text-rose-600 mt-1">
                                {rowErrors.quantity.message}
                              </p>
                            )}
                          </td>

                          <td className="px-3 py-2">
                            <input
                              type="text"
                              inputMode="decimal"
                              {...register(`items.${index}.wastage`)}
                              onKeyDown={(e) => handleRowKeyDown(e, index)}
                              className={`w-full px-2.5 py-2 border rounded-lg text-xs font-mono text-slate-800 bg-white focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500 ${
                                rowErrors?.wastage
                                  ? "border-rose-400"
                                  : "border-slate-200"
                              }`}
                            />
                            {rowErrors?.wastage && (
                              <p className="text-[11px] text-rose-600 mt-1">
                                {rowErrors.wastage.message}
                              </p>
                            )}
                          </td>

                          <td className="px-3 py-2 text-right">
                            <button
                              type="button"
                              disabled={fields.length <= 1}
                              onClick={() => remove(index)}
                              title={
                                fields.length <= 1
                                  ? "At least one item is required"
                                  : "Remove item"
                              }
                              aria-label={`Remove row ${index + 1}`}
                              className="p-2 hover:bg-rose-50 text-slate-400 hover:text-rose-600 rounded-lg transition-colors cursor-pointer disabled:opacity-30 disabled:cursor-not-allowed"
                            >
                              <Trash2 className="w-3.5 h-3.5" />
                            </button>
                          </td>
                        </tr>
                      )
                    })
                  )}
                </tbody>
              </table>
            </div>
          </div>

          {errors.items &&
            typeof errors.items === "object" &&
            !Array.isArray(errors.items) &&
            "message" in errors.items && (
              <p className="text-xs text-rose-600">{String(errors.items.message)}</p>
            )}
        </div>
      </form>

      {/* Product Change Confirmation Modal */}
      {pendingProductChange && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-slate-900/40 backdrop-blur-xs">
          <div
            role="dialog"
            aria-modal="true"
            aria-labelledby="change-product-title"
            className="bg-white rounded-2xl border border-slate-100 shadow-2xl max-w-md w-full p-6 space-y-4"
          >
            <div className="flex items-start gap-3">
              <div className="p-2 rounded-xl bg-amber-50 text-amber-600 border border-amber-200 shrink-0">
                <AlertTriangle className="w-5 h-5" />
              </div>
              <div>
                <h3 id="change-product-title" className="text-base font-bold text-slate-900">
                  Change Recipe Product?
                </h3>
                <p className="text-xs text-slate-600 mt-1 leading-relaxed">
                  Changing the product to{" "}
                  <strong className="text-slate-900">
                    {pendingProductChange.option?.name ?? "the selected product"}
                  </strong>{" "}
                  will clear all existing recipe item rows because allowed component types depend on
                  the selected product type.
                </p>
              </div>
            </div>
            <div className="flex items-center justify-end gap-2.5 pt-2">
              <button
                type="button"
                onClick={() => setPendingProductChange(null)}
                className="px-4 py-2 rounded-xl text-xs font-semibold text-slate-600 hover:bg-slate-100 cursor-pointer"
              >
                Keep Current Product
              </button>
              <button
                type="button"
                onClick={() => {
                  applyProductChange(pendingProductChange.productId)
                  setPendingProductChange(null)
                }}
                className="px-4 py-2 rounded-xl bg-amber-600 hover:bg-amber-700 text-white text-xs font-bold shadow-sm cursor-pointer"
              >
                Change & Clear Rows
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Unsaved Changes Confirmation Modal */}
      {showLeaveConfirm && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-slate-900/40 backdrop-blur-xs">
          <div
            role="dialog"
            aria-modal="true"
            aria-labelledby="leave-confirm-title"
            className="bg-white rounded-2xl border border-slate-100 shadow-2xl max-w-md w-full p-6 space-y-4"
          >
            <h3 id="leave-confirm-title" className="text-base font-bold text-slate-900">
              Discard Unsaved Changes?
            </h3>
            <p className="text-xs text-slate-600 leading-relaxed">
              You have unsaved changes on this recipe. Leaving now will discard them.
            </p>
            <div className="flex items-center justify-end gap-2.5 pt-2">
              <button
                type="button"
                onClick={() => setShowLeaveConfirm(false)}
                className="px-4 py-2 rounded-xl text-xs font-semibold text-slate-600 hover:bg-slate-100 cursor-pointer"
              >
                Continue Editing
              </button>
              <button
                type="button"
                onClick={() => navigate("/production/item-recipes")}
                className="px-4 py-2 rounded-xl bg-rose-600 hover:bg-rose-700 text-white text-xs font-bold shadow-sm cursor-pointer"
              >
                Discard & Leave
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
