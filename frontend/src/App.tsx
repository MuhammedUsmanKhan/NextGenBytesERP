import { lazy } from "react"
import { BrowserRouter, Routes, Route, Navigate } from "react-router-dom"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query"
import { Toaster } from "sonner"
import { ErrorBoundary } from "@/app/components/ErrorBoundary"
import { AppShell } from "@/app/components/AppShell"
import Login from "@/app/routes/Login"
import { AuthInit } from "@/app/components/AuthInit"
import { ProtectedRoute, GuestRoute } from "@/routes/ProtectedRoute"
import { ModuleRoute } from "@/routes/ModuleRoute"
import { PermissionRoute } from "@/routes/PermissionRoute"

// Route-level code-splitting (Lazy loading heavy feature chunks)
const Dashboard = lazy(() => import("@/app/routes/Dashboard"))
const Definitions = lazy(() => import("@/app/routes/Definitions"))
const Products = lazy(() => import("@/app/routes/Products"))
const InventoryOpeningStock = lazy(() => import("@/app/routes/InventoryOpeningStock"))
const InventoryPage = lazy(() => import("@/app/routes/InventoryPage"))
const InventoryTransactions = lazy(() => import("@/app/routes/InventoryTransactions"))
const AuditLogs = lazy(() => import("@/app/routes/AuditLogs"))
const Users = lazy(() => import("@/app/routes/Users"))
const Roles = lazy(() => import("@/app/routes/Roles"))
const Sales = lazy(() => import("@/app/routes/Sales"))
const SalesOrderForm = lazy(() => import("@/app/routes/SalesOrderForm"))
const SalesOrderView = lazy(() => import("@/app/routes/SalesOrderView"))
const PurchaseOrdersListPage = lazy(() => import("@/features/purchases/components/PurchaseOrdersListPage"))
const PurchaseOrderFormPage = lazy(() => import("@/features/purchases/components/PurchaseOrderFormPage"))
const GoodsReceiptsListPage = lazy(() => import("@/features/purchases/components/GoodsReceiptsListPage"))
const GoodsReceiptFormPage = lazy(() => import("@/features/purchases/components/GoodsReceiptFormPage"))
const Reports = lazy(() => import("@/app/routes/Reports"))
const Settings = lazy(() => import("@/app/routes/Settings"))

// Production module chunks
const ItemRecipesListPage = lazy(() => import("@/features/production/components/ItemRecipesListPage"))
const ItemRecipeFormPage = lazy(() => import("@/features/production/components/ItemRecipeFormPage"))
const ItemRecipeViewPage = lazy(() => import("@/features/production/components/ItemRecipeViewPage"))
const MaterialRequirementsListPage = lazy(() => import("@/features/production/components/MaterialRequirementsListPage"))
const MaterialRequirementFormPage = lazy(() => import("@/features/production/components/MaterialRequirementFormPage"))

// Payroll module chunks
const EmployeeListPage = lazy(() => import("@/features/payroll/components/EmployeeListPage"))
const AttendancePage = lazy(() => import("@/features/payroll/components/AttendancePage"))
const LoansPage = lazy(() => import("@/features/payroll/components/LoansPage"))
const PayrollRunsPage = lazy(() => import("@/features/payroll/components/PayrollRunsPage"))
const PayrollReportsPage = lazy(() => import("@/features/payroll/components/PayrollReportsPage"))

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 1000 * 60 * 5,
      retry: 1,
      refetchOnWindowFocus: false,
    },
  },
})

