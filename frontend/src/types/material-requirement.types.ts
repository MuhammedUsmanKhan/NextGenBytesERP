export type MaterialRequirementStatus = "Draft" | "Confirmed" | "Cancelled"

export type MaterialRequirementItemRole =
  | "Finished"
  | "SemiFinished"
  | "RawMaterial"
  | "PackingMaterial"

export interface MaterialRequirementListDto {
  id: string
  requirementNumber: string
  requirementDate: string
  reference: string | null
  status: MaterialRequirementStatus
  salesOrderId: string
  salesOrderNumber: string
  customerName: string
  warehouseId: string
  warehouseName: string
  materialCount: number
  shortageCount: number
  lastUpdated: string
}

export interface MaterialRequirementItemDto {
  id: string
  productId: string
  productCode: string
  productName: string
  itemRole: MaterialRequirementItemRole | string
  unitId: string
  unitName: string
  unitShortName: string
  decimalPlaces: number
  requiredQty: number
  roundedRequiredQty: number
  availableStockQty: number
  reservedFromStockQty: number
  onOrderFreeQty: number
  toBuyQty: number
  sortOrder: number
}

export interface MaterialRequirementBreakdownNodeDto {
  id: string
  parentNodeId: string | null
  productId: string
  productCode: string
  productName: string
  itemRole: MaterialRequirementItemRole | string
  unitShortName: string
  recipeId: string | null
  recipeCode: string | null
  demandQty: number
  stockUsedQty: number
  toProduceQty: number
  depth: number
  sortOrder: number
}

export interface MaterialRequirementSummaryDto {
  totalOrderedQty: number
  readyInStockQty: number
  toProduceQty: number
  totalMaterialsCount: number
  materialsShortCount: number
}

export interface CalculateMaterialRequirementRequest {
  salesOrderId: string
  warehouseId: string
  useFinishedStock: boolean
  useSemiFinishedStock: boolean
  useMaterialStock: boolean
  countOpenPOs: boolean
}

export interface CalculateMaterialRequirementResponse {
  salesOrderId: string
  salesOrderNumber: string
  warehouseId: string
  warehouseName: string
  summary: MaterialRequirementSummaryDto
  breakdownNodes: MaterialRequirementBreakdownNodeDto[]
  items: MaterialRequirementItemDto[]
}

export interface SaveMaterialRequirementRequest {
  salesOrderId: string
  warehouseId: string
  requirementDate: string
  reference?: string | null
  useFinishedStock: boolean
  useSemiFinishedStock: boolean
  useMaterialStock: boolean
  countOpenPOs: boolean
}

export interface MaterialRequirementResponse {
  id: string
  requirementNumber: string
  requirementDate: string
  reference: string | null
  status: MaterialRequirementStatus
  salesOrderId: string
  salesOrderNumber: string
  customerName: string
  warehouseId: string
  warehouseName: string
  useFinishedStock: boolean
  useSemiFinishedStock: boolean
  useMaterialStock: boolean
  countOpenPOs: boolean
  summary: MaterialRequirementSummaryDto
  breakdownNodes: MaterialRequirementBreakdownNodeDto[]
  items: MaterialRequirementItemDto[]
  createdAt: string
  createdBy: string
  updatedAt: string | null
  updatedBy: string | null
}

export interface ConfirmMaterialRequirementResponse {
  requiresReconfirmation: boolean
  reconfirmationReason: string | null
  requirement: MaterialRequirementResponse | null
  updatedCalculation: CalculateMaterialRequirementResponse | null
}

export interface MaterialRequirementQueryParams {
  page?: number
  pageSize?: number
  search?: string
  status?: string
}

export function getMaterialRequirementStatusVariant(
  status: MaterialRequirementStatus | string
): "warning" | "success" | "danger" | "default" {
  switch (status) {
    case "Draft":
      return "warning"
    case "Confirmed":
      return "success"
    case "Cancelled":
      return "danger"
    default:
      return "default"
  }
}
