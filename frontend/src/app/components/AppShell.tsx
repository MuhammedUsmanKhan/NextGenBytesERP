import { useState, Suspense, lazy } from "react"
import { Outlet } from "react-router-dom"
import { SidebarContext } from "@/hooks/useSidebar"
import { useAuthStore } from "@/stores/auth.store"
import { useModuleStore } from "@/stores/module.store"
import { Sidebar } from "./Sidebar"
import { Header } from "./Header"

const LivePunchToast = lazy(() =>
  import("@/features/payroll/components/LivePunchToast").then((m) => ({
    default: m.LivePunchToast,
  }))
)

function RouteLoadingFallback() {
  return (
    <div className="flex min-h-[400px] w-full items-center justify-center">
      <div className="h-6 w-6 animate-spin rounded-full border-2 border-slate-200 border-t-blue-600" />
    </div>
  )
}

export function AppShell() {
  const [collapsed, setCollapsed] = useState(false)
  const isPayrollEnabled = useModuleStore((s) => s.isModuleEnabled("payroll"))
  const canViewPayroll = useAuthStore((s) => s.currentUser?.permissions?.includes("Payroll.View") ?? false)

  return (
    <SidebarContext.Provider value={{ collapsed, setCollapsed }}>
      <div className="flex h-screen overflow-hidden bg-slate-50/75 text-slate-900 dark:bg-[#010417] dark:text-slate-100">
        <Sidebar />
        <div className="relative flex flex-1 flex-col overflow-y-auto overflow-x-hidden">
          <Header />
          <main className="flex-1 p-6 lg:p-8">
            <div className="mx-auto max-w-7xl">
              <Suspense fallback={<RouteLoadingFallback />}>
                <Outlet />
              </Suspense>
            </div>
          </main>
        </div>
        {isPayrollEnabled && canViewPayroll && (
          <Suspense fallback={null}>
            <LivePunchToast />
          </Suspense>
        )}
      </div>
    </SidebarContext.Provider>
  )
}
