import { useEffect, useMemo, useRef, useState } from "react"
import { useLocation, useNavigate, useParams } from "react-router-dom"
import {
  AlertTriangle,
  ArrowLeft,
  Calculator,
  Check,
  CheckCircle2,
  ChevronDown,
  ChevronRight,
  Edit2,
  Info,
  Layers,
  Loader2,
  PackageCheck,
  Save,
  Search,
  ShoppingCart,
  XCircle,
} from "lucide-react"
import { toast } from "sonner"
import {
  useCalculateMaterialRequirement,
  useCancelMaterialRequirement,
  useConfirmMaterialRequirement,
  useCreateMaterialRequirementDraft,
  useGetMaterialRequirementById,
  useNextMaterialRequirementCode,
  useUpdateMaterialRequirementDraft,
} from "@/hooks/useMaterialRequirements"
import { useGetSalesOrders } from "@/hooks/useSalesOrders"
import { useDefinitionList } from "@/hooks/useDefinitions"
import { useAuthStore } from "@/stores/auth.store"
import { Badge } from "@/components/ui/badge"
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card"
import { formatDecimalQuantity } from "@/lib/number-format"
import {
  getMaterialRequirementStatusVariant,
  type CalculateMaterialRequirementResponse,
  type MaterialRequirementBreakdownNodeDto,
  type MaterialRequirementItemDto,
  type MaterialRequirementSummaryDto,
} from "@/types/material-requirement.types"
import type { SalesOrderListDto } from "@/types/sales-order.types"

interface BreakdownTreeNode extends MaterialRequirementBreakdownNodeDto {
  children: BreakdownTreeNode[]
}

function buildBreakdownTree(nodes: MaterialRequirementBreakdownNodeDto[]): BreakdownTreeNode[] {
  const sorted = [...nodes].sort((a, b) => a.sortOrder - b.sortOrder)
  const map = new Map<string, BreakdownTreeNode>()
  for (const node of sorted) {
    map.set(node.id, { ...node, children: [] })
  }
  const roots: BreakdownTreeNode[] = []
  for (const node of sorted) {
    const current = map.get(node.id)!
    if (node.parentNodeId && map.has(node.parentNodeId)) {
      map.get(node.parentNodeId)!.children.push(current)
    } else {
      roots.push(current)
    }
  }
  return roots
}

function getTodayIsoDate(): string {
  return new Date().toISOString().slice(0, 10)
}

function getRoleBadgeClasses(role: string): string {
  switch (role) {
    case "Finished":
      return "bg-emerald-50 text-emerald-700 border-emerald-200"
    case "SemiFinished":
      return "bg-indigo-50 text-indigo-700 border-indigo-200"
    case "RawMaterial":
      return "bg-amber-50 text-amber-700 border-amber-200"
    case "PackingMaterial":
      return "bg-sky-50 text-sky-700 border-sky-200"
    default:
      return "bg-slate-100 text-slate-600 border-slate-200"
  }
}

function formatRoleLabel(role: string): string {
  switch (role) {
    case "Finished":
      return "Finished"
    case "SemiFinished":
      return "Semi-Finished"
    case "RawMaterial":
      return "Raw Material"
    case "PackingMaterial":
      return "Packing"
    default:
      return role
  }
}

