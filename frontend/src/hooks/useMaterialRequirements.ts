import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { toast } from "sonner"
import * as materialRequirementsApi from "@/api/material-requirements.api"
import type {
  CalculateMaterialRequirementRequest,
  MaterialRequirementQueryParams,
  SaveMaterialRequirementRequest,
} from "@/types/material-requirement.types"

function extractErrorMessage(error: unknown, fallback: string): string {
  const err = error as { response?: { data?: { message?: string } }; message?: string }
  return err?.response?.data?.message || err?.message || fallback
}

export function useGetMaterialRequirements(filters: MaterialRequirementQueryParams = {}) {
  return useQuery({
    queryKey: ["material-requirements", "list", filters],
    queryFn: () => materialRequirementsApi.getMaterialRequirements(filters),
  })
}

export function useGetMaterialRequirementById(id: string | null) {
  return useQuery({
    queryKey: ["material-requirements", "detail", id],
    queryFn: () => materialRequirementsApi.getMaterialRequirementById(id!),
    enabled: !!id,
  })
}

export function useNextMaterialRequirementCode(enabled = true) {
  return useQuery({
    queryKey: ["material-requirements", "next-code"],
    queryFn: () => materialRequirementsApi.getNextMaterialRequirementCode(),
    enabled,
    staleTime: 0,
  })
}

export function useCalculateMaterialRequirement() {
  return useMutation({
    mutationFn: (data: CalculateMaterialRequirementRequest) =>
      materialRequirementsApi.calculateMaterialRequirement(data),
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, "Failed to calculate material requirements"))
    },
  })
}

export function useCreateMaterialRequirementDraft() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (data: SaveMaterialRequirementRequest) =>
      materialRequirementsApi.createMaterialRequirementDraft(data),
    onSuccess: (created) => {
      queryClient.invalidateQueries({ queryKey: ["material-requirements"] })
      toast.success(`Material Requirement ${created.requirementNumber} saved as draft`)
    },
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, "Failed to save Material Requirement draft"))
    },
  })
}

export function useUpdateMaterialRequirementDraft() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: SaveMaterialRequirementRequest }) =>
      materialRequirementsApi.updateMaterialRequirementDraft(id, data),
    onSuccess: (updated) => {
      queryClient.invalidateQueries({ queryKey: ["material-requirements"] })
      toast.success(`Material Requirement ${updated.requirementNumber} updated`)
    },
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, "Failed to update Material Requirement draft"))
    },
  })
}

export function useConfirmMaterialRequirement() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (id: string) => materialRequirementsApi.confirmMaterialRequirement(id),
    onSuccess: (res) => {
      queryClient.invalidateQueries({ queryKey: ["material-requirements"] })
      if (!res.requiresReconfirmation && res.requirement) {
        queryClient.invalidateQueries({ queryKey: ["inventory"] })
        toast.success(
          `Material Requirement ${res.requirement.requirementNumber} confirmed and stock reserved`
        )
      }
    },
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, "Failed to confirm Material Requirement"))
    },
  })
}

export function useCancelMaterialRequirement() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (id: string) => materialRequirementsApi.cancelMaterialRequirement(id),
    onSuccess: (cancelled) => {
      queryClient.invalidateQueries({ queryKey: ["material-requirements"] })
      queryClient.invalidateQueries({ queryKey: ["inventory"] })
      toast.success(
        `Material Requirement ${cancelled.requirementNumber} cancelled and reservations released`
      )
    },
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, "Failed to cancel Material Requirement"))
    },
  })
}

export function useDeleteMaterialRequirementDraft() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (id: string) => materialRequirementsApi.deleteMaterialRequirementDraft(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ["material-requirements"] })
      toast.success("Material Requirement draft deleted")
    },
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, "Failed to delete Material Requirement draft"))
    },
  })
}
