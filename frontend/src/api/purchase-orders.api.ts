import api from "./axios"
import type { ApiResponse, PagedResponse } from "@/types"
import type {
  BomItemDto,
  BomOptionDto,
  PurchaseOrderDto,
  PurchaseOrderFilters,
  PurchaseOrderListDto,
  ReceivePurchaseOrderRequest,
  SavePurchaseOrderRequest,
  ShortClosePurchaseOrderRequest,
} from "@/types/purchase-order.types"

const BASE = "/api/v1/purchase-orders"

export async function getPurchaseOrders(params?: PurchaseOrderFilters) {
  const response = await api.get<ApiResponse<PagedResponse<PurchaseOrderListDto>>>(BASE, {
    params,
  })
  return response.data.data
}

export async function getPurchaseOrderById(id: string) {
  const response = await api.get<ApiResponse<PurchaseOrderDto>>(`${BASE}/${id}`)
  return response.data.data
}

export async function getNextPurchaseOrderNumber() {
  const response = await api.get<ApiResponse<string>>(`${BASE}/next-code`)
  return response.data.data
}

export async function getBomOptions(warehouseId?: string | null) {
  const response = await api.get<ApiResponse<BomOptionDto[]>>(`${BASE}/bom-options`, {
    params: warehouseId ? { warehouseId } : undefined,
  })
  return response.data.data
}

export async function getBomItems(
  materialRequirementId: string,
  excludePurchaseOrderId?: string | null
) {
  const response = await api.get<ApiResponse<BomItemDto[]>>(
    `${BASE}/bom-items/${materialRequirementId}`,
    {
      params: excludePurchaseOrderId ? { excludePurchaseOrderId } : undefined,
    }
  )
  return response.data.data
}

export async function createPurchaseOrderDraft(data: SavePurchaseOrderRequest) {
  const response = await api.post<ApiResponse<PurchaseOrderDto>>(BASE, data)
  return response.data.data
}

export async function updatePurchaseOrderDraft(id: string, data: SavePurchaseOrderRequest) {
  const response = await api.put<ApiResponse<PurchaseOrderDto>>(`${BASE}/${id}`, data)
  return response.data.data
}

export async function approvePurchaseOrder(id: string) {
  const response = await api.post<ApiResponse<PurchaseOrderDto>>(`${BASE}/${id}/approve`)
  return response.data.data
}

export async function receivePurchaseOrder(id: string, data: ReceivePurchaseOrderRequest) {
  const response = await api.post<ApiResponse<PurchaseOrderDto>>(`${BASE}/${id}/receive`, data)
  return response.data.data
}

export async function shortClosePurchaseOrder(id: string, data: ShortClosePurchaseOrderRequest) {
  const response = await api.post<ApiResponse<PurchaseOrderDto>>(`${BASE}/${id}/short-close`, data)
  return response.data.data
}

export async function cancelPurchaseOrder(id: string) {
  const response = await api.post<ApiResponse<PurchaseOrderDto>>(`${BASE}/${id}/cancel`)
  return response.data.data
}

export async function deletePurchaseOrderDraft(id: string) {
  await api.delete(`${BASE}/${id}`)
}
