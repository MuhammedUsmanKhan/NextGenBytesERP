import api from "./axios"
import type { ApiResponse, PagedResponse } from "@/types"
import type {
  DeleteGoodsReceiptRequest,
  DuplicateDcCheckDto,
  EligiblePurchaseOrderDto,
  GoodsReceiptFilters,
  GoodsReceiptListDto,
  GoodsReceiptPrintDto,
  GoodsReceiptResponseDto,
  SaveGoodsReceiptRequest,
} from "@/types/goods-receipt.types"

const BASE = "/api/v1/goods-receipts"

export async function getGoodsReceipts(params?: GoodsReceiptFilters) {
  const response = await api.get<ApiResponse<PagedResponse<GoodsReceiptListDto>>>(BASE, {
    params,
  })
  return response.data.data
}

export async function getGoodsReceiptById(id: string) {
  const response = await api.get<ApiResponse<GoodsReceiptResponseDto>>(`${BASE}/${id}`)
  return response.data.data
}

export async function getGoodsReceiptForPrint(id: string) {
  const response = await api.get<ApiResponse<GoodsReceiptPrintDto>>(`${BASE}/${id}/print`)
  return response.data.data
}

export async function getNextGoodsReceiptNumber() {
  const response = await api.get<ApiResponse<string>>(`${BASE}/next-code`)
  return response.data.data
}

export async function getEligiblePurchaseOrders(
  vendorId?: string | null,
  includePurchaseOrderId?: string | null
) {
  const response = await api.get<ApiResponse<EligiblePurchaseOrderDto[]>>(
    `${BASE}/eligible-purchase-orders`,
    {
      params: {
        vendorId: vendorId || undefined,
        includePurchaseOrderId: includePurchaseOrderId || undefined,
      },
    }
  )
  return response.data.data
}

export async function checkDuplicateDc(
  vendorId: string,
  dcNumber: string,
  excludeGrnId?: string | null
) {
  const response = await api.get<ApiResponse<DuplicateDcCheckDto>>(
    `${BASE}/check-duplicate-dc`,
    {
      params: {
        vendorId,
        dcNumber,
        excludeGrnId: excludeGrnId || undefined,
      },
    }
  )
  return response.data.data
}

export async function createGoodsReceipt(data: SaveGoodsReceiptRequest) {
  const response = await api.post<ApiResponse<GoodsReceiptResponseDto>>(BASE, data)
  return response.data.data
}

export async function updateGoodsReceipt(id: string, data: SaveGoodsReceiptRequest) {
  const response = await api.put<ApiResponse<GoodsReceiptResponseDto>>(`${BASE}/${id}`, data)
  return response.data.data
}

export async function deleteGoodsReceipt(id: string, data?: DeleteGoodsReceiptRequest) {
  await api.delete(`${BASE}/${id}`, { data })
}
