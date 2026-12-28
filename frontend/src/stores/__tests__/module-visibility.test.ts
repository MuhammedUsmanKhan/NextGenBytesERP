import { beforeEach, describe, expect, it, jest } from "@jest/globals"
import api from "@/api/axios"
import { FAIL_CLOSED_MODULES, useModuleStore, type ActiveModules } from "@/stores/module.store"
import { getVisibleDefinitionTabs } from "@/types/definition.types"

jest.mock("@/api/axios", () => ({
  __esModule: true,
  default: {
    get: jest.fn(),
  },
}))

const mockedGet = api.get as jest.MockedFunction<typeof api.get>

function setModulesForTest(overrides: Partial<ActiveModules>, loaded = true) {
  useModuleStore.setState({
    modules: { ...FAIL_CLOSED_MODULES, ...overrides },
    isLoaded: loaded,
    isLoading: false,
    error: null,
  })
}

describe("useModuleStore & Definitions visibility matrix", () => {
  beforeEach(() => {
    jest.clearAllMocks()
    useModuleStore.getState().resetModules()
  })

  it("stays fail-closed before /api/v1/system/modules finishes loading", () => {
    const state = useModuleStore.getState()
    expect(state.isLoaded).toBe(false)
    expect(state.isModuleEnabled("payroll")).toBe(false)
    expect(state.isModuleEnabled("inventory")).toBe(false)
    expect(state.isModuleEnabled("definitions")).toBe(false)
    expect(state.isModuleEnabled("production")).toBe(false)
  })

  it("populates ActiveModules and sets isLoaded=true on success", async () => {
    mockedGet.mockResolvedValueOnce({
      data: {
        success: true,
        data: {
          ...FAIL_CLOSED_MODULES,
          payroll: true,
          definitions: true,
          inventory: true,
        },
      },
    })

    await useModuleStore.getState().fetchModules()

    const state = useModuleStore.getState()
    expect(state.isLoaded).toBe(true)
    expect(state.error).toBeNull()
    expect(state.isModuleEnabled("payroll")).toBe(true)
    expect(state.isModuleEnabled("inventory")).toBe(true)
    expect(state.isModuleEnabled("purchases")).toBe(false)
  })

  it("fails closed with error state when /api/v1/system/modules request fails", async () => {
    mockedGet.mockRejectedValueOnce(new Error("Network error"))

    await useModuleStore.getState().fetchModules()

    const state = useModuleStore.getState()
    expect(state.isLoaded).toBe(false)
    expect(state.error).toBe("Unable to load enabled modules.")
    expect(state.isModuleEnabled("payroll")).toBe(false)
    expect(state.isModuleEnabled("definitions")).toBe(false)
  })

  it("shows only Department when Payroll is enabled without Inventory/Sales/Purchases", () => {
    setModulesForTest({ payroll: true, definitions: true })
    const tabs = getVisibleDefinitionTabs(useModuleStore.getState().isModuleEnabled)
    expect(tabs.map((t) => t.key)).toEqual(["departments"])
  })

  it("shows all tabs including Department when Inventory is enabled (even with Payroll off)", () => {
    setModulesForTest({ definitions: true, inventory: true, payroll: false })
    const tabs = getVisibleDefinitionTabs(useModuleStore.getState().isModuleEnabled)
    expect(tabs.map((t) => t.key)).toEqual([
      "main-categories",
      "sub-categories",
      "brands",
      "warehouses",
      "product-groups",
      "transporters",
      "product-types",
      "units",
      "vendors",
      "customers",
      "departments",
    ])
  })

  it("shows Vendors for Purchases-only and Customers for SalesOrders-only", () => {
    setModulesForTest({ definitions: true, purchases: true })
    expect(getVisibleDefinitionTabs(useModuleStore.getState().isModuleEnabled).map((t) => t.key)).toEqual([
      "vendors",
    ])

    setModulesForTest({ definitions: true, salesOrders: true })
    expect(getVisibleDefinitionTabs(useModuleStore.getState().isModuleEnabled).map((t) => t.key)).toEqual([
      "customers",
    ])
  })

  it("returns no definition tabs when modules are loaded as all disabled", () => {
    setModulesForTest({})
    expect(getVisibleDefinitionTabs(useModuleStore.getState().isModuleEnabled)).toEqual([])
  })
})
