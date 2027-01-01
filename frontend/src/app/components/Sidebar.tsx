import { useEffect, useState } from "react"
import { NavLink, useLocation } from "react-router-dom"
import { cn } from "@/lib/utils"
import { useSidebar } from "@/hooks/useSidebar"
import { useAuthStore } from "@/stores/auth.store"
import { useModuleStore, type ActiveModules } from "@/stores/module.store"
import { getVisibleDefinitionTabs } from "@/types/definition.types"
import {
  LayoutDashboard,
  ShoppingBag,
  Briefcase,
  Sliders,
  BarChart3,
  Settings,
  Users,
  ChevronLeft,
  ChevronRight,
  Shield,
  Package,
  Warehouse,
  ClipboardList,
  Layers,
  ArrowLeftRight,
  History,
  ChevronDown,
  Banknote,
  CalendarCheck,
  CreditCard,
  Calculator,
  ListOrdered,
  FilePlus2,
  Factory,
  ScrollText,
  PackageCheck,
} from "lucide-react"

interface NavItem {
  name: string
  icon: React.ComponentType<{ className?: string }>
  path?: string
  module?: keyof ActiveModules
  permission?: string
  children?: {
    name: string
    path: string
    icon?: React.ComponentType<{ className?: string }>
    module?: keyof ActiveModules
    permission?: string
  }[]
}

const navigation: NavItem[] = [
  { name: "Dashboard", icon: LayoutDashboard, path: "/" },
  {
    name: "Payroll",
    icon: Banknote,
    module: "payroll",
    permission: "Payroll.View",
    children: [
      { name: "Employees", icon: Users, path: "/payroll/employees", permission: "Payroll.View" },
      { name: "Attendance", icon: CalendarCheck, path: "/payroll/attendance", permission: "Payroll.View" },
      { name: "Advances & Loans", icon: CreditCard, path: "/payroll/loans", permission: "Payroll.View" },
      { name: "Payroll Runs", icon: Calculator, path: "/payroll/runs", permission: "Payroll.View" },
      { name: "Reports & Denominations", icon: BarChart3, path: "/payroll/reports", permission: "Payroll.View" },
    ],
  },
  {
    name: "Sales",
    icon: ShoppingBag,
    module: "salesOrders",
    permission: "Orders.View",
    children: [
      { name: "Order List", icon: ListOrdered, path: "/sales", permission: "Orders.View" },
      { name: "Create Sales Order", icon: FilePlus2, path: "/sales/sales-orders/new", permission: "Orders.View" },
    ],
  },
  {
    name: "Purchasing",
    icon: Briefcase,
    module: "purchases",
    children: [
      { name: "Purchase Orders", icon: Briefcase, path: "/purchases", permission: "Purchases.View" },
      { name: "Goods Receiving Notes", icon: PackageCheck, path: "/purchases/grns", permission: "GoodsReceipts.View" },
    ],
  },
  { name: "Definitions", icon: Sliders, path: "/definitions", module: "definitions", permission: "Definitions.View" },
  { name: "Products", icon: Package, path: "/products", module: "inventory", permission: "Products.View" },
  {
    name: "Inventory",
    icon: Warehouse,
    module: "inventory",
    permission: "Inventory.View",
    children: [
      { name: "Opening Stock", icon: ClipboardList, path: "/inventory/opening-stock", permission: "Inventory.View" },
      { name: "Stock Summary", icon: Layers, path: "/inventory/stock", permission: "Inventory.View" },
      { name: "Transactions", icon: ArrowLeftRight, path: "/inventory/transactions", permission: "Inventory.View" },
    ],
  },
  {
    name: "Production",
    icon: Factory,
    module: "production",
    permission: "Production.View",
    children: [
      { name: "Item Recipes", icon: ScrollText, path: "/production/item-recipes", permission: "Production.View" },
      { name: "Bill Of Material", icon: ClipboardList, path: "/production/material-requirements", permission: "Production.View" },
    ],
  },
  { name: "Reports", icon: BarChart3, path: "/reports" },
  {
    name: "Administration",
    icon: Shield,
    children: [
      { name: "Users", icon: Users, path: "/users", module: "administration", permission: "Users.View" },
      { name: "Roles", icon: Shield, path: "/roles", module: "administration", permission: "Roles.Manage" },
      { name: "Audit Logs", icon: History, path: "/audit-logs", module: "auditLogs", permission: "AuditLogs.View" },
    ],
  },
  { name: "Settings", icon: Settings, path: "/settings" },
]

