import api from "./axios"
import type { ApiResponse, PagedResponse } from "@/types"
import type {
  ItemRecipeListDto,
  ItemRecipeDto,
  ItemRecipeProductOptionDto,
  CreateItemRecipeRequest,
  UpdateItemRecipeRequest,
  ItemRecipeQueryParams,
} from "@/types/item-recipe.types"

const BASE = "/api/v1/item-recipes"

export async function getItemRecipes(params?: ItemRecipeQueryParams) {
  const response = await api.get<ApiResponse<PagedResponse<ItemRecipeListDto>>>(BASE, { params })
  return response.data.data
}

export async function getItemRecipeById(id: string) {
  const response = await api.get<ApiResponse<ItemRecipeDto>>(`${BASE}/${id}`)
  return response.data.data
}

export async function getNextItemRecipeCode() {
  const response = await api.get<ApiResponse<string>>(`${BASE}/next-code`)
  return response.data.data
}

export async function getEligibleRecipeProducts(search?: string) {
  const response = await api.get<ApiResponse<ItemRecipeProductOptionDto[]>>(`${BASE}/products`, {
    params: search ? { search } : undefined,
  })
  return response.data.data
}

export async function getEligibleRecipeIngredients(parentProductId: string, search?: string) {
  const response = await api.get<ApiResponse<ItemRecipeProductOptionDto[]>>(
    `${BASE}/ingredient-items`,
    {
      params: { parentProductId, ...(search ? { search } : {}) },
    }
  )
  return response.data.data
}

export async function createItemRecipe(data: CreateItemRecipeRequest) {
  const response = await api.post<ApiResponse<ItemRecipeDto>>(BASE, data)
  return response.data.data
}

export async function updateItemRecipe(id: string, data: UpdateItemRecipeRequest) {
  const response = await api.put<ApiResponse<ItemRecipeDto>>(`${BASE}/${id}`, data)
  return response.data.data
}

export async function deleteItemRecipe(id: string) {
  await api.delete(`${BASE}/${id}`)
}