export default function MaterialRequirementFormPage() {
  const navigate = useNavigate()
  const location = useLocation()
  const { id } = useParams<{ id: string }>()
  const permissions = useAuthStore((s) => s.currentUser?.permissions ?? [])
  const canManage = permissions.includes("Production.Manage")

  const isNew = !id
  const isEditRoute = !!id && location.pathname.endsWith("/edit")

  const { data: requirement, isLoading: isLoadingRequirement } = useGetMaterialRequirementById(
    id ?? null
  )
  const { data: nextCode } = useNextMaterialRequirementCode(isNew)

  const isEditable =
    canManage && (isNew || (isEditRoute && requirement?.status === "Draft"))

  // Lookups
  const { data: salesOrdersPage, isLoading: isLoadingSOs } = useGetSalesOrders({
    status: "Open",
    page: 1,
    pageSize: 200,
  })
  const openSalesOrders = salesOrdersPage?.items ?? []

  const { data: warehousesPage, isLoading: isLoadingWarehouses } = useDefinitionList(
    "warehouses",
    { status: "Active", page: 1, pageSize: 200 }
  )
  const warehouses = warehousesPage?.items ?? []

  // Form state
  const [salesOrderId, setSalesOrderId] = useState("")
  const [warehouseId, setWarehouseId] = useState("")
  const [requirementDate, setRequirementDate] = useState(getTodayIsoDate())
  const [reference, setReference] = useState("")
  const [useFinishedStock, setUseFinishedStock] = useState(true)
  const [useSemiFinishedStock, setUseSemiFinishedStock] = useState(true)
  const [useMaterialStock, setUseMaterialStock] = useState(true)
  const [countOpenPOs, setCountOpenPOs] = useState(true)

  // Calculation / Snapshot state
  const [calculation, setCalculation] = useState<CalculateMaterialRequirementResponse | null>(
    null
  )
  const [initializedForId, setInitializedForId] = useState<string | null>(null)

  // Sales Order searchable dropdown state
  const [soDropdownOpen, setSoDropdownOpen] = useState(false)
  const [soSearch, setSoSearch] = useState("")
  const soDropdownRef = useRef<HTMLDivElement | null>(null)

  // Breakdown tree expand/collapse state
  const [expandedNodes, setExpandedNodes] = useState<Record<string, boolean>>({})

  // Modals
  const [showConfirmModal, setShowConfirmModal] = useState(false)
  const [reconfirmationMessage, setReconfirmationMessage] = useState<string | null>(null)
  const [showCancelModal, setShowCancelModal] = useState(false)

  // Mutations
  const calculateMutation = useCalculateMaterialRequirement()
  const createDraftMutation = useCreateMaterialRequirementDraft()
  const updateDraftMutation = useUpdateMaterialRequirementDraft()
  const confirmMutation = useConfirmMaterialRequirement()
  const cancelMutation = useCancelMaterialRequirement()

  // Close SO dropdown on outside click
  useEffect(() => {
    const handleClickOutside = (e: MouseEvent) => {
      if (soDropdownRef.current && !soDropdownRef.current.contains(e.target as Node)) {
        setSoDropdownOpen(false)
      }
    }
    document.addEventListener("mousedown", handleClickOutside)
    return () => document.removeEventListener("mousedown", handleClickOutside)
  }, [])

  // Hydrate state when loading an existing requirement
  useEffect(() => {
    if (!requirement || initializedForId === requirement.id) return
    setSalesOrderId(requirement.salesOrderId)
    setWarehouseId(requirement.warehouseId)
    setRequirementDate(requirement.requirementDate.slice(0, 10))
    setReference(requirement.reference ?? "")
    setUseFinishedStock(requirement.useFinishedStock)
    setUseSemiFinishedStock(requirement.useSemiFinishedStock)
    setUseMaterialStock(requirement.useMaterialStock)
    setCountOpenPOs(requirement.countOpenPOs)
    setCalculation({
      salesOrderId: requirement.salesOrderId,
      salesOrderNumber: requirement.salesOrderNumber,
      warehouseId: requirement.warehouseId,
      warehouseName: requirement.warehouseName,
      summary: requirement.summary,
      breakdownNodes: requirement.breakdownNodes,
      items: requirement.items,
    })
    // Expand all breakdown nodes by default
    const initialExpanded: Record<string, boolean> = {}
    for (const node of requirement.breakdownNodes) {
      initialExpanded[node.id] = true
    }
    setExpandedNodes(initialExpanded)
    setInitializedForId(requirement.id)
  }, [requirement, initializedForId])

  const selectedSalesOrder = useMemo(
    () => openSalesOrders.find((so) => so.id === salesOrderId) ?? null,
    [openSalesOrders, salesOrderId]
  )

  const filteredSalesOrders = useMemo(() => {
    const term = soSearch.trim().toLowerCase()
    if (!term) return openSalesOrders
    return openSalesOrders.filter(
      (so) =>
        so.salesOrderNumber.toLowerCase().includes(term) ||
        so.customerName.toLowerCase().includes(term)
    )
  }, [openSalesOrders, soSearch])

  const selectedWarehouseName = useMemo(() => {
    const found = warehouses.find((w) => w.id === warehouseId)
    if (found) return found.name
    return requirement?.warehouseName ?? calculation?.warehouseName ?? ""
  }, [warehouses, warehouseId, requirement, calculation])

  const handleSelectSalesOrder = (so: SalesOrderListDto) => {
    setSalesOrderId(so.id)
    if (so.warehouseId) {
      setWarehouseId(so.warehouseId)
    }
    setSoDropdownOpen(false)
    setSoSearch("")
  }

  const handleCalculate = () => {
    if (!salesOrderId) {
      toast.error("Please select a Sales Order first")
      return
    }
    if (!warehouseId) {
      toast.error("Please select a Warehouse first")
      return
    }
    calculateMutation.mutate(
      {
        salesOrderId,
        warehouseId,
        useFinishedStock,
        useSemiFinishedStock,
        useMaterialStock,
        countOpenPOs,
      },
      {
        onSuccess: (res) => {
          setCalculation(res)
          const expanded: Record<string, boolean> = {}
          for (const node of res.breakdownNodes) {
            expanded[node.id] = true
          }
          setExpandedNodes(expanded)
          toast.success("Material requirements calculated")
        },
      }
    )
  }

  const buildSavePayload = () => ({
    salesOrderId,
    warehouseId,
    requirementDate,
    reference: reference.trim() ? reference.trim() : null,
    useFinishedStock,
    useSemiFinishedStock,
    useMaterialStock,
    countOpenPOs,
  })

  const handleSaveDraft = async (): Promise<string | null> => {
    if (!salesOrderId) {
      toast.error("Please select a Sales Order")
      return null
    }
    if (!warehouseId) {
      toast.error("Please select a Warehouse")
      return null
    }
    if (!requirementDate) {
      toast.error("Please select a Requirement Date")
      return null
    }

    if (isNew) {
      const created = await createDraftMutation.mutateAsync(buildSavePayload())
      navigate(`/production/material-requirements/${created.id}`, { replace: true })
      return created.id
    } else if (id) {
      const updated = await updateDraftMutation.mutateAsync({ id, data: buildSavePayload() })
      setCalculation({
        salesOrderId: updated.salesOrderId,
        salesOrderNumber: updated.salesOrderNumber,
        warehouseId: updated.warehouseId,
        warehouseName: updated.warehouseName,
        summary: updated.summary,
        breakdownNodes: updated.breakdownNodes,
        items: updated.items,
      })
      return updated.id
    }
    return null
  }

  const handleOpenConfirmModal = async () => {
    setReconfirmationMessage(null)
    if (isNew || isEditRoute) {
      try {
        const savedId = await handleSaveDraft()
        if (!savedId) return
        setShowConfirmModal(true)
      } catch {
        // Error toast already handled by mutation
      }
    } else {
      setShowConfirmModal(true)
    }
  }

  const handleConfirm = () => {
    if (!id) return
    confirmMutation.mutate(id, {
      onSuccess: (res) => {
        if (res.requiresReconfirmation && res.updatedCalculation) {
          setCalculation(res.updatedCalculation)
          const expanded: Record<string, boolean> = {}
          for (const node of res.updatedCalculation.breakdownNodes) {
            expanded[node.id] = true
          }
          setExpandedNodes(expanded)
          setReconfirmationMessage(
            res.reconfirmationReason ||
              "Stock levels or active recipes changed since this draft was saved. Review the updated figures below and confirm again."
          )
          toast.warning("Figures updated — please review and confirm again")
          return
        }

        setShowConfirmModal(false)
        setReconfirmationMessage(null)
        if (res.requirement) {
          setInitializedForId(null)
          navigate(`/production/material-requirements/${res.requirement.id}`, { replace: true })
        }
      },
    })
  }

  const handleCancelRequirement = () => {
    if (!id) return
    cancelMutation.mutate(id, {
      onSuccess: () => {
        setShowCancelModal(false)
        setInitializedForId(null)
      },
    })
  }

  const summary: MaterialRequirementSummaryDto = calculation?.summary ?? {
    totalOrderedQty: 0,
    readyInStockQty: 0,
    toProduceQty: 0,
    totalMaterialsCount: 0,
    materialsShortCount: 0,
  }

  const readyPct =
    summary.totalOrderedQty > 0
      ? Math.min(100, Math.round((summary.readyInStockQty / summary.totalOrderedQty) * 100))
      : 0

  const breakdownTree = useMemo(
    () => buildBreakdownTree(calculation?.breakdownNodes ?? []),
    [calculation?.breakdownNodes]
  )

  const items: MaterialRequirementItemDto[] = calculation?.items ?? []

  const toggleNode = (nodeId: string) => {
    setExpandedNodes((prev) => ({ ...prev, [nodeId]: !prev[nodeId] }))
  }

  const expandAll = () => {
    if (!calculation) return
    const all: Record<string, boolean> = {}
    for (const n of calculation.breakdownNodes) all[n.id] = true
    setExpandedNodes(all)
  }

  const collapseAll = () => {
    setExpandedNodes({})
  }

  const isSaving = createDraftMutation.isPending || updateDraftMutation.isPending
  const displayNumber = requirement?.requirementNumber ?? nextCode ?? "MR-NEW"
  const displayStatus = requirement?.status ?? "Draft"

  if (!isNew && isLoadingRequirement) {
    return (
      <div className="flex items-center justify-center py-24">
        <Loader2 className="w-7 h-7 text-slate-400 animate-spin" />
      </div>
    )
  }

  if (!isNew && !requirement) {
    return (
      <div className="space-y-4">
        <button
          type="button"
          onClick={() => navigate("/production/material-requirements")}
          className="inline-flex items-center gap-2 text-xs font-semibold text-slate-600 hover:text-slate-900 cursor-pointer"
        >
          <ArrowLeft className="w-4 h-4" /> Back to Material Requirements
        </button>
        <Card className="p-10 text-center">
          <p className="text-sm font-bold text-slate-800">Material Requirement not found</p>
        </Card>
      </div>
    )
  }

  const renderBreakdownRows = (nodes: BreakdownTreeNode[]): React.ReactNode => {
    return nodes.map((node) => {
      const hasChildren = node.children.length > 0
      const isExpanded = !!expandedNodes[node.id]
      const semiCount = node.children.filter((c) => c.itemRole === "SemiFinished").length

      return (
        <div key={node.id}>
          <div
            className="flex flex-wrap items-center justify-between gap-3 py-3 px-4 border-b border-slate-100 hover:bg-slate-50/70 transition-colors"
            style={{ paddingLeft: `${16 + node.depth * 24}px` }}
          >
            <div className="flex items-center gap-2.5 min-w-0">
              {hasChildren ? (
                <button
                  type="button"
                  onClick={() => toggleNode(node.id)}
                  className="p-1 rounded-md hover:bg-slate-200/70 text-slate-500 cursor-pointer"
                  aria-label={isExpanded ? "Collapse" : "Expand"}
                >
                  {isExpanded ? (
                    <ChevronDown className="w-4 h-4" />
                  ) : (
                    <ChevronRight className="w-4 h-4" />
                  )}
                </button>
              ) : (
                <span className="w-6 inline-block" />
              )}

              <span className="font-mono text-xs font-bold text-slate-700">
                {node.productCode}
              </span>
              <span className="text-xs font-bold text-slate-900 truncate">
                {node.productName}
              </span>
              <span
                className={`inline-flex items-center px-2 py-0.5 rounded-full text-[10px] font-bold border ${getRoleBadgeClasses(
                  node.itemRole
                )}`}
              >
                {formatRoleLabel(node.itemRole)}
              </span>
              {node.recipeCode && (
                <span className="inline-flex items-center px-2 py-0.5 rounded-md bg-slate-100 text-slate-600 font-mono text-[10px] font-semibold">
                  {node.recipeCode}
                </span>
              )}
              {semiCount > 0 && (
                <span className="text-[11px] text-slate-400 font-medium">
                  ({semiCount} semi-finished)
                </span>
              )}
            </div>

            <div className="flex items-center gap-4 text-xs">
              <div className="text-slate-500">
                Demand:{" "}
                <span className="font-mono font-semibold text-slate-800">
                  {formatDecimalQuantity(node.demandQty)} {node.unitShortName}
                </span>
              </div>
              <div className="text-slate-500">
                From stock:{" "}
                <span className="font-mono font-semibold text-emerald-700">
                  {formatDecimalQuantity(node.stockUsedQty)} {node.unitShortName}
                </span>
              </div>
              <span
                className={`inline-flex items-center px-2.5 py-1 rounded-full text-[11px] font-bold border ${
                  node.toProduceQty > 0
                    ? "bg-blue-50 text-blue-700 border-blue-200"
                    : "bg-emerald-50 text-emerald-700 border-emerald-200"
                }`}
              >
                {node.toProduceQty > 0
                  ? `make ${formatDecimalQuantity(node.toProduceQty)} ${node.unitShortName}`
                  : "Covered by stock"}
              </span>
            </div>
          </div>

          {hasChildren && isExpanded && renderBreakdownRows(node.children)}
        </div>
      )
    })
  }

  return (
    <div className="space-y-6 select-none pb-12">
      {/* Breadcrumb */}
      <div className="flex items-center gap-2 text-xs text-slate-500 font-medium">
        <span>Home</span>
        <span>/</span>
        <span>Production</span>
        <span>/</span>
        <button
          type="button"
          onClick={() => navigate("/production/material-requirements")}
          className="hover:text-slate-800 cursor-pointer"
        >
          Material Requirements
        </button>
        <span>/</span>
        <span className="text-slate-800">{isNew ? "New" : displayNumber}</span>
      </div>

      {/* Header */}
      <div className="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-4">
        <div className="flex items-center gap-3">
          <button
            type="button"
            onClick={() => navigate("/production/material-requirements")}
            className="p-2 rounded-xl border border-slate-200 bg-white text-slate-600 hover:bg-slate-50 transition-colors cursor-pointer"
            title="Back to list"
          >
            <ArrowLeft className="w-4 h-4" />
          </button>
          <div>
            <div className="flex items-center gap-2.5">
              <h1 className="text-2xl font-bold text-slate-900 font-display font-mono">
                {displayNumber}
              </h1>
              <Badge variant={getMaterialRequirementStatusVariant(displayStatus)}>
                {displayStatus}
              </Badge>
            </div>
            <p className="text-xs text-slate-500 mt-0.5">
              {isNew
                ? "Select an open sales order and warehouse to calculate material requirements."
                : `${requirement?.salesOrderNumber ?? ""} • ${requirement?.customerName ?? ""}`}
            </p>
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2.5">
          {!isNew && !isEditRoute && requirement?.status === "Draft" && canManage && (
            <button
              type="button"
              onClick={() => navigate(`/production/material-requirements/${id}/edit`)}
              className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl border border-slate-200 bg-white text-slate-700 hover:bg-slate-50 text-xs font-bold shadow-xs cursor-pointer"
            >
              <Edit2 className="w-3.5 h-3.5" /> Edit Draft
            </button>
          )}

          {isEditable && (
            <button
              type="button"
              onClick={() => void handleSaveDraft()}
              disabled={isSaving || !salesOrderId || !warehouseId}
              className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl border border-slate-200 bg-white text-slate-700 hover:bg-slate-50 text-xs font-bold shadow-xs disabled:opacity-50 cursor-pointer"
            >
              {isSaving ? (
                <Loader2 className="w-3.5 h-3.5 animate-spin" />
              ) : (
                <Save className="w-3.5 h-3.5" />
              )}
              Save Draft
            </button>
          )}

          {canManage && (isNew || requirement?.status === "Draft") && (
            <button
              type="button"
              onClick={() => void handleOpenConfirmModal()}
              disabled={isSaving || confirmMutation.isPending || !salesOrderId || !warehouseId}
              className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-emerald-600 hover:bg-emerald-700 text-white text-xs font-bold shadow-sm disabled:opacity-50 cursor-pointer"
            >
              <CheckCircle2 className="w-3.5 h-3.5" /> Confirm
            </button>
          )}

          {canManage && requirement?.status === "Confirmed" && (
            <button
              type="button"
              onClick={() => setShowCancelModal(true)}
              disabled={cancelMutation.isPending}
              className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-rose-600 hover:bg-rose-700 text-white text-xs font-bold shadow-sm disabled:opacity-50 cursor-pointer"
            >
              <XCircle className="w-3.5 h-3.5" /> Cancel Requirement
            </button>
          )}
        </div>
      </div>

      {/* Header Metadata Bar: Requirement Date & Reference */}
      <Card>
        <CardContent className="p-5 grid grid-cols-1 md:grid-cols-2 gap-4">
          <div>
            <label className="block text-[11px] font-bold text-slate-500 uppercase tracking-wider mb-1.5">
              Requirement Date
            </label>
            <input
              type="date"
              value={requirementDate}
              onChange={(e) => setRequirementDate(e.target.value)}
              disabled={!isEditable}
              className="w-full px-3 py-2 border border-slate-200 rounded-lg text-xs text-slate-800 font-medium focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500 disabled:bg-slate-50 disabled:text-slate-600"
            />
          </div>
          <div>
            <label className="block text-[11px] font-bold text-slate-500 uppercase tracking-wider mb-1.5">
              Reference
            </label>
            <input
              type="text"
              maxLength={250}
              value={reference}
              onChange={(e) => setReference(e.target.value)}
              disabled={!isEditable}
              placeholder="Optional production batch or planning reference..."
              className="w-full px-3 py-2 border border-slate-200 rounded-lg text-xs text-slate-800 font-medium focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500 disabled:bg-slate-50 disabled:text-slate-600"
            />
          </div>
        </CardContent>
      </Card>

      {/* Card 1: Select Sales Order & Calculate */}
      <Card>
        <CardHeader className="pb-4 border-b border-slate-100">
          <CardTitle className="text-sm font-bold text-slate-900">
            1. Select Sales Order &amp; Calculation Options
          </CardTitle>
        </CardHeader>
        <CardContent className="p-5 space-y-5">
          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            {/* Sales Order Searchable Selector */}
            <div ref={soDropdownRef} className="relative">
              <label className="block text-[11px] font-bold text-slate-500 uppercase tracking-wider mb-1.5">
                Sales Order (Open) <span className="text-rose-500">*</span>
              </label>
              <button
                type="button"
                disabled={!isEditable}
                onClick={() => setSoDropdownOpen((o) => !o)}
                className="w-full flex items-center justify-between px-3 py-2 border border-slate-200 rounded-lg text-xs text-left bg-white hover:border-slate-300 focus:outline-none focus:ring-2 focus:ring-blue-500/20 disabled:bg-slate-50 disabled:cursor-not-allowed cursor-pointer"
              >
                {selectedSalesOrder ? (
                  <span className="truncate">
                    <span className="font-mono font-bold text-slate-900">
                      {selectedSalesOrder.salesOrderNumber}
                    </span>{" "}
                    <span className="text-slate-500">— {selectedSalesOrder.customerName}</span>
                  </span>
                ) : requirement?.salesOrderId === salesOrderId && requirement ? (
                  <span className="truncate">
                    <span className="font-mono font-bold text-slate-900">
                      {requirement.salesOrderNumber}
                    </span>{" "}
                    <span className="text-slate-500">— {requirement.customerName}</span>
                  </span>
                ) : (
                  <span className="text-slate-400">
                    {isLoadingSOs ? "Loading open sales orders..." : "Select an open sales order..."}
                  </span>
                )}
                <ChevronDown className="w-4 h-4 text-slate-400 shrink-0" />
              </button>

              {soDropdownOpen && isEditable && (
                <div className="absolute z-30 mt-1 w-full bg-white rounded-xl border border-slate-200 shadow-xl overflow-hidden">
                  <div className="p-2 border-b border-slate-100">
                    <div className="relative">
                      <Search className="w-3.5 h-3.5 text-slate-400 absolute left-2.5 top-2.5" />
                      <input
                        type="text"
                        value={soSearch}
                        onChange={(e) => setSoSearch(e.target.value)}
                        placeholder="Search SO # or customer..."
                        autoFocus
                        className="w-full pl-8 pr-3 py-1.5 text-xs border border-slate-200 rounded-lg focus:outline-none focus:border-blue-500"
                      />
                    </div>
                  </div>
                  <div className="max-h-56 overflow-y-auto divide-y divide-slate-50">
                    {filteredSalesOrders.length === 0 ? (
                      <div className="p-4 text-center text-xs text-slate-400">
                        No open sales orders found.
                      </div>
                    ) : (
                      filteredSalesOrders.map((so) => (
                        <button
                          key={so.id}
                          type="button"
                          onClick={() => handleSelectSalesOrder(so)}
                          className="w-full flex items-center justify-between px-3 py-2.5 text-left text-xs hover:bg-blue-50/60 transition-colors cursor-pointer"
                        >
                          <div>
                            <div className="font-mono font-bold text-slate-900">
                              {so.salesOrderNumber}
                            </div>
                            <div className="text-[11px] text-slate-500">{so.customerName}</div>
                          </div>
                          {so.id === salesOrderId && (
                            <Check className="w-4 h-4 text-blue-600 shrink-0" />
                          )}
                        </button>
                      ))
                    )}
                  </div>
                </div>
              )}
            </div>

            {/* Warehouse Selector */}
            <div>
              <label className="block text-[11px] font-bold text-slate-500 uppercase tracking-wider mb-1.5">
                Warehouse <span className="text-rose-500">*</span>
              </label>
              <select
                aria-label="Warehouse"
                value={warehouseId}
                onChange={(e) => setWarehouseId(e.target.value)}
                disabled={!isEditable || isLoadingWarehouses}
                className="w-full px-3 py-2 border border-slate-200 rounded-lg text-xs text-slate-800 font-medium bg-white focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500 disabled:bg-slate-50 disabled:text-slate-600"
              >
                <option value="">
                  {isLoadingWarehouses ? "Loading warehouses..." : "Select warehouse..."}
                </option>
                {warehouses.map((w) => (
                  <option key={w.id} value={w.id}>
                    {w.name}
                  </option>
                ))}
              </select>
            </div>
          </div>

          {/* 4 Checkboxes + Calculate Button */}
          <div className="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-4 pt-2 border-t border-slate-100">
            <div className="flex flex-wrap items-center gap-x-6 gap-y-2.5">
              <label className="inline-flex items-center gap-2 text-xs font-semibold text-slate-700 cursor-pointer">
                <input
                  type="checkbox"
                  checked={useFinishedStock}
                  onChange={(e) => setUseFinishedStock(e.target.checked)}
                  disabled={!isEditable}
                  className="rounded border-slate-300 text-blue-600 focus:ring-blue-500"
                />
                <span>Use finished stock</span>
              </label>

              <label className="inline-flex items-center gap-2 text-xs font-semibold text-slate-700 cursor-pointer">
                <input
                  type="checkbox"
                  checked={useSemiFinishedStock}
                  onChange={(e) => setUseSemiFinishedStock(e.target.checked)}
                  disabled={!isEditable}
                  className="rounded border-slate-300 text-blue-600 focus:ring-blue-500"
                />
                <span>Use semi-finished stock</span>
              </label>

              <label className="inline-flex items-center gap-2 text-xs font-semibold text-slate-700 cursor-pointer">
                <input
                  type="checkbox"
                  checked={useMaterialStock}
                  onChange={(e) => setUseMaterialStock(e.target.checked)}
                  disabled={!isEditable}
                  className="rounded border-slate-300 text-blue-600 focus:ring-blue-500"
                />
                <span>Use material stock</span>
              </label>

              <label className="inline-flex items-center gap-2 text-xs font-semibold text-slate-700 cursor-pointer">
                <input
                  type="checkbox"
                  checked={countOpenPOs}
                  onChange={(e) => setCountOpenPOs(e.target.checked)}
                  disabled={!isEditable}
                  className="rounded border-slate-300 text-blue-600 focus:ring-blue-500"
                />
                <span>Count open POs</span>
                <span
                  title="Purchase Orders module is pending. On-order quantities currently return 0 and will activate automatically once Purchase Orders are enabled."
                  className="text-slate-400 hover:text-slate-600 cursor-help"
                >
                  <Info className="w-3.5 h-3.5" />
                </span>
              </label>
            </div>

            {isEditable && (
              <button
                type="button"
                onClick={handleCalculate}
                disabled={calculateMutation.isPending || !salesOrderId || !warehouseId}
                className="inline-flex items-center justify-center gap-2 px-5 py-2.5 rounded-xl bg-blue-600 hover:bg-blue-700 text-white text-xs font-bold shadow-sm transition-all active:scale-95 disabled:opacity-50 cursor-pointer shrink-0"
              >
                {calculateMutation.isPending ? (
                  <Loader2 className="w-4 h-4 animate-spin" />
                ) : (
                  <Calculator className="w-4 h-4" />
                )}
                Calculate
              </button>
            )}
          </div>
        </CardContent>
      </Card>

      {/* 4 KPI Summary Cards */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        <Card className="p-5">
          <div className="flex items-center justify-between text-xs font-bold text-slate-500 uppercase tracking-wider">
            <span>Ordered</span>
            <ShoppingCart className="w-4 h-4 text-slate-400" />
          </div>
          <div className="mt-2 text-2xl font-bold text-slate-900 font-mono">
            {formatDecimalQuantity(summary.totalOrderedQty)}
          </div>
          <p className="text-[11px] text-slate-400 mt-1">Total units on sales order</p>
        </Card>

        <Card className="p-5">
          <div className="flex items-center justify-between text-xs font-bold text-slate-500 uppercase tracking-wider">
            <span>Ready in stock</span>
            <PackageCheck className="w-4 h-4 text-emerald-500" />
          </div>
          <div className="mt-2 flex items-baseline justify-between">
            <span className="text-2xl font-bold text-emerald-700 font-mono">
              {formatDecimalQuantity(summary.readyInStockQty)}
            </span>
            <span className="text-xs font-bold text-emerald-600">{readyPct}%</span>
          </div>
          <div className="mt-2.5 h-1.5 w-full bg-slate-100 rounded-full overflow-hidden">
            <div
              className="h-full bg-emerald-500 rounded-full transition-all"
              style={{ width: `${readyPct}%` }}
            />
          </div>
        </Card>

        <Card className="p-5">
          <div className="flex items-center justify-between text-xs font-bold text-slate-500 uppercase tracking-wider">
            <span>To produce</span>
            <Layers className="w-4 h-4 text-blue-500" />
          </div>
          <div className="mt-2 text-2xl font-bold text-blue-700 font-mono">
            {formatDecimalQuantity(summary.toProduceQty)}
          </div>
          <p className="text-[11px] text-slate-400 mt-1">Finished units requiring production</p>
        </Card>

        <Card className="p-5">
          <div className="flex items-center justify-between text-xs font-bold text-slate-500 uppercase tracking-wider">
            <span>Materials short</span>
            <AlertTriangle
              className={`w-4 h-4 ${
                summary.materialsShortCount > 0 ? "text-rose-500" : "text-emerald-500"
              }`}
            />
          </div>
          <div className="mt-2 flex items-center justify-between gap-2">
            <span className="text-2xl font-bold text-slate-900 font-mono">
              {summary.materialsShortCount} of {summary.totalMaterialsCount}
            </span>
            <Badge variant={summary.materialsShortCount > 0 ? "danger" : "success"}>
              {summary.materialsShortCount > 0
                ? `${summary.materialsShortCount} shortages`
                : "All covered"}
            </Badge>
          </div>
          <p className="text-[11px] text-slate-400 mt-1">Raw &amp; packing materials to buy</p>
        </Card>
      </div>

      {/* Production Breakdown Tree Card */}
      <Card className="overflow-hidden">
        <CardHeader className="pb-4 border-b border-slate-100 flex flex-row items-center justify-between space-y-0">
          <div>
            <CardTitle className="text-sm font-bold text-slate-900">
              2. Production Breakdown
            </CardTitle>
            <p className="text-xs text-slate-500 mt-0.5">
              BOM explosion across finished goods and semi-finished sub-assemblies.
            </p>
          </div>
          {breakdownTree.length > 0 && (
            <div className="flex items-center gap-2">
              <button
                type="button"
                onClick={expandAll}
                className="text-[11px] font-semibold text-blue-600 hover:text-blue-700 cursor-pointer"
              >
                Expand all
              </button>
              <span className="text-slate-300">|</span>
              <button
                type="button"
                onClick={collapseAll}
                className="text-[11px] font-semibold text-slate-500 hover:text-slate-700 cursor-pointer"
              >
                Collapse all
              </button>
            </div>
          )}
        </CardHeader>
        <div>
          {breakdownTree.length === 0 ? (
            <div className="p-10 text-center text-xs text-slate-400">
              Select a Sales Order and Warehouse, then click <strong>Calculate</strong> to view
              the production breakdown tree.
            </div>
          ) : (
            renderBreakdownRows(breakdownTree)
          )}
        </div>
      </Card>

      {/* Card 3: Review Materials Table */}
      <Card className="overflow-hidden">
        <CardHeader className="pb-4 border-b border-slate-100 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 space-y-0">
          <div>
            <CardTitle className="text-sm font-bold text-slate-900">
              3. Review Materials
            </CardTitle>
            <p className="text-xs text-slate-500 mt-0.5">
              Aggregated raw and packing materials across all production branches.
            </p>
          </div>
          {!isNew && requirement?.status === "Confirmed" && items.some((i) => i.toBuyQty > 0) ? (
            <button
              type="button"
              onClick={() =>
                navigate(
                  `/purchases/new?materialRequirementId=${requirement.id}&warehouseId=${requirement.warehouseId}`
                )
              }
              className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl bg-blue-600 text-white text-xs font-bold hover:bg-blue-700 shadow-xs cursor-pointer"
            >
              <ShoppingCart className="w-3.5 h-3.5" /> Create Draft PO
            </button>
          ) : (
            <span
              title="Confirm this Bill of Material with shortages to create a Draft Purchase Order."
              className="inline-block"
            >
              <button
                type="button"
                disabled
                className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl border border-slate-200 bg-slate-50 text-slate-400 text-xs font-bold cursor-not-allowed"
              >
                <ShoppingCart className="w-3.5 h-3.5" /> Create Draft PO
              </button>
            </span>
          )}
        </CardHeader>
        <div className="overflow-x-auto">
          {items.length === 0 ? (
            <div className="p-10 text-center text-xs text-slate-400">
              No material requirements calculated yet.
            </div>
          ) : (
            <table className="w-full text-left border-collapse">
              <thead>
                <tr className="bg-slate-50 border-b border-slate-100 text-[10px] font-bold text-slate-400 uppercase tracking-wider">
                  <th className="px-6 py-3.5">Material</th>
                  <th className="px-4 py-3.5">Unit</th>
                  <th className="px-4 py-3.5 text-right">Required</th>
                  <th className="px-4 py-3.5 text-right">Available</th>
                  <th className="px-4 py-3.5 text-right">On order</th>
                  <th className="px-4 py-3.5 text-right">To buy</th>
                  <th className="px-6 py-3.5 text-right">Status</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-50 text-xs font-semibold text-slate-700">
                {items.map((item) => {
                  const isShort = item.toBuyQty > 0
                  return (
                    <tr key={item.id} className="hover:bg-slate-50/60 transition-colors">
                      <td className="px-6 py-3.5">
                        <div className="flex items-center gap-2">
                          <span className="font-mono text-xs text-slate-600">
                            {item.productCode}
                          </span>
                          <span className="font-bold text-slate-900">{item.productName}</span>
                          <span
                            className={`inline-flex items-center px-2 py-0.5 rounded-full text-[10px] font-bold border ${getRoleBadgeClasses(
                              item.itemRole
                            )}`}
                          >
                            {formatRoleLabel(item.itemRole)}
                          </span>
                        </div>
                      </td>
                      <td className="px-4 py-3.5 text-slate-500">{item.unitShortName}</td>
                      <td className="px-4 py-3.5 text-right font-mono text-slate-900">
                        {formatDecimalQuantity(item.requiredQty)}
                      </td>
                      <td className="px-4 py-3.5 text-right font-mono text-emerald-700">
                        {formatDecimalQuantity(item.availableStockQty)}
                      </td>
                      <td className="px-4 py-3.5 text-right font-mono text-slate-500">
                        {formatDecimalQuantity(item.onOrderFreeQty)}
                      </td>
                      <td className="px-4 py-3.5 text-right font-mono font-bold text-slate-900">
                        {formatDecimalQuantity(item.toBuyQty)}
                      </td>
                      <td className="px-6 py-3.5 text-right">
                        {isShort ? (
                          <Badge variant="danger">
                            Buy {formatDecimalQuantity(item.toBuyQty)}
                          </Badge>
                        ) : (
                          <Badge variant="success">Enough</Badge>
                        )}
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          )}
        </div>
      </Card>

      {/* Confirm & Reserve Stock Modal */}
      {showConfirmModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-slate-900/40 backdrop-blur-xs">
          <div
            role="dialog"
            aria-modal="true"
            aria-labelledby="confirm-mr-title"
            className="bg-white rounded-2xl border border-slate-100 shadow-2xl max-w-md w-full p-6 space-y-4"
          >
            <h3 id="confirm-mr-title" className="text-base font-bold text-slate-900">
              {reconfirmationMessage
                ? "Review Updated Figures & Confirm"
                : "Confirm Material Requirement?"}
            </h3>

            {reconfirmationMessage ? (
              <div className="p-3.5 rounded-xl bg-amber-50 border border-amber-200 text-xs text-amber-800 leading-relaxed flex gap-2.5">
                <AlertTriangle className="w-4 h-4 text-amber-600 shrink-0 mt-0.5" />
                <div>
                  <p className="font-bold">Calculation changed</p>
                  <p className="mt-0.5">{reconfirmationMessage}</p>
                </div>
              </div>
            ) : (
              <p className="text-xs text-slate-600 leading-relaxed">
                Confirming{" "}
                <strong className="font-mono text-slate-900">{displayNumber}</strong> will
                reserve available stock in{" "}
                <strong className="text-slate-900">{selectedWarehouseName}</strong> and lock
                these figures against future recipe edits.
              </p>
            )}

            <div className="flex items-center justify-end gap-2.5 pt-2">
              <button
                type="button"
                onClick={() => {
                  setShowConfirmModal(false)
                  setReconfirmationMessage(null)
                }}
                disabled={confirmMutation.isPending}
                className="px-4 py-2 rounded-xl text-xs font-semibold text-slate-600 hover:bg-slate-100 cursor-pointer"
              >
                Close
              </button>
              <button
                type="button"
                onClick={handleConfirm}
                disabled={confirmMutation.isPending}
                className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-emerald-600 hover:bg-emerald-700 text-white text-xs font-bold shadow-sm disabled:opacity-50 cursor-pointer"
              >
                {confirmMutation.isPending && <Loader2 className="w-3.5 h-3.5 animate-spin" />}
                {reconfirmationMessage ? "Confirm Again" : "Confirm & Reserve Stock"}
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Cancel Confirmed Requirement Modal */}
      {showCancelModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-slate-900/40 backdrop-blur-xs">
          <div
            role="dialog"
            aria-modal="true"
            aria-labelledby="cancel-mr-form-title"
            className="bg-white rounded-2xl border border-slate-100 shadow-2xl max-w-md w-full p-6 space-y-4"
          >
            <h3 id="cancel-mr-form-title" className="text-base font-bold text-slate-900">
              Cancel Confirmed Material Requirement?
            </h3>
            <p className="text-xs text-slate-600 leading-relaxed">
              Cancelling{" "}
              <strong className="font-mono text-slate-900">{displayNumber}</strong> will
              release all active stock reservations held in{" "}
              <strong className="text-slate-900">{selectedWarehouseName}</strong> back to
              available inventory.
            </p>
            <div className="flex items-center justify-end gap-2.5 pt-2">
              <button
                type="button"
                onClick={() => setShowCancelModal(false)}
                disabled={cancelMutation.isPending}
                className="px-4 py-2 rounded-xl text-xs font-semibold text-slate-600 hover:bg-slate-100 cursor-pointer"
              >
                Keep Confirmed
              </button>
              <button
                type="button"
                onClick={handleCancelRequirement}
                disabled={cancelMutation.isPending}
                className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-rose-600 hover:bg-rose-700 text-white text-xs font-bold shadow-sm disabled:opacity-50 cursor-pointer"
              >
                {cancelMutation.isPending && <Loader2 className="w-3.5 h-3.5 animate-spin" />}
                Cancel Requirement
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
