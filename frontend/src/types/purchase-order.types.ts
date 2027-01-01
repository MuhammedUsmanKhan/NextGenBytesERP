export type PurchaseOrderStatus =
  | "Draft"
  | "Approved"
  | "PartiallyReceived"
  | "Closed"
  | "Cancelled"

export interface PurchaseOrderListDto {
  id: string
  purchaseOrderNumber: string
  orderDate: string
  expectedDeliveryDate: string | null
  vendorId: string
  vendorCode: string
  vendorName: string
  warehouseId: string
  warehouseName: string
  status: PurchaseOrderStatus
  itemCount: number
  totalAmount: number
  lastUpdated: string
  isShortClosed?: boolean
}

export interface PurchaseOrderItemDto {
  id: string
  productId: string
  productCode: string
  productName: string
  materialRequirementItemId: string | null
  materialRequirementId: string | null
  materialRequirementNumber: string | null
  unitName: string
  unitShortName: string
  decimalPlaces: number
  deliveryDate: string | null
  description: string | null
  pendingOnMrQty: number | null
  orderedQuantity: number
  receivedQuantity: number
  pendingToReceiveQty: number
  claimedQuantity: number
  unitPrice: number
  lineAmount: number
  sortOrder: number
}

export interface GoodsReceiptItemDto {
  id: string
  purchaseOrderItemId: string
  productId: string
  productCode: string
  productName: string
  description: string | null
  lotNumber: string | null
  unitShortName: string
  receivedQuantity: number
}

export interface GoodsReceiptDto {
  id: string
  receiptNumber: string
  receiptDate: string
  remarks: string | null
  createdAt: string
  createdBy: string
  items: GoodsReceiptItemDto[]
}

export interface PurchaseOrderDto {
  id: string
  purchaseOrderNumber: string
  vendorId: string
  vendorCode: string
  vendorName: string
  vendorAddress: string | null
  warehouseId: string
  warehouseName: string
  orderDate: string
  expectedDeliveryDate: string | null
  paymentTerms: string | null
  reference: string | null
  remarks: string | null
  status: PurchaseOrderStatus
  totalAmount: number
  items: PurchaseOrderItemDto[]
  goodsReceipts: GoodsReceiptDto[]
  createdAt: string
  createdBy: string
  updatedAt: string | null
  updatedBy: string | null
  isShortClosed?: boolean
  shortCloseReason?: string | null
  shortClosedAt?: string | null
  shortClosedBy?: string | null
}

export interface BomOptionDto {
  materialRequirementId: string
  requirementNumber: string
  requirementDate: string
  salesOrderNumber: string
  customerName: string
  warehouseId: string
  warehouseName: string
  status: string
  pendingItemCount: number
}

export interface BomItemDto {
  materialRequirementItemId: string
  materialRequirementId: string
  requirementNumber: string
  productId: string
  productCode: string
  productName: string
  defaultDescription: string
  unitName: string
  unitShortName: string
  decimalPlaces: number
  toBuyQty: number
  alreadyOnPoQty: number
  pendingQty: number
  isFullyOrdered: boolean
}

export interface SavePurchaseOrderItemRequest {
  productId: string
  materialRequirementItemId: string | null
  deliveryDate: string | null
  description: string | null
  orderedQuantity: number
  unitPrice: number
}

export interface SavePurchaseOrderRequest {
  vendorId: string
  vendorAddress: string | null
  warehouseId: string
  orderDate: string
  expectedDeliveryDate: string | null
  paymentTerms: string | null
  reference: string | null
  remarks: string | null
  items: SavePurchaseOrderItemRequest[]
}

export interface ReceivePurchaseOrderRequest {
  receiptDate: string
  remarks: string | null
  items: {
    purchaseOrderItemId: string
    receiveQuantity: number
  }[]
}

export interface ShortClosePurchaseOrderRequest {
  reason: string
}

export interface PurchaseOrderFilters {
  page?: number
  pageSize?: number
  search?: string
  status?: string
  vendorId?: string
}

export function getPurchaseOrderStatusVariant(
  status: string
): "default" | "success" | "warning" | "info" | "danger" {
  switch (status) {
    case "Approved":
      return "info"
    case "PartiallyReceived":
      return "warning"
    case "Closed":
      return "success"
    case "Cancelled":
      return "danger"
    default:
      return "default"
  }
}

export function formatPurchaseOrderStatusLabel(status: string): string {
  return status === "PartiallyReceived" ? "Partially Received" : status
}
