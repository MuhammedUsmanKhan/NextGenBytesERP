import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { toast } from "sonner"
import * as grnApi from "@/api/goods-receipts.api"
import type {
  DeleteGoodsReceiptRequest,
  GoodsReceiptFilters,
  SaveGoodsReceiptRequest,
} from "@/types/goods-receipt.types"
import { PO_KEYS } from "./usePurchaseOrders"

export const GRN_KEYS = {
  all: ["goods-receipts"] as const,
  list: (filters: GoodsReceiptFilters) => [...GRN_KEYS.all, "list", filters] as const,
  detail: (id: string) => [...GRN_KEYS.all, "detail", id] as const,
  nextCode: () => [...GRN_KEYS.all, "next-code"] as const,
  eligiblePos: (vendorId?: string | null, includePoId?: string | null) =>
    [...GRN_KEYS.all, "eligible-pos", vendorId ?? "all", includePoId ?? "none"] as const,
}

function getApiError(err: unknown, fallback: string) {
  return (
    (err as { response?: { data?: { message?: string } } })?.response?.data?.message || fallback
  )
}

export function useGetGoodsReceipts(filters: GoodsReceiptFilters = {}) {
  return useQuery({
    queryKey: GRN_KEYS.list(filters),
    queryFn: () => grnApi.getGoodsReceipts(filters),
  })
}

export function useGetGoodsReceiptById(id: string | null) {
  return useQuery({
    queryKey: GRN_KEYS.detail(id ?? ""),
    queryFn: () => grnApi.getGoodsReceiptById(id!),
    enabled: !!id,
  })
}

export function useNextGoodsReceiptNumber(enabled: boolean) {
  return useQuery({
    queryKey: GRN_KEYS.nextCode(),
    queryFn: grnApi.getNextGoodsReceiptNumber,
    enabled,
  })
}

export function useEligiblePurchaseOrders(
  vendorId?: string | null,
  includePurchaseOrderId?: string | null,
  enabled = true
) {
  return useQuery({
    queryKey: GRN_KEYS.eligiblePos(vendorId, includePurchaseOrderId),
    queryFn: () => grnApi.getEligiblePurchaseOrders(vendorId, includePurchaseOrderId),
    enabled,
  })
}

export function useCreateGoodsReceipt() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (data: SaveGoodsReceiptRequest) => grnApi.createGoodsReceipt(data),
    onSuccess: (created) => {
      qc.invalidateQueries({ queryKey: GRN_KEYS.all })
      qc.invalidateQueries({ queryKey: PO_KEYS.all })
      qc.invalidateQueries({ queryKey: ["inventory"] })
      qc.invalidateQueries({ queryKey: ["material-requirements"] })
      toast.success(`Goods Receiving Note ${created.receiptNumber} saved`)
      if (created.warnings?.length) {
        created.warnings.forEach((w) => toast.warning(w, { duration: 7000 }))
      }
    },
    onError: (err: unknown) => toast.error(getApiError(err, "Failed to save Goods Receiving Note")),
  })
}

export function useUpdateGoodsReceipt() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: SaveGoodsReceiptRequest }) =>
      grnApi.updateGoodsReceipt(id, data),
    onSuccess: (updated) => {
      qc.invalidateQueries({ queryKey: GRN_KEYS.all })
      qc.invalidateQueries({ queryKey: GRN_KEYS.detail(updated.id) })
      qc.invalidateQueries({ queryKey: PO_KEYS.all })
      qc.invalidateQueries({ queryKey: ["inventory"] })
      qc.invalidateQueries({ queryKey: ["material-requirements"] })
      toast.success(`Goods Receiving Note ${updated.receiptNumber} updated`)
      if (updated.warnings?.length) {
        updated.warnings.forEach((w) => toast.warning(w, { duration: 7000 }))
      }
    },
    onError: (err: unknown) => toast.error(getApiError(err, "Failed to update Goods Receiving Note")),
  })
}

export function useDeleteGoodsReceipt() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data?: DeleteGoodsReceiptRequest }) =>
      grnApi.deleteGoodsReceipt(id, data),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: GRN_KEYS.all })
      qc.invalidateQueries({ queryKey: PO_KEYS.all })
      qc.invalidateQueries({ queryKey: ["inventory"] })
      qc.invalidateQueries({ queryKey: ["material-requirements"] })
      toast.success("Goods Receiving Note deleted and balances reversed")
    },
    onError: (err: unknown) => toast.error(getApiError(err, "Failed to delete Goods Receiving Note")),
  })
}
