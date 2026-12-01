import { useEffect, useMemo, useState } from "react"
import type { DefinitionTab } from "@/types/definition.types"
import { getVisibleDefinitionTabs } from "@/types/definition.types"
import { useModuleStore } from "@/stores/module.store"
import { ModuleStatusFallback } from "@/components/shared/ModuleStatusFallback"
import MainCategoriesTab from "@/features/definitions/components/MainCategoriesTab"
import SubCategoriesTab from "@/features/definitions/components/SubCategoriesTab"
import BrandsTab from "@/features/definitions/components/BrandsTab"
import WarehousesTab from "@/features/definitions/components/WarehousesTab"
import ProductGroupsTab from "@/features/definitions/components/ProductGroupsTab"
import TransportersTab from "@/features/definitions/components/TransportersTab"
import ProductTypesTab from "@/features/definitions/components/ProductTypesTab"
import UnitsTab from "@/features/definitions/components/UnitsTab"
import VendorsTab from "@/features/definitions/components/VendorsTab"
import CustomersTab from "@/features/definitions/components/CustomersTab"
import DepartmentsTab from "@/features/definitions/components/DepartmentsTab"

export default function Definitions() {
  const modules = useModuleStore((s) => s.modules)
  const isLoaded = useModuleStore((s) => s.isLoaded)
  const error = useModuleStore((s) => s.error)
  const fetchModules = useModuleStore((s) => s.fetchModules)
  const isModuleEnabled = useModuleStore((s) => s.isModuleEnabled)

  const visibleTabs = useMemo(
    () => (isLoaded ? getVisibleDefinitionTabs(isModuleEnabled) : []),
    [modules, isLoaded, isModuleEnabled]
  )

  const [activeSubTab, setActiveSubTab] = useState<DefinitionTab>(
    () => visibleTabs[0]?.key ?? "departments"
  )

  useEffect(() => {
    if (visibleTabs.length > 0 && !visibleTabs.some((t) => t.key === activeSubTab)) {
      setActiveSubTab(visibleTabs[0].key)
    }
  }, [visibleTabs, activeSubTab])

  if (error || !isLoaded) {
    return (
      <ModuleStatusFallback
        error={error}
        title="Unable to load module definitions"
        onRetry={() => { void fetchModules() }}
      />
    )
  }

  return (
    <div className="space-y-6 select-none">
      <div className="flex items-center gap-2 text-xs text-slate-500 font-medium">
        <span>Home</span>
        <span>/</span>
        <span className="text-slate-800">Definitions & Setup</span>
      </div>

      <div>
        <h1 className="text-2xl font-bold text-slate-900 font-display">Definitions & Setup</h1>
        <p className="text-sm text-slate-500 mt-1">
          Manage master data for your enabled modules.
        </p>
      </div>

      {visibleTabs.length === 0 ? (
        <div className="bg-white rounded-2xl border border-slate-200/70 p-8 text-center text-sm text-slate-500">
          No master data definitions are available for the currently enabled modules.
        </div>
      ) : (
        <>
          <div className="flex flex-wrap gap-1 bg-slate-100 p-1.5 rounded-xl border border-slate-200/50 w-fit">
            {visibleTabs.map((tab) => (
              <button
                key={tab.key}
                onClick={() => setActiveSubTab(tab.key)}
                className={`px-4 py-2 text-xs font-semibold rounded-lg transition-all cursor-pointer ${
                  activeSubTab === tab.key
                    ? "bg-white text-blue-600 shadow-sm"
                    : "text-slate-600 hover:text-slate-900 hover:bg-white/50"
                }`}
              >
                {tab.label}
              </button>
            ))}
          </div>

          {activeSubTab === "main-categories" && <MainCategoriesTab />}
          {activeSubTab === "sub-categories" && <SubCategoriesTab />}
          {activeSubTab === "brands" && <BrandsTab />}
          {activeSubTab === "warehouses" && <WarehousesTab />}
          {activeSubTab === "product-groups" && <ProductGroupsTab />}
          {activeSubTab === "transporters" && <TransportersTab />}
          {activeSubTab === "product-types" && <ProductTypesTab />}
          {activeSubTab === "units" && <UnitsTab />}
          {activeSubTab === "vendors" && <VendorsTab />}
          {activeSubTab === "customers" && <CustomersTab />}
          {activeSubTab === "departments" && <DepartmentsTab />}
        </>
      )}
    </div>
  )
}
