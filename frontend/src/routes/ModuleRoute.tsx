import { Navigate, Outlet } from "react-router-dom"
import { useModuleStore, type ActiveModules } from "@/stores/module.store"
import { ModuleStatusFallback } from "@/components/shared/ModuleStatusFallback"

export function ModuleRoute({ module }: { module: keyof ActiveModules }) {
  const isLoaded = useModuleStore((s) => s.isLoaded)
  const error = useModuleStore((s) => s.error)
  const fetchModules = useModuleStore((s) => s.fetchModules)
  const isEnabled = useModuleStore((s) => s.isModuleEnabled(module))

  if (error || !isLoaded) {
    return <ModuleStatusFallback error={error} onRetry={() => { void fetchModules() }} />
  }

  if (!isEnabled) {
    return <Navigate to="/" replace />
  }

  return <Outlet />
}

