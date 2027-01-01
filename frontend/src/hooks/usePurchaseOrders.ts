import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { toast } from "sonner"
import * as poApi from "@/api/purchase-orders.api"
import type {
  PurchaseOrderFilters,
  ReceivePurchaseOrderRequest,
  SavePurchaseOrderRequest,
  ShortClosePurchaseOrderRequest,
} from "@/types/purchase-order.types"

export const PO_KEYS = {
  all: ["purchase-orders"] as const,
  list: (filters: PurchaseOrderFilters) => [...PO_KEYS.all, "list", filters] as const,
  detail: (id: string) => [...PO_KEYS.all, "detail", id] as const,
  nextCode: () => [...PO_KEYS.all, "next-code"] as const,
  bomOptions: (warehouseId?: string | null) =>
    [...PO_KEYS.all, "bom-options", warehouseId ?? "all"] as const,
  bomItems: (mrId: string, excludePoId?: string | null) =>
    [...PO_KEYS.all, "bom-items", mrId, excludePoId ?? "none"] as const,
}

function getApiError(err: unknown, fallback: string) {
  return (
    (err as { response?: { data?: { message?: string } } })?.response?.data?.message || fallback
  )
}

export function useGetPurchaseOrders(filters: PurchaseOrderFilters = {}) {
  return useQuery({
    queryKey: PO_KEYS.list(filters),
    queryFn: () => poApi.getPurchaseOrders(filters),
  })
}

export function useGetPurchaseOrderById(id: string | null) {
  return useQuery({
    queryKey: PO_KEYS.detail(id ?? ""),
    queryFn: () => poApi.getPurchaseOrderById(id!),
    enabled: !!id,
  })
}

export function useNextPurchaseOrderNumber(enabled: boolean) {
  return useQuery({
    queryKey: PO_KEYS.nextCode(),
    queryFn: poApi.getNextPurchaseOrderNumber,
    enabled,
  })
}

export function useGetBomOptions(warehouseId?: string | null, enabled = true) {
  return useQuery({
    queryKey: PO_KEYS.bomOptions(warehouseId),
    queryFn: () => poApi.getBomOptions(warehouseId),
    enabled,
  })
}

export function useGetBomItems(
  materialRequirementId: string | null,
  excludePurchaseOrderId?: string | null,
  enabled = true
) {
  return useQuery({
    queryKey: PO_KEYS.bomItems(materialRequirementId ?? "", excludePurchaseOrderId),
    queryFn: () => poApi.getBomItems(materialRequirementId!, excludePurchaseOrderId),
    enabled: enabled && !!materialRequirementId,
  })
}

export function useCreatePurchaseOrderDraft() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (data: SavePurchaseOrderRequest) => poApi.createPurchaseOrderDraft(data),
    onSuccess: (created) => {
      qc.invalidateQueries({ queryKey: PO_KEYS.all })
      toast.success(`Purchase order ${created.purchaseOrderNumber} saved as Draft`)
    },
    onError: (err: unknown) => toast.error(getApiError(err, "Failed to save purchase order")),
  })
}

export function useUpdatePurchaseOrderDraft() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: SavePurchaseOrderRequest }) =>
      poApi.updatePurchaseOrderDraft(id, data),
    onSuccess: (_, { id }) => {
      qc.invalidateQueries({ queryKey: PO_KEYS.all })
      qc.invalidateQueries({ queryKey: PO_KEYS.detail(id) })
      toast.success("Purchase order draft updated")
    },
    onError: (err: unknown) => toast.error(getApiError(err, "Failed to update purchase order")),
  })
}

export function useApprovePurchaseOrder() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => poApi.approvePurchaseOrder(id),
    onSuccess: (approved) => {
      qc.invalidateQueries({ queryKey: PO_KEYS.all })
      qc.invalidateQueries({ queryKey: PO_KEYS.detail(approved.id) })
      qc.invalidateQueries({ queryKey: ["material-requirements"] })
      toast.success(`Purchase order ${approved.purchaseOrderNumber} approved`)
    },
    onError: (err: unknown) => toast.error(getApiError(err, "Failed to approve purchase order")),
  })
}

export function useReceivePurchaseOrder() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: ReceivePurchaseOrderRequest }) =>
      poApi.receivePurchaseOrder(id, data),
    onSuccess: (updated) => {
      qc.invalidateQueries({ queryKey: PO_KEYS.all })
      qc.invalidateQueries({ queryKey: PO_KEYS.detail(updated.id) })
      qc.invalidateQueries({ queryKey: ["inventory"] })
      qc.invalidateQueries({ queryKey: ["material-requirements"] })
      toast.success(`Goods receipt recorded for ${updated.purchaseOrderNumber}`)
    },
    onError: (err: unknown) => toast.error(getApiError(err, "Failed to record goods receipt")),
  })
}

export function useShortClosePurchaseOrder() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: ShortClosePurchaseOrderRequest }) =>
      poApi.shortClosePurchaseOrder(id, data),
    onSuccess: (closed) => {
      qc.invalidateQueries({ queryKey: PO_KEYS.all })
      qc.invalidateQueries({ queryKey: PO_KEYS.detail(closed.id) })
      qc.invalidateQueries({ queryKey: ["goods-receipts"] })
      qc.invalidateQueries({ queryKey: ["material-requirements"] })
      toast.success(`Purchase order ${closed.purchaseOrderNumber} short-closed`)
    },
    onError: (err: unknown) => toast.error(getApiError(err, "Failed to short-close purchase order")),
  })
}

export function useCancelPurchaseOrder() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => poApi.cancelPurchaseOrder(id),
    onSuccess: (cancelled) => {
      qc.invalidateQueries({ queryKey: PO_KEYS.all })
      qc.invalidateQueries({ queryKey: PO_KEYS.detail(cancelled.id) })
      qc.invalidateQueries({ queryKey: ["material-requirements"] })
      toast.success(`Purchase order ${cancelled.purchaseOrderNumber} cancelled`)
    },
    onError: (err: unknown) => toast.error(getApiError(err, "Failed to cancel purchase order")),
  })
}

export function useDeletePurchaseOrderDraft() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => poApi.deletePurchaseOrderDraft(id),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: PO_KEYS.all })
      toast.success("Purchase order draft deleted")
    },
    onError: (err: unknown) => toast.error(getApiError(err, "Failed to delete draft")),
  })
}
