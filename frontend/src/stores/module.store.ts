import { create } from "zustand"
import api from "@/api/axios"

export interface ActiveModules {
  payroll: boolean
  definitions: boolean
  inventory: boolean
  salesOrders: boolean
  purchases: boolean
  auditLogs: boolean
  administration: boolean
  production: boolean
}

export const FAIL_CLOSED_MODULES: ActiveModules = {
  payroll: false,
  definitions: false,
  inventory: false,
  salesOrders: false,
  purchases: false,
  auditLogs: false,
  administration: false,
  production: false,
}

interface ModuleState {
  modules: ActiveModules
  isLoaded: boolean
  isLoading: boolean
  error: string | null
  fetchModules: () => Promise<void>
  isModuleEnabled: (name: keyof ActiveModules) => boolean
  resetModules: () => void
}

let inFlightModulesPromise: Promise<void> | null = null

export const useModuleStore = create<ModuleState>((set, get) => ({
  modules: { ...FAIL_CLOSED_MODULES },
  isLoaded: false,
  isLoading: false,
  error: null,
  fetchModules: async () => {
    if (inFlightModulesPromise) {
      return inFlightModulesPromise
    }

    set({ isLoading: true, error: null })

    inFlightModulesPromise = (async () => {
      try {
        const res = await api.get<{ success: boolean; data: ActiveModules }>("/api/v1/system/modules")
        if (res.data?.success && res.data?.data) {
          set({ modules: res.data.data, isLoaded: true, isLoading: false, error: null })
        } else {
          set({
            modules: { ...FAIL_CLOSED_MODULES },
            isLoaded: false,
            isLoading: false,
            error: "Invalid module configuration response.",
          })
        }
      } catch {
        set({
          modules: { ...FAIL_CLOSED_MODULES },
          isLoaded: false,
          isLoading: false,
          error: "Unable to load enabled modules.",
        })
      } finally {
        inFlightModulesPromise = null
      }
    })()

    return inFlightModulesPromise
  },
  isModuleEnabled: (name) => {
    if (!get().isLoaded) return false
    const mods = get().modules
    // Case-insensitive lookup
    const key = Object.keys(mods).find(
      (k) => k.toLowerCase() === name.toLowerCase()
    ) as keyof ActiveModules | undefined
    return key ? mods[key] : false
  },
  resetModules: () => {
    inFlightModulesPromise = null
    set({ modules: { ...FAIL_CLOSED_MODULES }, isLoaded: false, isLoading: false, error: null })
  },
}))