export default function App() {
  return (
    <ErrorBoundary>
      <QueryClientProvider client={queryClient}>
        <AuthInit>
          <BrowserRouter>
            <Routes>
              <Route
                path="/login"
                element={
                  <GuestRoute>
                    <Login />
                  </GuestRoute>
                }
              />
              <Route element={<ProtectedRoute />}>
                <Route element={<AppShell />}>
                  <Route index element={<Dashboard />} />

                  {/* Payroll Module */}
                  <Route element={<ModuleRoute module="payroll" />}>
                    <Route element={<PermissionRoute permission="Payroll.View" />}>
                      <Route path="payroll" element={<Navigate to="/payroll/employees" replace />} />
                      <Route path="payroll/employees" element={<EmployeeListPage />} />
                      <Route path="payroll/attendance" element={<AttendancePage />} />
                      <Route path="payroll/loans" element={<LoansPage />} />
                      <Route path="payroll/runs" element={<PayrollRunsPage />} />
                      <Route path="payroll/reports" element={<PayrollReportsPage />} />
                    </Route>
                  </Route>

                  {/* Definitions Module */}
                  <Route element={<ModuleRoute module="definitions" />}>
                    <Route element={<PermissionRoute permission="Definitions.View" />}>
                      <Route path="definitions" element={<Definitions />} />
                    </Route>
                  </Route>

                  {/* Inventory & Products Module */}
                  <Route element={<ModuleRoute module="inventory" />}>
                    <Route element={<PermissionRoute permission="Products.View" />}>
                      <Route path="products" element={<Products />} />
                    </Route>
                    <Route element={<PermissionRoute permission="Inventory.View" />}>
                      <Route path="inventory/opening-stock" element={<InventoryOpeningStock />} />
                      <Route path="inventory/stock" element={<InventoryPage />} />
                      <Route path="inventory/transactions" element={<InventoryTransactions />} />
                    </Route>
                  </Route>

                  {/* Sales Orders Module */}
                  <Route element={<ModuleRoute module="salesOrders" />}>
                    <Route element={<PermissionRoute permission="Orders.View" />}>
                      <Route path="sales" element={<Sales />} />
                      <Route path="sales/sales-orders/new" element={<SalesOrderForm />} />
                      <Route path="sales/sales-orders/:id/edit" element={<SalesOrderForm />} />
                      <Route path="sales/sales-orders/:id" element={<SalesOrderView />} />
                    </Route>
                  </Route>

                  {/* Purchases Module */}
                  <Route element={<ModuleRoute module="purchases" />}>
                    <Route element={<PermissionRoute permission="Purchases.View" />}>
                      <Route path="purchases" element={<PurchaseOrdersListPage />} />
                      <Route path="purchases/:id" element={<PurchaseOrderFormPage />} />
                    </Route>
                    <Route element={<PermissionRoute permission="Purchases.Manage" />}>
                      <Route path="purchases/new" element={<PurchaseOrderFormPage />} />
                      <Route path="purchases/:id/edit" element={<PurchaseOrderFormPage />} />
                    </Route>
                    <Route element={<PermissionRoute permission="GoodsReceipts.View" />}>
                      <Route path="purchases/grns" element={<GoodsReceiptsListPage />} />
                      <Route path="purchases/grns/:id" element={<GoodsReceiptFormPage />} />
                    </Route>
                    <Route element={<PermissionRoute permission="GoodsReceipts.Create" />}>
                      <Route path="purchases/grns/new" element={<GoodsReceiptFormPage />} />
                    </Route>
                    <Route element={<PermissionRoute permission="GoodsReceipts.Edit" />}>
                      <Route path="purchases/grns/:id/edit" element={<GoodsReceiptFormPage />} />
                    </Route>
                  </Route>

                  {/* Production Module */}
                  <Route element={<ModuleRoute module="production" />}>
                    <Route element={<PermissionRoute permission="Production.View" />}>
                      <Route path="production/item-recipes" element={<ItemRecipesListPage />} />
                      <Route path="production/item-recipes/:id" element={<ItemRecipeViewPage />} />
                      <Route path="production/material-requirements" element={<MaterialRequirementsListPage />} />
                      <Route path="production/material-requirements/:id" element={<MaterialRequirementFormPage />} />
                    </Route>
                    <Route element={<PermissionRoute permission="Production.Manage" />}>
                      <Route path="production/item-recipes/new" element={<ItemRecipeFormPage />} />
                      <Route path="production/item-recipes/:id/edit" element={<ItemRecipeFormPage />} />
                      <Route path="production/material-requirements/new" element={<MaterialRequirementFormPage />} />
                      <Route path="production/material-requirements/:id/edit" element={<MaterialRequirementFormPage />} />
                    </Route>
                  </Route>

                  {/* Administration & Audit Logs */}
                  <Route element={<ModuleRoute module="administration" />}>
                    <Route element={<PermissionRoute permission="Users.View" />}>
                      <Route path="users" element={<Users />} />
                    </Route>
                    <Route element={<PermissionRoute permission="Roles.Manage" />}>
                      <Route path="roles" element={<Roles />} />
                    </Route>
                  </Route>
                  <Route element={<ModuleRoute module="auditLogs" />}>
                    <Route element={<PermissionRoute permission="AuditLogs.View" />}>
                      <Route path="audit-logs" element={<AuditLogs />} />
                    </Route>
                  </Route>

                  {/* Common / Ungated */}
                  <Route path="reports" element={<Reports />} />
                  <Route path="settings" element={<Settings />} />
                </Route>
              </Route>
            </Routes>
            <Toaster richColors position="top-right" />
          </BrowserRouter>
        </AuthInit>
      </QueryClientProvider>
    </ErrorBoundary>
  )
}
