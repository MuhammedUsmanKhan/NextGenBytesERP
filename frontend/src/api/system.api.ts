import api from "./axios"
import type { ApiResponse } from "@/types"

export interface CompanyProfileDto {
  name?: string | null
  address?: string | null
  phone?: string | null
  email?: string | null
  ntn?: string | null
  strn?: string | null
  logoUrl?: string | null
}

export async function getCompanyProfile(): Promise<CompanyProfileDto> {
  const response = await api.get<ApiResponse<CompanyProfileDto>>("/api/v1/system/company-profile")
  return response.data.data ?? {}
}
