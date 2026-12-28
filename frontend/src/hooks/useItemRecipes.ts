import { useQuery, useMutation, useQueryClient } from "@tanstack/react-query"
import { toast } from "sonner"
import * as itemRecipesApi from "@/api/item-recipes.api"
import type {
  CreateItemRecipeRequest,
  ItemRecipeQueryParams,
  UpdateItemRecipeRequest,
} from "@/types/item-recipe.types"

function extractErrorMessage(error: unknown, fallback: string): string {
  const err = error as { response?: { data?: { message?: string } }; message?: string }
  return err?.response?.data?.message || err?.message || fallback
}

export function useGetItemRecipes(filters: ItemRecipeQueryParams = {}) {
  return useQuery({
    queryKey: ["item-recipes", "list", filters],
    queryFn: () => itemRecipesApi.getItemRecipes(filters),
  })
}

export function useGetItemRecipeById(id: string | null) {
  return useQuery({
    queryKey: ["item-recipes", "detail", id],
    queryFn: () => itemRecipesApi.getItemRecipeById(id!),
    enabled: !!id,
  })
}

export function useNextItemRecipeCode(enabled = true) {
  return useQuery({
    queryKey: ["item-recipes", "next-code"],
    queryFn: () => itemRecipesApi.getNextItemRecipeCode(),
    enabled,
  })
}

export function useEligibleRecipeProducts(search?: string) {
  return useQuery({
    queryKey: ["item-recipes", "eligible-products", search ?? ""],
    queryFn: () => itemRecipesApi.getEligibleRecipeProducts(search),
  })
}

export function useEligibleRecipeIngredients(parentProductId: string | null, search?: string) {
  return useQuery({
    queryKey: ["item-recipes", "eligible-ingredients", parentProductId, search ?? ""],
    queryFn: () => itemRecipesApi.getEligibleRecipeIngredients(parentProductId!, search),
    enabled: !!parentProductId,
  })
}

export function useCreateItemRecipe() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (data: CreateItemRecipeRequest) => itemRecipesApi.createItemRecipe(data),
    onSuccess: (created) => {
      queryClient.invalidateQueries({ queryKey: ["item-recipes"] })
      toast.success(`Item Recipe ${created.recipeCode} created successfully`)
    },
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, "Failed to create Item Recipe"))
    },
  })
}

export function useUpdateItemRecipe() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: UpdateItemRecipeRequest }) =>
      itemRecipesApi.updateItemRecipe(id, data),
    onSuccess: (updated) => {
      queryClient.invalidateQueries({ queryKey: ["item-recipes"] })
      toast.success(`Item Recipe ${updated.recipeCode} updated successfully`)
    },
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, "Failed to update Item Recipe"))
    },
  })
}

export function useDeleteItemRecipe() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (id: string) => itemRecipesApi.deleteItemRecipe(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ["item-recipes"] })
      toast.success("Item Recipe deleted successfully")
    },
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, "Failed to delete Item Recipe"))
    },
  })
}