export function Sidebar() {
  const { collapsed, setCollapsed } = useSidebar()
  const { pathname } = useLocation()
  const { isLoaded, isLoading, error, isModuleEnabled, fetchModules } = useModuleStore()
  const userPermissions = useAuthStore((s) => s.currentUser?.permissions ?? [])
  const hasPerm = (perm?: string) => !perm || userPermissions.includes(perm)

  useEffect(() => {
    if (!isLoaded && !isLoading && !error) {
      void fetchModules()
    }
  }, [isLoaded, isLoading, error, fetchModules])

  const hasVisibleDefinitions = getVisibleDefinitionTabs(isModuleEnabled).length > 0
  const canAccessItemModule = (mod?: keyof ActiveModules, path?: string) => {
    if (!mod) return true
    if (!isModuleEnabled(mod)) return false
    if (path === "/definitions") return hasVisibleDefinitions
    return true
  }

  const visibleNavigation = navigation
    .filter((item) => canAccessItemModule(item.module, item.path) && hasPerm(item.permission))
    .map((item) =>
      item.children
        ? {
            ...item,
            children: item.children.filter(
              (child) => canAccessItemModule(child.module, child.path) && hasPerm(child.permission)
            ),
          }
        : item
    )
    .filter((item) => !item.children || item.children.length > 0)

  const defaultExpanded = visibleNavigation
    .filter((item) => item.children && item.children.length > 0)
    .filter((item) => item.children?.some((child) => pathname.startsWith(child.path)))
    .map((item) => item.name)

  const [expandedGroups, setExpandedGroups] = useState<string[]>(defaultExpanded)

  useEffect(() => {
    const names = visibleNavigation
      .filter((item) => item.children && item.children.length > 0)
      .filter((item) => item.children?.some((child) => pathname.startsWith(child.path)))
      .map((item) => item.name)
    if (names.length > 0) {
      setExpandedGroups((prev) => {
        const missing = names.filter((n) => !prev.includes(n))
        return missing.length > 0 ? [...prev, ...missing] : prev
      })
    }
  }, [pathname])

  const toggleGroup = (name: string) => {
    setExpandedGroups((prev) =>
      prev.includes(name) ? prev.filter((n) => n !== name) : [...prev, name]
    )
  }

  const isGroupActive = (children: readonly { path: string }[]) =>
    children.some((child) => pathname.startsWith(child.path))

  return (
    <aside
      className={cn(
        "flex flex-col border-r border-slate-100 bg-white dark:border-[#16224a] dark:bg-[#040920] flex-shrink-0 relative select-none transition-[width] duration-200 ease-in-out",
        collapsed ? "w-[76px]" : "w-[260px]"
      )}
    >
      <div className="flex h-20 items-center justify-center border-b border-slate-100 dark:border-[#16224a] px-3 overflow-hidden bg-[#010417]">
        {collapsed ? (
          <div className="mx-auto flex h-11 w-11 shrink-0 items-center justify-center rounded-lg border border-[#1E2D5C] bg-[#010417] shadow-sm">
            <span className="font-mono text-lg font-extrabold tracking-tighter text-white">
              [<span className="text-[#0FA0F1]">N</span>]
            </span>
          </div>
        ) : (
          <div className="flex items-center justify-center w-full py-1.5">
            <img
              src="/nextgenbytes-logo.jpg"
              alt="NextGenBytes — Powering Your Digital Future"
              className="h-16 w-auto max-w-full object-contain"
            />
          </div>
        )}
      </div>

      <nav className="flex-1 space-y-1 px-3 py-4 overflow-y-auto">
        {visibleNavigation.map((item) => {
          if (!item.children || item.children.length === 0) {
            return (
              <NavLink
                key={item.name}
                to={item.path ?? "/"}
                className={({ isActive }) =>
                  cn(
                    "group flex items-center gap-3 rounded-lg px-3 py-2.5 text-sm font-medium transition-all",
                    isActive
                      ? "bg-blue-50 text-blue-600"
                      : "text-slate-600 hover:bg-slate-50 hover:text-slate-900",
                    collapsed && "justify-center px-2"
                  )
                }
                title={collapsed ? item.name : undefined}
              >
                {({ isActive }: { isActive: boolean }) => (
                  <>
                    <item.icon
                      className={cn(
                        "h-5 w-5 shrink-0 transition-transform",
                        isActive ? "text-blue-600" : "text-slate-400 group-hover:text-slate-600",
                        collapsed ? "mx-auto" : ""
                      )}
                    />
                    {!collapsed && (
                      <span className="truncate">
                        {item.name}
                      </span>
                    )}
                  </>
                )}
              </NavLink>
            )
          }

          const active = item.children ? isGroupActive(item.children) : false
          const expanded = expandedGroups.includes(item.name)

          return (
            <div key={item.name}>
              <button
                type="button"
                onClick={() => toggleGroup(item.name)}
                title={collapsed ? item.name : undefined}
                className={cn(
                  "group flex w-full items-center gap-3 rounded-lg px-3 py-2.5 text-sm font-medium transition-all cursor-pointer",
                  active
                    ? "bg-blue-50 text-blue-600"
                    : "text-slate-600 hover:bg-slate-50 hover:text-slate-900",
                  collapsed && "justify-center px-2"
                )}
              >
                <item.icon
                  className={cn(
                    "h-5 w-5 shrink-0 transition-transform",
                    active ? "text-blue-600" : "text-slate-400 group-hover:text-slate-600",
                    collapsed ? "mx-auto" : ""
                  )}
                />
                {!collapsed && (
                  <>
                    <span className="flex-1 text-left truncate">
                      {item.name}
                    </span>
                    <ChevronDown
                      className={cn(
                        "h-4 w-4 text-slate-400 transition-transform",
                        expanded && "rotate-180"
                      )}
                    />
                  </>
                )}
              </button>

              {expanded && !collapsed && (
                <div className="overflow-hidden transition-all duration-150">
                  <div className="ml-2 mt-1 space-y-1 border-l border-slate-100 pl-3">
                    {item.children.map((child) => (
                      <NavLink
                        key={child.path}
                        to={child.path}
                        end
                        className={({ isActive }) =>
                          cn(
                            "flex items-center gap-3 rounded-lg px-3 py-2 text-xs font-medium transition-all",
                            isActive
                              ? "bg-blue-50 text-blue-600"
                              : "text-slate-500 hover:bg-slate-50 hover:text-slate-900"
                          )
                        }
                      >
                        {({ isActive }: { isActive: boolean }) => (
                          <>
                            {child.icon ? (
                              <child.icon className={cn("h-4 w-4 shrink-0", isActive ? "text-blue-600" : "text-slate-400")} />
                            ) : (
                              <span className={cn("w-1.5 h-1.5 rounded-full shrink-0", isActive ? "bg-blue-600" : "bg-slate-300")} />
                            )}
                            <span className="truncate">{child.name}</span>
                          </>
                        )}
                      </NavLink>
                    ))}
                  </div>
                </div>
              )}
            </div>
          )
        })}
      </nav>

      <div className="border-t border-slate-100 p-3">
        <button
          type="button"
          onClick={() => setCollapsed(!collapsed)}
          className="flex w-full items-center justify-center gap-2 rounded-lg px-3 py-2.5 text-sm font-medium text-slate-500 hover:bg-slate-50 hover:text-slate-900 transition-colors cursor-pointer"
        >
          {collapsed ? (
            <ChevronRight className="h-5 w-5" />
          ) : (
            <>
              <ChevronLeft className="h-5 w-5" />
              <span>Collapse</span>
            </>
          )}
        </button>
      </div>
    </aside>
  )
}
