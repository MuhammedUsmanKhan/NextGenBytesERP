export type ItemRecipeStatus = "Draft" | "Active" | "Inactive"

export type RecipeProductTypeKind =
  | "finished"
  | "semi"
  | "raw"
  | "packing"
  | "unknown"

export interface ItemRecipeItemDto {
  id: string
  itemId: string
  itemCode: string
  itemName: string
  description: string | null
  productTypeId: string
  productTypeCode: string
  productTypeName: string
  unitId: string
  unitName: string
  unitShortName: string
  quantity: string
  wastage: string
  sortOrder: number
}

export interface ItemRecipeListDto {
  id: string
  recipeCode: string
  productId: string
  productCode: string
  productName: string
  productTypeId: string
  productTypeCode: string
  productTypeName: string
  itemCount: number
  status: ItemRecipeStatus
  lastUpdated: string
}

export interface ItemRecipeDto {
  id: string
  recipeCode: string
  productId: string
  productCode: string
  productName: string
  productTypeId: string
  productTypeCode: string
  productTypeName: string
  unitId: string
  unitName: string
  unitShortName: string
  status: ItemRecipeStatus
  items: ItemRecipeItemDto[]
  createdAt: string
  createdBy: string
  updatedAt: string | null
  updatedBy: string | null
}

export interface ItemRecipeProductOptionDto {
  id: string
  productCode: string
  name: string
  productTypeId: string
  productTypeCode: string
  productTypeName: string
  unitId: string
  unitName: string
  unitShortName: string
  colorScheme: string | null
  status: string
}

export interface CreateItemRecipeItemRequest {
  itemId: string
  description?: string | null
  quantity: string
  wastage: string
}

export interface CreateItemRecipeRequest {
  productId: string
  status: ItemRecipeStatus
  items: CreateItemRecipeItemRequest[]
}

export type UpdateItemRecipeRequest = CreateItemRecipeRequest

export interface ItemRecipeQueryParams {
  page?: number
  pageSize?: number
  search?: string
  productTypeId?: string
  status?: string
}

export function classifyRecipeProductType(
  productTypeCode?: string | null,
  productTypeName?: string | null
): RecipeProductTypeKind {
  const code = (productTypeCode ?? "").trim().toUpperCase()
  if (code === "FIN") return "finished"
  if (code === "SEMI") return "semi"
  if (code === "RAW") return "raw"
  if (code === "PACK") return "packing"

  const name = (productTypeName ?? "").trim().toUpperCase()
  if (name.includes("FINISHED GOODS")) return "finished"
  if (name.includes("SEMI FINISHED") || name.includes("SEMI-FINISHED")) return "semi"
  if (name.includes("RAW")) return "raw"
  if (name.includes("PACK")) return "packing"

  return "unknown"
}

export function isAllowedRecipeIngredient(
  parentTypeCode?: string | null,
  parentTypeName?: string | null,
  componentTypeCode?: string | null,
  componentTypeName?: string | null
): boolean {
  const parentKind = classifyRecipeProductType(parentTypeCode, parentTypeName)
  const componentKind = classifyRecipeProductType(componentTypeCode, componentTypeName)

  if (parentKind === "finished") {
    return componentKind === "semi" || componentKind === "raw" || componentKind === "packing"
  }
  if (parentKind === "semi") {
    return componentKind === "raw" || componentKind === "packing"
  }
  return false
}

export function getProductTypeBadgeClasses(
  productTypeCode?: string | null,
  productTypeName?: string | null
): string {
  switch (classifyRecipeProductType(productTypeCode, productTypeName)) {
    case "finished":
      return "bg-emerald-50 text-emerald-700 border-emerald-200"
    case "semi":
      return "bg-indigo-50 text-indigo-700 border-indigo-200"
    case "raw":
      return "bg-amber-50 text-amber-700 border-amber-200"
    case "packing":
      return "bg-sky-50 text-sky-700 border-sky-200"
    default:
      return "bg-slate-100 text-slate-600 border-slate-200"
  }
}

export function getRecipeStatusClasses(status: ItemRecipeStatus | string): string {
  switch (status) {
    case "Active":
      return "bg-emerald-50 text-emerald-700 border-emerald-200"
    case "Draft":
      return "bg-amber-50 text-amber-700 border-amber-200"
    case "Inactive":
      return "bg-slate-100 text-slate-600 border-slate-200"
    default:
      return "bg-slate-100 text-slate-600 border-slate-200"
  }
}
