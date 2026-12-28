import api from "./axios"
import type { ApiResponse, PagedResponse } from "@/types"
import type {
  CalculateMaterialRequirementRequest,
  CalculateMaterialRequirementResponse,
  ConfirmMaterialRequirementResponse,
  MaterialRequirementListDto,
  MaterialRequirementQueryParams,
  MaterialRequirementResponse,
  SaveMaterialRequirementRequest,
} from "@/types/material-requirement.types"

const BASE = "/api/v1/production/material-requirements"

export async function getMaterialRequirements(params?: MaterialRequirementQueryParams) {
  const response = await api.get<ApiResponse<PagedResponse<MaterialRequirementListDto>>>(BASE, {
    params,
  })
  return response.data.data
}

export async function getMaterialRequirementById(id: string) {
  const response = await api.get<ApiResponse<MaterialRequirementResponse>>(`${BASE}/${id}`)
  return response.data.data
}

export async function getNextMaterialRequirementCode() {
  const response = await api.get<ApiResponse<string>>(`${BASE}/next-code`)
  return response.data.data
}

export async function calculateMaterialRequirement(data: CalculateMaterialRequirementRequest) {
  const response = await api.post<ApiResponse<CalculateMaterialRequirementResponse>>(
    `${BASE}/calculate`,
    data
  )
  return response.data.data
}

export async function createMaterialRequirementDraft(data: SaveMaterialRequirementRequest) {
  const response = await api.post<ApiResponse<MaterialRequirementResponse>>(BASE, data)
  return response.data.data
}

export async function updateMaterialRequirementDraft(
  id: string,
  data: SaveMaterialRequirementRequest
) {
  const response = await api.put<ApiResponse<MaterialRequirementResponse>>(`${BASE}/${id}`, data)
  return response.data.data
}

export async function confirmMaterialRequirement(id: string) {
  const response = await api.post<ApiResponse<ConfirmMaterialRequirementResponse>>(
    `${BASE}/${id}/confirm`
  )
  return response.data.data
}

export async function cancelMaterialRequirement(id: string) {
  const response = await api.post<ApiResponse<MaterialRequirementResponse>>(
    `${BASE}/${id}/cancel`
  )
  return response.data.data
}

export async function deleteMaterialRequirementDraft(id: string) {
  await api.delete(`${BASE}/${id}`)
}
