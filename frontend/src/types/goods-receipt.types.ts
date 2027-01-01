export interface GoodsReceiptUnitTotalDto {
  unitName: string
  unitShortName: string
  decimalPlaces: number
  totalQuantity: number
}

export interface GoodsReceiptListDto {
  id: string
  receiptNumber: string
  receiptDate: string
  purchaseOrderId: string
  purchaseOrderNumber: string
  vendorId: string
  vendorCode: string
  vendorName: string
  dcNumber: string
  warehouseId: string
  warehouseName: string
  status: string
  isInvoiced: boolean
  canModify: boolean
  modifyBlockedReason: string | null
  lineCount: number
  unitTotals: GoodsReceiptUnitTotalDto[]
  lastUpdated: string
}

export interface GoodsReceiptLineResponseDto {
  id: string
  purchaseOrderItemId: string
  productId: string
  productCode: string
  productName: string
  description: string | null
  unitName: string
  unitShortName: string
  decimalPlaces: number
  orderedQuantity: number
  orderBalanceQuantity: number
  receivedQuantity: number
  lotNumber: string | null
  sortOrder: number
}

export interface GoodsReceiptResponseDto {
  id: string
  receiptNumber: string
  receiptDate: string
  purchaseOrderId: string
  purchaseOrderNumber: string
  purchaseOrderDate: string
  purchaseOrderStatus: string
  vendorId: string
  vendorCode: string
  vendorName: string
  vendorAddress: string | null
  warehouseId: string
  warehouseName: string
  dcNumber: string
  vehicleNumber: string | null
  containerNumber: string | null
  sealNumber: string | null
  remarks: string | null
  status: string
  isInvoiced: boolean
  canModify: boolean
  modifyBlockedReason: string | null
  rowVersion: string
  items: GoodsReceiptLineResponseDto[]
  unitTotals: GoodsReceiptUnitTotalDto[]
  hasOverReceiptWarning: boolean
  warnings: string[]
  createdAt: string
  createdBy: string
  updatedAt: string | null
  updatedBy: string | null
}

export interface GoodsReceiptPrintDto {
  id: string
  receiptNumber: string
  receiptDate: string
  purchaseOrderNumber: string
  vendorName: string
  vendorAddress: string | null
  warehouseName: string
  dcNumber: string
  vehicleNumber: string | null
  containerNumber: string | null
  sealNumber: string | null
  remarks: string | null
  status: string
  items: GoodsReceiptLineResponseDto[]
  unitTotals: GoodsReceiptUnitTotalDto[]
  preparedBy: string
  createdAt: string
}

export interface EligiblePurchaseOrderLineDto {
  purchaseOrderItemId: string
  productId: string
  productCode: string
  productName: string
  description: string | null
  unitName: string
  unitShortName: string
  decimalPlaces: number
  orderedQuantity: number
  receivedQuantity: number
  orderBalanceQuantity: number
  sortOrder: number
}

export interface EligiblePurchaseOrderDto {
  id: string
  purchaseOrderNumber: string
  orderDate: string
  vendorId: string
  vendorCode: string
  vendorName: string
  vendorAddress: string | null
  warehouseId: string
  warehouseName: string
  status: string
  rowVersion: string
  items: EligiblePurchaseOrderLineDto[]
}

export interface DuplicateDcCheckDto {
  exists: boolean
  matchingReceiptNumbers: string[]
}

export interface SaveGoodsReceiptLineRequest {
  purchaseOrderItemId: string
  description: string | null
  lotNumber: string | null
  receivedQuantity: number
}

export interface SaveGoodsReceiptRequest {
  receiptDate: string
  purchaseOrderId: string
  vendorId: string
  vendorAddress: string | null
  dcNumber: string
  vehicleNumber: string | null
  containerNumber: string | null
  sealNumber: string | null
  remarks: string | null
  purchaseOrderRowVersion: string | null
  rowVersion: string | null
  items: SaveGoodsReceiptLineRequest[]
}

export interface DeleteGoodsReceiptRequest {
  reason?: string | null
  rowVersion?: string | null
}

export interface GoodsReceiptFilters {
  page?: number
  pageSize?: number
  search?: string
  warehouseId?: string
  dateFrom?: string
  dateTo?: string
}
