import React, { useState, useMemo } from "react"
import {
  Settings2,
  Plus,
  Clock,
  UserCheck,
  AlertCircle,
  Edit2,
  Trash2,
  X,
  Building2,
  Users,
  ShieldCheck,
  Sparkles,
  Zap,
  XCircle,
  ChevronDown,
  ChevronUp,
} from "lucide-react"
import {
  useOvertimePolicies,
  useCreateOvertimePolicy,
  useUpdateOvertimePolicy,
  useDeleteOvertimePolicy,
  useAssignEmployeeOvertimePolicy,
  useAssignDepartmentOvertimePolicy,
} from "../hooks/useOvertime"
import {
  OvertimeMode,
  OvertimeRoundingMethod,
  OvertimeCalculationBase,
  OvertimeCompensationType,
  type OvertimePolicy,
  type CreateOvertimePolicyRequest,
  type UpdateOvertimePolicyRequest,
} from "@/types/overtime.types"
import { toast } from "sonner"

interface OvertimePoliciesTabProps {
  departments: { id: string; name: string }[]
  employees: { id: string; fullName: string; code?: string; departmentName?: string | null }[]
}

export const OvertimePoliciesTab: React.FC<OvertimePoliciesTabProps> = ({
  departments,
  employees,
}) => {
  const { data: policies = [], isLoading } = useOvertimePolicies()

  const [isEditorOpen, setIsEditorOpen] = useState(false)
  const [editingPolicy, setEditingPolicy] = useState<OvertimePolicy | null>(null)

  // Policy Form State
  const [name, setName] = useState("")
  const [description, setDescription] = useState("")
  const [isOvertimeEligible, setIsOvertimeEligible] = useState(true)
  const [overtimeMode, setOvertimeMode] = useState<OvertimeMode>(OvertimeMode.PostApproval)
  const [normalMultiplier, setNormalMultiplier] = useState(1.5)
  const [weekendMultiplier, setWeekendMultiplier] = useState(2.0)
  const [holidayMultiplier, setHolidayMultiplier] = useState(2.0)
  const [specialMultiplier, setSpecialMultiplier] = useState(1.5)
  const [dailyThreshold, setDailyThreshold] = useState(30)
  const [minimumMinutes, setMinimumMinutes] = useState(15)
  const [dailyCap, setDailyCap] = useState<number | undefined>(240)
  const [monthlyCap, setMonthlyCap] = useState<number | undefined>(3600)
  const [roundingMethod, setRoundingMethod] = useState<OvertimeRoundingMethod>(
    OvertimeRoundingMethod.Nearest
  )
  const [roundingInterval, setRoundingInterval] = useState(15)
  const [calcBase, setCalcBase] = useState<OvertimeCalculationBase>(
    OvertimeCalculationBase.BasicSalary
  )
  const [isCompanyDefault, setIsCompanyDefault] = useState(false)
  const [targetCategory, setTargetCategory] = useState("")
  const [scopeType, setScopeType] = useState<"company" | "category" | "custom">("company")
  const [showAdvanced, setShowAdvanced] = useState(false)

  // Derived available categories from employee roster
  const availableCategories = useMemo(() => {
    const list = ["Salaries Labor", "Office Staff", "Daily Wages", "Security", "Management"]
    employees.forEach((e: any) => {
      if (e.category && !list.includes(e.category)) {
        list.push(e.category)
      }
    })
    return list
  }, [employees])

  // Quick-start presets
  const applyPreset = (presetKey: "factory" | "exempt" | "companyDefault") => {
    if (presetKey === "factory") {
      setName("Plant & Labor Staff Policy")
      setDescription("Standard 1.5x overtime with HR approval queue for plant & warehouse workers")
      setOvertimeMode(OvertimeMode.PostApproval)
      setIsOvertimeEligible(true)
      setScopeType("category")
      setIsCompanyDefault(false)
      setTargetCategory("Salaries Labor")
      setNormalMultiplier(1.5)
      setWeekendMultiplier(2.0)
      setHolidayMultiplier(2.0)
      setSpecialMultiplier(1.5)
      setDailyThreshold(30)
      setMinimumMinutes(15)
      setRoundingMethod(OvertimeRoundingMethod.Nearest)
      setRoundingInterval(15)
      setCalcBase(OvertimeCalculationBase.BasicSalary)
    } else if (presetKey === "exempt") {
      setName("Office & Executive (Exempt)")
      setDescription("Salaried administrative, office, and management staff with no overtime compensation")
      setOvertimeMode(OvertimeMode.None)
      setIsOvertimeEligible(false)
      setScopeType("category")
      setIsCompanyDefault(false)
      setTargetCategory("Office Staff")
    } else if (presetKey === "companyDefault") {
      setName("Company Standard Overtime Policy")
      setDescription("Standard company-wide baseline policy with HR post-approval workflow")
      setOvertimeMode(OvertimeMode.PostApproval)
      setIsOvertimeEligible(true)
      setScopeType("company")
      setIsCompanyDefault(true)
      setTargetCategory("")
      setNormalMultiplier(1.5)
      setWeekendMultiplier(2.0)
      setHolidayMultiplier(2.0)
      setSpecialMultiplier(1.5)
      setDailyThreshold(30)
      setMinimumMinutes(15)
      setRoundingMethod(OvertimeRoundingMethod.Nearest)
      setRoundingInterval(15)
      setCalcBase(OvertimeCalculationBase.BasicSalary)
    }
  }

  // Live human-readable summary
  const summaryText = useMemo(() => {
    const scopeDesc =
      scopeType === "company"
        ? "all standard company employees"
        : scopeType === "category"
        ? `all employees in the "${targetCategory || 'Selected'}" category`
        : "specifically assigned employees and departments";

    if (overtimeMode === OvertimeMode.None || !isOvertimeEligible) {
      return `Under this policy, ${scopeDesc} are exempt from overtime. Any extra hours worked will be recorded for audit but will not be paid.`;
    }

    const modeDesc =
      overtimeMode === OvertimeMode.PostApproval
        ? "routes to the HR Approval Queue for review before payroll"
        : overtimeMode === OvertimeMode.Auto
        ? "is automatically approved for payout without manual review"
        : "requires prior pre-authorization before the shift";

    const baseDesc = calcBase === OvertimeCalculationBase.BasicSalary ? "Basic Salary" : "Gross Salary";

    return `Under this policy, ${scopeDesc} will earn ${normalMultiplier}x pay on regular days and ${weekendMultiplier}x on weekends (based on ${baseDesc}) after working more than ${dailyThreshold} minutes past their shift. Eligible overtime ${modeDesc}.`;
  }, [
    scopeType,
    targetCategory,
    overtimeMode,
    isOvertimeEligible,
    normalMultiplier,
    weekendMultiplier,
    dailyThreshold,
    calcBase,
  ])

  // Assignment Modal State
  const [isAssignModalOpen, setIsAssignModalOpen] = useState(false)
  const [assignPolicyId, setAssignPolicyId] = useState("")
  const [assignType, setAssignType] = useState<"employee" | "department">("employee")
  const [selectedEmpId, setSelectedEmpId] = useState("")
  const [selectedDeptId, setSelectedDeptId] = useState("")
  const [effectiveFrom, setEffectiveFrom] = useState(new Date().toISOString().split("T")[0])

  const createMutation = useCreateOvertimePolicy()
  const updateMutation = useUpdateOvertimePolicy()
  const deleteMutation = useDeleteOvertimePolicy()
  const assignEmpMutation = useAssignEmployeeOvertimePolicy()
  const assignDeptMutation = useAssignDepartmentOvertimePolicy()

  const openCreateModal = () => {
    setEditingPolicy(null)
    setName("")
    setDescription("")
    setIsOvertimeEligible(true)
    setOvertimeMode(OvertimeMode.PostApproval)
    setScopeType("company")
    setIsCompanyDefault(true)
    setTargetCategory("")
    setNormalMultiplier(1.5)
    setWeekendMultiplier(2.0)
    setHolidayMultiplier(2.0)
    setSpecialMultiplier(1.5)
    setDailyThreshold(30)
    setMinimumMinutes(15)
    setDailyCap(240)
    setMonthlyCap(3600)
    setRoundingMethod(OvertimeRoundingMethod.Nearest)
    setRoundingInterval(15)
    setCalcBase(OvertimeCalculationBase.BasicSalary)
    setShowAdvanced(false)
    setIsEditorOpen(true)
  }

  const openEditModal = (p: OvertimePolicy) => {
    setEditingPolicy(p)
    setName(p.name)
    setDescription(p.description || "")
    setIsOvertimeEligible(p.isOvertimeEligible)
    setOvertimeMode(p.overtimeMode)
    if (p.isCompanyDefault) {
      setScopeType("company")
    } else if (p.targetCategory) {
      setScopeType("category")
    } else {
      setScopeType("custom")
    }
    setNormalMultiplier(p.normalMultiplier)
    setWeekendMultiplier(p.weekendMultiplier)
    setHolidayMultiplier(p.holidayMultiplier)
    setSpecialMultiplier(p.specialMultiplier)
    setDailyThreshold(p.dailyOvertimeThresholdMinutes)
    setMinimumMinutes(p.minimumOvertimeMinutes)
    setDailyCap(p.dailyOvertimeCapMinutes)
    setMonthlyCap(p.monthlyOvertimeCapMinutes)
    setRoundingMethod(p.roundingMethod)
    setRoundingInterval(p.roundingIntervalMinutes || 15)
    setCalcBase(p.calculationBase)
    setIsCompanyDefault(p.isCompanyDefault)
    setTargetCategory(p.targetCategory || "")
    setShowAdvanced(false)
    setIsEditorOpen(true)
  }

  const handleSavePolicy = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!name.trim()) {
      toast.error("Policy name is required")
      return
    }

    // Validate duplicate category default
    if (scopeType === "category" && targetCategory.trim()) {
      const categoryTrimmed = targetCategory.trim()
      const existingCategoryPolicy = policies.find(
        (p) =>
          p.id !== editingPolicy?.id &&
          p.isActive &&
          p.targetCategory &&
          p.targetCategory.trim().toLowerCase() === categoryTrimmed.toLowerCase()
      )

      if (existingCategoryPolicy) {
        toast.error(
          `A policy named '${existingCategoryPolicy.name}' is already the default for ${categoryTrimmed}. To change the rules for ${categoryTrimmed}, please edit that existing policy, or choose a different category.`
        )
        return
      }
    }

    if (editingPolicy) {
      const payload: UpdateOvertimePolicyRequest = {
        name: name.trim(),
        description: description.trim() || undefined,
        isOvertimeEligible,
        overtimeMode,
        normalMultiplier,
        weekendMultiplier,
        holidayMultiplier,
        specialMultiplier,
        dailyOvertimeThresholdMinutes: dailyThreshold,
        minimumOvertimeMinutes: minimumMinutes,
        dailyOvertimeCapMinutes: dailyCap,
        monthlyOvertimeCapMinutes: monthlyCap,
        roundingMethod,
        roundingIntervalMinutes: roundingInterval,
        calculationBase: calcBase,
        defaultCompensationType: OvertimeCompensationType.Monetary,
        requireSupervisorApproval: true,
        countRosterShiftAsPreAuthorized: true,
        isActive: editingPolicy.isActive,
        isCompanyDefault,
        targetCategory: targetCategory.trim() || undefined,
      }
      try {
        await updateMutation.mutateAsync({ id: editingPolicy.id, data: payload })
        setIsEditorOpen(false)
      } catch {}
    } else {
      const payload: CreateOvertimePolicyRequest = {
        name: name.trim(),
        description: description.trim() || undefined,
        isOvertimeEligible,
        overtimeMode,
        normalMultiplier,
        weekendMultiplier,
        holidayMultiplier,
        specialMultiplier,
        dailyOvertimeThresholdMinutes: dailyThreshold,
        minimumOvertimeMinutes: minimumMinutes,
        dailyOvertimeCapMinutes: dailyCap,
        monthlyOvertimeCapMinutes: monthlyCap,
        roundingMethod,
        roundingIntervalMinutes: roundingInterval,
        calculationBase: calcBase,
        defaultCompensationType: OvertimeCompensationType.Monetary,
        requireSupervisorApproval: true,
        countRosterShiftAsPreAuthorized: true,
        isCompanyDefault,
        targetCategory: targetCategory.trim() || undefined,
      }
      try {
        await createMutation.mutateAsync(payload)
        setIsEditorOpen(false)
      } catch {}
    }
  }

  const handleDeletePolicy = async (p: OvertimePolicy) => {
    if (confirm(`Are you sure you want to delete policy "${p.name}"?`)) {
      try {
        await deleteMutation.mutateAsync(p.id)
      } catch {}
    }
  }

  const handleAssignSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!assignPolicyId) {
      toast.error("Please select a policy")
      return
    }

    if (assignType === "employee") {
      if (!selectedEmpId) {
        toast.error("Please select an employee")
        return
      }
      try {
        await assignEmpMutation.mutateAsync({
          employeeId: selectedEmpId,
          overtimePolicyId: assignPolicyId,
          effectiveFrom,
        })
        setIsAssignModalOpen(false)
      } catch {}
    } else {
      if (!selectedDeptId) {
        toast.error("Please select a department")
        return
      }
      try {
        await assignDeptMutation.mutateAsync({
          departmentId: selectedDeptId,
          policyId: assignPolicyId,
        })
        setIsAssignModalOpen(false)
      } catch {}
    }
  }

  const getModeBadge = (mode: OvertimeMode, eligible: boolean) => {
    if (!eligible || mode === OvertimeMode.None) {
      return (
        <span className="inline-flex items-center px-2 py-0.5 rounded-full text-[11px] font-semibold bg-muted text-muted-foreground border border-border">
          None (Ineligible)
        </span>
      )
    }
    switch (mode) {
      case OvertimeMode.Auto:
        return (
          <span className="inline-flex items-center px-2 py-0.5 rounded-full text-[11px] font-semibold bg-emerald-500/15 text-emerald-700 dark:text-emerald-400 border border-emerald-500/30">
            Auto-Approved
          </span>
        )
      case OvertimeMode.PostApproval:
        return (
          <span className="inline-flex items-center px-2 py-0.5 rounded-full text-[11px] font-semibold bg-amber-500/15 text-amber-700 dark:text-amber-400 border border-amber-500/30">
            Post-Approval
          </span>
        )
      case OvertimeMode.PreApprovalOnly:
        return (
          <span className="inline-flex items-center px-2 py-0.5 rounded-full text-[11px] font-semibold bg-blue-500/15 text-blue-700 dark:text-blue-400 border border-blue-500/30">
            Pre-Approval Only
          </span>
        )
      default:
        return null
    }
  }

  return (
    <div className="space-y-6">
      {/* Header & Controls */}
      <div className="flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4 p-4 rounded-xl border border-border bg-card shadow-xs">
        <div>
          <div className="flex items-center gap-2">
            <span className="p-1.5 rounded-lg bg-primary/10 text-primary">
              <Settings2 className="w-5 h-5" />
            </span>
            <h2 className="text-base font-semibold text-foreground">Overtime Policies</h2>
          </div>
          <p className="text-xs text-muted-foreground mt-0.5">
            Configure rates, thresholds, caps, and approval workflows. Resolution precedence:{" "}
            <span className="font-medium text-foreground">Employee → Department → Category → Company Default</span>.
          </p>
        </div>

        <div className="flex items-center gap-2 w-full sm:w-auto">
          <button
            onClick={() => {
              if (policies.length > 0) setAssignPolicyId(policies[0].id)
              setIsAssignModalOpen(true)
            }}
            className="flex-1 sm:flex-none px-3.5 py-1.5 text-xs font-medium rounded-lg border border-border bg-background text-foreground hover:bg-muted transition-colors flex items-center justify-center gap-1.5 cursor-pointer shadow-xs"
          >
            <UserCheck className="w-3.5 h-3.5 text-primary" />
            Assign Policy
          </button>

          <button
            onClick={openCreateModal}
            className="flex-1 sm:flex-none px-3.5 py-1.5 text-xs font-medium rounded-lg bg-primary text-primary-foreground hover:bg-primary/90 transition-colors flex items-center justify-center gap-1.5 cursor-pointer shadow-xs"
          >
            <Plus className="w-3.5 h-3.5" />
            New Policy
          </button>
        </div>
      </div>

      {/* Policy Cards Grid */}
      <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
        {isLoading ? (
          <div className="col-span-full py-12 text-center text-muted-foreground">
            <Clock className="w-6 h-6 animate-spin mx-auto mb-2 opacity-40" />
            Loading overtime policies...
          </div>
        ) : policies.length === 0 ? (
          <div className="col-span-full p-8 text-center border border-dashed border-border rounded-xl bg-muted/10">
            <AlertCircle className="w-8 h-8 text-muted-foreground mx-auto mb-2 opacity-40" />
            <p className="font-medium text-foreground">No overtime policies configured</p>
            <p className="text-xs text-muted-foreground mt-0.5">
              Click &quot;New Policy&quot; above to create your first overtime policy.
            </p>
          </div>
        ) : (
          policies.map((p) => (
            <div
              key={p.id}
              className={`p-5 rounded-xl border bg-card shadow-xs flex flex-col justify-between transition-all hover:shadow-md ${
                p.isCompanyDefault ? "border-primary/40 ring-1 ring-primary/20" : "border-border"
              }`}
            >
              <div className="space-y-3.5">
                {/* Header */}
                <div className="flex items-start justify-between gap-2">
                  <div>
                    <div className="flex items-center gap-2">
                      <h3 className="text-sm font-bold text-foreground">{p.name}</h3>
                      {p.isCompanyDefault && (
                        <span className="px-2 py-0.5 rounded-full text-[10px] font-bold bg-primary text-primary-foreground">
                          Default
                        </span>
                      )}
                      {p.targetCategory && (
                        <span className="px-2 py-0.5 rounded-full text-[10px] font-semibold bg-blue-50 text-blue-700 border border-blue-200">
                          Auto-Applied: {p.targetCategory}
                        </span>
                      )}
                    </div>
                    {p.description && (
                      <p className="text-xs text-muted-foreground mt-1 line-clamp-2">{p.description}</p>
                    )}
                  </div>

                  <div className="flex items-center gap-1">
                    <button
                      onClick={() => openEditModal(p)}
                      className="p-1.5 rounded-lg text-muted-foreground hover:text-foreground hover:bg-muted transition-colors cursor-pointer"
                      title="Edit Policy"
                    >
                      <Edit2 className="w-3.5 h-3.5" />
                    </button>
                    {!p.isCompanyDefault && (
                      <button
                        onClick={() => handleDeletePolicy(p)}
                        className="p-1.5 rounded-lg text-muted-foreground hover:text-rose-600 hover:bg-rose-500/10 transition-colors cursor-pointer"
                        title="Delete Policy"
                      >
                        <Trash2 className="w-3.5 h-3.5" />
                      </button>
                    )}
                  </div>
                </div>

                {/* Mode & Eligibility */}
                <div>{getModeBadge(p.overtimeMode, p.isOvertimeEligible)}</div>

                {/* Day-Type Multiplier Matrix */}
                <div className="grid grid-cols-2 gap-2 text-xs">
                  <div className="p-2 rounded-lg bg-muted/30 border border-border">
                    <span className="text-[11px] text-muted-foreground block">Normal Workday</span>
                    <span className="font-mono font-bold text-foreground text-sm">{p.normalMultiplier}x</span>
                  </div>
                  <div className="p-2 rounded-lg bg-muted/30 border border-border">
                    <span className="text-[11px] text-muted-foreground block">Weekly Off / Sunday</span>
                    <span className="font-mono font-bold text-foreground text-sm">{p.weekendMultiplier}x</span>
                  </div>
                  <div className="p-2 rounded-lg bg-muted/30 border border-border">
                    <span className="text-[11px] text-muted-foreground block">Public Holiday</span>
                    <span className="font-mono font-bold text-foreground text-sm">{p.holidayMultiplier}x</span>
                  </div>
                  <div className="p-2 rounded-lg bg-muted/30 border border-border">
                    <span className="text-[11px] text-muted-foreground block">Special Shift</span>
                    <span className="font-mono font-bold text-foreground text-sm">{p.specialMultiplier}x</span>
                  </div>
                </div>

                {/* Rules & Caps Details */}
                <div className="text-xs text-muted-foreground space-y-1 pt-1 border-t border-border">
                  <div className="flex justify-between">
                    <span>Threshold before OT:</span>
                    <span className="font-mono text-foreground">{p.dailyOvertimeThresholdMinutes} mins</span>
                  </div>
                  <div className="flex justify-between">
                    <span>Daily Cap:</span>
                    <span className="font-mono text-foreground">
                      {p.dailyOvertimeCapMinutes ? `${(p.dailyOvertimeCapMinutes / 60).toFixed(1)} hrs` : "No Cap"}
                    </span>
                  </div>
                  <div className="flex justify-between">
                    <span>Monthly Cap:</span>
                    <span className="font-mono text-foreground">
                      {p.monthlyOvertimeCapMinutes ? `${(p.monthlyOvertimeCapMinutes / 60).toFixed(1)} hrs` : "No Cap"}
                    </span>
                  </div>
                  <div className="flex justify-between">
                    <span>Calculation Base:</span>
                    <span className="text-foreground">
                      {p.calculationBase === OvertimeCalculationBase.BasicSalary ? "Basic Salary" : "Gross Salary"}
                    </span>
                  </div>
                </div>
              </div>

              {/* Bottom Quick Action */}
              <div className="pt-4 mt-4 border-t border-border flex items-center justify-between">
                <span className="text-[11px] text-muted-foreground font-medium">
                  {p.isCompanyDefault
                    ? "Company Baseline Default"
                    : p.targetCategory
                    ? `Default for ${p.targetCategory}`
                    : p.isActive
                    ? "Custom Policy"
                    : "Inactive"}
                </span>
                <button
                  onClick={() => {
                    setAssignPolicyId(p.id)
                    setIsAssignModalOpen(true)
                  }}
                  className="text-xs text-primary font-medium hover:underline cursor-pointer flex items-center gap-1"
                  title="Assign to specific employee or department as a custom override"
                >
                  <UserCheck className="w-3.5 h-3.5" />
                  <span>{p.isCompanyDefault || p.targetCategory ? "Add Override..." : "Assign..."}</span>
                </button>
              </div>
            </div>
          ))
        )}
      </div>

      {/* Policy Create / Edit Modal */}
      {isEditorOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 backdrop-blur-xs p-4 animate-in fade-in duration-150">
          <div className="relative w-full max-w-2xl bg-card border border-border rounded-xl shadow-2xl overflow-hidden flex flex-col max-h-[92vh]">
            <div className="flex items-center justify-between px-6 py-4 border-b border-border bg-muted/40">
              <div className="flex items-center gap-2">
                <span className="p-1.5 rounded-lg bg-primary/10 text-primary">
                  <Settings2 className="w-5 h-5" />
                </span>
                <h2 className="text-base font-semibold text-foreground">
                  {editingPolicy ? "Edit Overtime Policy" : "Create New Overtime Policy"}
                </h2>
              </div>
              <button
                onClick={() => setIsEditorOpen(false)}
                className="p-1.5 rounded-lg text-muted-foreground hover:text-foreground cursor-pointer"
              >
                <X className="w-5 h-5" />
              </button>
            </div>

            <form onSubmit={handleSavePolicy} className="p-6 overflow-y-auto space-y-5">
              {/* Quick-Start Templates */}
              <div className="bg-muted/40 p-3.5 rounded-xl border border-border/80">
                <div className="text-[11px] font-semibold text-muted-foreground uppercase tracking-wider mb-2 flex items-center gap-1.5">
                  <Sparkles className="w-3.5 h-3.5 text-primary" />
                  <span>Quick-Start Templates (Click to Auto-fill)</span>
                </div>
                <div className="flex flex-wrap gap-2">
                  <button
                    type="button"
                    onClick={() => applyPreset("factory")}
                    className="px-2.5 py-1.5 text-xs rounded-lg border border-border bg-background hover:bg-primary/10 hover:border-primary/40 text-foreground transition-all flex items-center gap-1.5 cursor-pointer shadow-2xs"
                  >
                    <span>🏭</span>
                    <span className="font-semibold">Factory Labor</span>
                    <span className="text-[10px] text-muted-foreground">(1.5x • HR Queue)</span>
                  </button>
                  <button
                    type="button"
                    onClick={() => applyPreset("exempt")}
                    className="px-2.5 py-1.5 text-xs rounded-lg border border-border bg-background hover:bg-rose-50 hover:border-rose-300 text-foreground transition-all flex items-center gap-1.5 cursor-pointer shadow-2xs"
                  >
                    <span>👔</span>
                    <span className="font-semibold">Office & Executives</span>
                    <span className="text-[10px] text-rose-600 font-bold">(No Overtime)</span>
                  </button>
                  <button
                    type="button"
                    onClick={() => applyPreset("companyDefault")}
                    className="px-2.5 py-1.5 text-xs rounded-lg border border-border bg-background hover:bg-blue-50 hover:border-blue-300 text-foreground transition-all flex items-center gap-1.5 cursor-pointer shadow-2xs"
                  >
                    <span>🏢</span>
                    <span className="font-semibold">Company Baseline</span>
                    <span className="text-[10px] text-blue-600 font-bold">(Standard Default)</span>
                  </button>
                </div>
              </div>

              {/* 1. Scope: Who does this policy apply to? */}
              <div className="space-y-3">
                <div className="flex items-center justify-between">
                  <h3 className="text-xs font-bold text-foreground uppercase tracking-wider flex items-center gap-1.5">
                    <Building2 className="w-4 h-4 text-primary" />
                    <span>1. Who does this policy apply to?</span>
                  </h3>
                  <span className="text-[11px] text-muted-foreground">Select policy scope</span>
                </div>

                <div className="grid grid-cols-1 sm:grid-cols-3 gap-2.5">
                  {/* Option 1: Entire Company */}
                  <button
                    type="button"
                    onClick={() => {
                      setScopeType("company")
                      setIsCompanyDefault(true)
                      setTargetCategory("")
                    }}
                    className={`p-3 text-left rounded-xl border transition-all cursor-pointer ${
                      scopeType === "company"
                        ? "border-primary bg-primary/5 ring-2 ring-primary/20 shadow-xs"
                        : "border-border bg-card hover:bg-muted/50"
                    }`}
                  >
                    <div className="flex items-center justify-between mb-1">
                      <Building2 className={`w-4 h-4 ${scopeType === "company" ? "text-primary" : "text-muted-foreground"}`} />
                      {scopeType === "company" && (
                        <span className="w-2 h-2 rounded-full bg-primary" />
                      )}
                    </div>
                    <div className="text-xs font-semibold text-foreground">Entire Company</div>
                    <p className="text-[11px] text-muted-foreground mt-0.5 leading-snug">
                      Standard default for all staff without a custom policy.
                    </p>
                  </button>

                  {/* Option 2: Specific Category */}
                  <button
                    type="button"
                    onClick={() => {
                      setScopeType("category")
                      setIsCompanyDefault(false)
                      if (!targetCategory) setTargetCategory("Salaries Labor")
                    }}
                    className={`p-3 text-left rounded-xl border transition-all cursor-pointer ${
                      scopeType === "category"
                        ? "border-primary bg-primary/5 ring-2 ring-primary/20 shadow-xs"
                        : "border-border bg-card hover:bg-muted/50"
                    }`}
                  >
                    <div className="flex items-center justify-between mb-1">
                      <Users className={`w-4 h-4 ${scopeType === "category" ? "text-primary" : "text-muted-foreground"}`} />
                      {scopeType === "category" && (
                        <span className="w-2 h-2 rounded-full bg-primary" />
                      )}
                    </div>
                    <div className="text-xs font-semibold text-foreground">Staff Category</div>
                    <p className="text-[11px] text-muted-foreground mt-0.5 leading-snug">
                      Applies automatically to everyone in a staff category.
                    </p>
                  </button>

                  {/* Option 3: Custom Assignment */}
                  <button
                    type="button"
                    onClick={() => {
                      setScopeType("custom")
                      setIsCompanyDefault(false)
                      setTargetCategory("")
                    }}
                    className={`p-3 text-left rounded-xl border transition-all cursor-pointer ${
                      scopeType === "custom"
                        ? "border-primary bg-primary/5 ring-2 ring-primary/20 shadow-xs"
                        : "border-border bg-card hover:bg-muted/50"
                    }`}
                  >
                    <div className="flex items-center justify-between mb-1">
                      <UserCheck className={`w-4 h-4 ${scopeType === "custom" ? "text-primary" : "text-muted-foreground"}`} />
                      {scopeType === "custom" && (
                        <span className="w-2 h-2 rounded-full bg-primary" />
                      )}
                    </div>
                    <div className="text-xs font-semibold text-foreground">Custom / Assigned</div>
                    <p className="text-[11px] text-muted-foreground mt-0.5 leading-snug">
                      Assigned specifically to selected teams or individuals.
                    </p>
                  </button>
                </div>

                {/* Category Dropdown (if Category chosen) */}
                {scopeType === "category" && (
                  <div className="p-3 rounded-xl border border-primary/30 bg-primary/5 animate-in fade-in duration-150">
                    <label className="text-xs font-semibold text-foreground block mb-1">
                      Select Staff Category *
                    </label>
                    <select
                      value={targetCategory}
                      onChange={(e) => setTargetCategory(e.target.value)}
                      className="w-full px-3 py-1.5 text-xs rounded-lg border border-border bg-background text-foreground font-medium"
                      required
                    >
                      <option value="">Select a category...</option>
                      {availableCategories.map((c) => (
                        <option key={c} value={c}>
                          {c}
                        </option>
                      ))}
                    </select>
                    <p className="text-[11px] text-muted-foreground mt-1">
                      Employees classified as <strong>{targetCategory || 'this category'}</strong> across all departments will automatically follow this policy.
                    </p>
                  </div>
                )}
              </div>

              {/* Policy Name & Description */}
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 pt-3 border-t border-border">
                <div>
                  <label className="text-xs font-medium text-foreground block mb-1">
                    Policy Name *
                  </label>
                  <input
                    type="text"
                    placeholder="e.g. Factory Staff Overtime Policy"
                    value={name}
                    onChange={(e) => setName(e.target.value)}
                    className="w-full px-3 py-1.5 text-xs rounded-lg border border-border bg-background text-foreground focus:outline-hidden focus:ring-2 focus:ring-primary/20"
                    required
                  />
                </div>

                <div>
                  <label className="text-xs font-medium text-foreground block mb-1">
                    Description / Purpose
                  </label>
                  <input
                    type="text"
                    placeholder="e.g. Standard 1.5x overtime for factory workers"
                    value={description}
                    onChange={(e) => setDescription(e.target.value)}
                    className="w-full px-3 py-1.5 text-xs rounded-lg border border-border bg-background text-foreground focus:outline-hidden focus:ring-2 focus:ring-primary/20"
                  />
                </div>
              </div>

              {/* 2. Overtime Mode: Approval Flow */}
              <div className="space-y-3 pt-3 border-t border-border">
                <div className="flex items-center justify-between">
                  <h3 className="text-xs font-bold text-foreground uppercase tracking-wider flex items-center gap-1.5">
                    <ShieldCheck className="w-4 h-4 text-primary" />
                    <span>2. Overtime Eligibility & Approval Flow</span>
                  </h3>
                  <span className="text-[11px] text-muted-foreground">Select how overtime is handled</span>
                </div>

                <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
                  {/* Mode 1: PostApproval */}
                  <button
                    type="button"
                    onClick={() => {
                      setOvertimeMode(OvertimeMode.PostApproval)
                      setIsOvertimeEligible(true)
                    }}
                    className={`p-3 text-left rounded-xl border transition-all cursor-pointer ${
                      overtimeMode === OvertimeMode.PostApproval && isOvertimeEligible
                        ? "border-primary bg-primary/5 ring-2 ring-primary/20 shadow-xs"
                        : "border-border bg-card hover:bg-muted/50"
                    }`}
                  >
                    <div className="flex items-center justify-between mb-1">
                      <div className="flex items-center gap-1.5">
                        <ShieldCheck className="w-4 h-4 text-primary" />
                        <span className="text-xs font-bold text-foreground">HR Approval Queue</span>
                      </div>
                      <span className="text-[10px] font-bold px-1.5 py-0.5 rounded-full bg-emerald-100 text-emerald-800">
                        Recommended
                      </span>
                    </div>
                    <p className="text-[11px] text-muted-foreground leading-snug">
                      Employee works extra &rarr; enters the HR Overtime Queue for review and minute approval before payroll.
                    </p>
                  </button>

                  {/* Mode 2: Auto */}
                  <button
                    type="button"
                    onClick={() => {
                      setOvertimeMode(OvertimeMode.Auto)
                      setIsOvertimeEligible(true)
                    }}
                    className={`p-3 text-left rounded-xl border transition-all cursor-pointer ${
                      overtimeMode === OvertimeMode.Auto && isOvertimeEligible
                        ? "border-primary bg-primary/5 ring-2 ring-primary/20 shadow-xs"
                        : "border-border bg-card hover:bg-muted/50"
                    }`}
                  >
                    <div className="flex items-center justify-between mb-1">
                      <div className="flex items-center gap-1.5">
                        <Zap className="w-4 h-4 text-blue-600" />
                        <span className="text-xs font-bold text-foreground">Automatic Approval</span>
                      </div>
                      <span className="text-[10px] font-bold px-1.5 py-0.5 rounded-full bg-blue-100 text-blue-800">
                        Auto
                      </span>
                    </div>
                    <p className="text-[11px] text-muted-foreground leading-snug">
                      Overtime beyond threshold is automatically approved and included in payroll without manual intervention.
                    </p>
                  </button>

                  {/* Mode 3: PreApprovalOnly */}
                  <button
                    type="button"
                    onClick={() => {
                      setOvertimeMode(OvertimeMode.PreApprovalOnly)
                      setIsOvertimeEligible(true)
                    }}
                    className={`p-3 text-left rounded-xl border transition-all cursor-pointer ${
                      overtimeMode === OvertimeMode.PreApprovalOnly && isOvertimeEligible
                        ? "border-primary bg-primary/5 ring-2 ring-primary/20 shadow-xs"
                        : "border-border bg-card hover:bg-muted/50"
                    }`}
                  >
                    <div className="flex items-center justify-between mb-1">
                      <div className="flex items-center gap-1.5">
                        <Clock className="w-4 h-4 text-amber-600" />
                        <span className="text-xs font-bold text-foreground">Pre-Authorization Required</span>
                      </div>
                      <span className="text-[10px] font-bold px-1.5 py-0.5 rounded-full bg-amber-100 text-amber-800">
                        Prior Auth
                      </span>
                    </div>
                    <p className="text-[11px] text-muted-foreground leading-snug">
                      Must have prior approved authorization window. Any unapproved extra minutes worked are not paid.
                    </p>
                  </button>

                  {/* Mode 4: None */}
                  <button
                    type="button"
                    onClick={() => {
                      setOvertimeMode(OvertimeMode.None)
                      setIsOvertimeEligible(false)
                    }}
                    className={`p-3 text-left rounded-xl border transition-all cursor-pointer ${
                      overtimeMode === OvertimeMode.None || !isOvertimeEligible
                        ? "border-rose-400 bg-rose-50/50 ring-2 ring-rose-200 shadow-xs"
                        : "border-border bg-card hover:bg-muted/50"
                    }`}
                  >
                    <div className="flex items-center justify-between mb-1">
                      <div className="flex items-center gap-1.5">
                        <XCircle className="w-4 h-4 text-rose-600" />
                        <span className="text-xs font-bold text-rose-950">No Overtime (Exempt)</span>
                      </div>
                      <span className="text-[10px] font-bold px-1.5 py-0.5 rounded-full bg-rose-100 text-rose-800">
                        Disabled
                      </span>
                    </div>
                    <p className="text-[11px] text-muted-foreground leading-snug">
                      Overtime pay is turned off completely (ideal for monthly salaried office staff, managers, and executives).
                    </p>
                  </button>
                </div>
              </div>

              {/* 3. Day-Type Multipliers (Only if eligible) */}
              {isOvertimeEligible && overtimeMode !== OvertimeMode.None && (
                <div className="space-y-3 pt-3 border-t border-border animate-in fade-in duration-150">
                  <div className="flex items-center justify-between">
                    <h3 className="text-xs font-bold text-foreground uppercase tracking-wider flex items-center gap-1.5">
                      <span>3. Day-Type Pay Multipliers</span>
                    </h3>
                    <span className="text-[11px] text-muted-foreground">Standard rate multipliers</span>
                  </div>

                  <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
                    <div className="p-2.5 rounded-xl border border-border bg-card shadow-2xs">
                      <label className="text-xs font-semibold text-foreground block mb-0.5">
                        Normal Day
                      </label>
                      <span className="text-[10px] text-muted-foreground block mb-1.5">1h = 1.5h pay</span>
                      <div className="flex items-center gap-1">
                        <input
                          type="number"
                          step="0.05"
                          min="1.0"
                          value={normalMultiplier}
                          onChange={(e) => setNormalMultiplier(parseFloat(e.target.value) || 1.0)}
                          className="w-full px-2.5 py-1 text-xs font-mono font-bold rounded-lg border border-border bg-background text-foreground text-center"
                        />
                        <span className="text-xs font-bold text-muted-foreground">x</span>
                      </div>
                    </div>

                    <div className="p-2.5 rounded-xl border border-border bg-card shadow-2xs">
                      <label className="text-xs font-semibold text-foreground block mb-0.5">
                        Weekend / Sun
                      </label>
                      <span className="text-[10px] text-emerald-600 font-medium block mb-1.5">Double pay</span>
                      <div className="flex items-center gap-1">
                        <input
                          type="number"
                          step="0.05"
                          min="1.0"
                          value={weekendMultiplier}
                          onChange={(e) => setWeekendMultiplier(parseFloat(e.target.value) || 1.0)}
                          className="w-full px-2.5 py-1 text-xs font-mono font-bold rounded-lg border border-border bg-background text-foreground text-center"
                        />
                        <span className="text-xs font-bold text-muted-foreground">x</span>
                      </div>
                    </div>

                    <div className="p-2.5 rounded-xl border border-border bg-card shadow-2xs">
                      <label className="text-xs font-semibold text-foreground block mb-0.5">
                        Public Holiday
                      </label>
                      <span className="text-[10px] text-emerald-600 font-medium block mb-1.5">Double pay</span>
                      <div className="flex items-center gap-1">
                        <input
                          type="number"
                          step="0.05"
                          min="1.0"
                          value={holidayMultiplier}
                          onChange={(e) => setHolidayMultiplier(parseFloat(e.target.value) || 1.0)}
                          className="w-full px-2.5 py-1 text-xs font-mono font-bold rounded-lg border border-border bg-background text-foreground text-center"
                        />
                        <span className="text-xs font-bold text-muted-foreground">x</span>
                      </div>
                    </div>

                    <div className="p-2.5 rounded-xl border border-border bg-card shadow-2xs">
                      <label className="text-xs font-semibold text-foreground block mb-0.5">
                        Special Shift
                      </label>
                      <span className="text-[10px] text-muted-foreground block mb-1.5">Custom shift</span>
                      <div className="flex items-center gap-1">
                        <input
                          type="number"
                          step="0.05"
                          min="1.0"
                          value={specialMultiplier}
                          onChange={(e) => setSpecialMultiplier(parseFloat(e.target.value) || 1.0)}
                          className="w-full px-2.5 py-1 text-xs font-mono font-bold rounded-lg border border-border bg-background text-foreground text-center"
                        />
                        <span className="text-xs font-bold text-muted-foreground">x</span>
                      </div>
                    </div>
                  </div>
                </div>
              )}

              {/* 4. Advanced Limits, Thresholds & Basis Accordion */}
              {isOvertimeEligible && overtimeMode !== OvertimeMode.None && (
                <div className="pt-2 border-t border-border">
                  <button
                    type="button"
                    onClick={() => setShowAdvanced(!showAdvanced)}
                    className="flex items-center justify-between w-full py-1.5 text-xs font-semibold text-muted-foreground hover:text-foreground cursor-pointer"
                  >
                    <span className="flex items-center gap-1.5">
                      <Settings2 className="w-3.5 h-3.5" />
                      <span>Thresholds, Rounding & Maximum Limits (Advanced)</span>
                    </span>
                    {showAdvanced ? <ChevronUp className="w-4 h-4" /> : <ChevronDown className="w-4 h-4" />}
                  </button>

                  {showAdvanced && (
                    <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 pt-3 animate-in fade-in duration-150">
                      <div>
                        <label className="text-xs font-medium text-foreground block mb-1">
                          Grace Threshold (mins)
                        </label>
                        <input
                          type="number"
                          step="5"
                          min="0"
                          value={dailyThreshold}
                          onChange={(e) => setDailyThreshold(parseInt(e.target.value) || 0)}
                          className="w-full px-3 py-1.5 text-xs font-mono rounded-lg border border-border bg-background text-foreground"
                        />
                        <span className="text-[10px] text-muted-foreground">Must work &gt; 30m before OT counts</span>
                      </div>

                      <div>
                        <label className="text-xs font-medium text-foreground block mb-1">
                          Rounding Method
                        </label>
                        <select
                          value={roundingMethod}
                          onChange={(e) => setRoundingMethod(parseInt(e.target.value) as OvertimeRoundingMethod)}
                          className="w-full px-3 py-1.5 text-xs rounded-lg border border-border bg-background text-foreground"
                        >
                          <option value={OvertimeRoundingMethod.Nearest}>Nearest 15 minutes</option>
                          <option value={OvertimeRoundingMethod.RoundDown}>Floor (Round down)</option>
                          <option value={OvertimeRoundingMethod.RoundUp}>Ceiling (Round up)</option>
                          <option value={OvertimeRoundingMethod.None}>Exact minutes</option>
                        </select>
                      </div>

                      <div>
                        <label className="text-xs font-medium text-foreground block mb-1">
                          Hourly Rate Basis
                        </label>
                        <select
                          value={calcBase}
                          onChange={(e) => setCalcBase(parseInt(e.target.value) as OvertimeCalculationBase)}
                          className="w-full px-3 py-1.5 text-xs rounded-lg border border-border bg-background text-foreground"
                        >
                          <option value={OvertimeCalculationBase.BasicSalary}>Basic Monthly Salary</option>
                          <option value={OvertimeCalculationBase.GrossSalary}>Gross Monthly Salary</option>
                        </select>
                      </div>

                      <div>
                        <label className="text-xs font-medium text-foreground block mb-1">
                          Max Daily Cap (minutes)
                        </label>
                        <input
                          type="number"
                          step="30"
                          min="0"
                          value={dailyCap || ""}
                          onChange={(e) => setDailyCap(e.target.value ? parseInt(e.target.value) : undefined)}
                          placeholder="e.g. 240 (4 hours)"
                          className="w-full px-3 py-1.5 text-xs font-mono rounded-lg border border-border bg-background text-foreground"
                        />
                      </div>

                      <div>
                        <label className="text-xs font-medium text-foreground block mb-1">
                          Max Monthly Cap (minutes)
                        </label>
                        <input
                          type="number"
                          step="60"
                          min="0"
                          value={monthlyCap || ""}
                          onChange={(e) => setMonthlyCap(e.target.value ? parseInt(e.target.value) : undefined)}
                          placeholder="e.g. 3600 (60 hours)"
                          className="w-full px-3 py-1.5 text-xs font-mono rounded-lg border border-border bg-background text-foreground"
                        />
                      </div>
                    </div>
                  )}
                </div>
              )}

              {/* Live Plain-English Summary Preview */}
              <div className="p-3.5 rounded-xl border border-blue-200 bg-blue-50/70 text-blue-950 flex items-start gap-2.5 shadow-2xs">
                <Sparkles className="w-4 h-4 text-blue-600 mt-0.5 shrink-0" />
                <div>
                  <div className="text-[11px] font-bold text-blue-900 uppercase tracking-wider">
                    What this policy will do:
                  </div>
                  <p className="text-xs text-blue-950 mt-0.5 leading-relaxed">
                    {summaryText}
                  </p>
                </div>
              </div>

              {/* Form Action Buttons */}
              <div className="flex items-center justify-end gap-2 pt-4 border-t border-border">
                <button
                  type="button"
                  onClick={() => setIsEditorOpen(false)}
                  className="px-3.5 py-1.5 text-xs font-medium rounded-lg border border-border text-foreground hover:bg-muted cursor-pointer"
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={createMutation.isPending || updateMutation.isPending}
                  className="px-4 py-1.5 text-xs font-semibold rounded-lg bg-primary text-primary-foreground hover:bg-primary/90 cursor-pointer shadow-xs"
                >
                  {createMutation.isPending || updateMutation.isPending ? "Saving..." : "Save Policy"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Policy Assignment Modal */}
      {isAssignModalOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 backdrop-blur-xs p-4 animate-in fade-in duration-150">
          <div className="w-full max-w-md bg-card border border-border rounded-xl shadow-2xl p-6 space-y-4">
            <div className="flex items-center justify-between border-b border-border pb-3">
              <div>
                <h3 className="text-base font-semibold text-foreground flex items-center gap-1.5">
                  <UserCheck className="w-5 h-5 text-primary" /> Assign Overtime Policy
                </h3>
                <p className="text-xs text-muted-foreground">
                  Attach an overtime policy to an individual employee or whole department.
                </p>
              </div>
              <button
                onClick={() => setIsAssignModalOpen(false)}
                className="p-1 rounded-md text-muted-foreground hover:text-foreground cursor-pointer"
              >
                <X className="w-4 h-4" />
              </button>
            </div>

            <form onSubmit={handleAssignSubmit} className="space-y-4">
              {/* Policy Select */}
              <div>
                <label className="text-xs font-medium text-foreground block mb-1">
                  Select Policy *
                </label>
                <select
                  value={assignPolicyId}
                  onChange={(e) => setAssignPolicyId(e.target.value)}
                  className="w-full px-3 py-2 text-xs rounded-lg border border-border bg-background text-foreground"
                  required
                >
                  <option value="">Select policy...</option>
                  {policies.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.name} ({p.normalMultiplier}x) {p.isCompanyDefault ? "• Default" : ""}
                    </option>
                  ))}
                </select>
              </div>

              {/* Assignment Scope */}
              <div>
                <label className="text-xs font-medium text-foreground block mb-1">
                  Assignment Level *
                </label>
                <div className="grid grid-cols-2 p-1 bg-muted/40 rounded-lg border border-border">
                  <button
                    type="button"
                    onClick={() => setAssignType("employee")}
                    className={`py-1.5 text-xs font-medium rounded-md transition-all cursor-pointer ${
                      assignType === "employee"
                        ? "bg-card text-foreground shadow-xs"
                        : "text-muted-foreground hover:text-foreground"
                    }`}
                  >
                    Employee (Top Precedence)
                  </button>
                  <button
                    type="button"
                    onClick={() => setAssignType("department")}
                    className={`py-1.5 text-xs font-medium rounded-md transition-all cursor-pointer ${
                      assignType === "department"
                        ? "bg-card text-foreground shadow-xs"
                        : "text-muted-foreground hover:text-foreground"
                    }`}
                  >
                    Department Default
                  </button>
                </div>
              </div>

              {/* Target Selector */}
              {assignType === "employee" ? (
                <div>
                  <label className="text-xs font-medium text-foreground block mb-1">
                    Employee *
                  </label>
                  <select
                    value={selectedEmpId}
                    onChange={(e) => setSelectedEmpId(e.target.value)}
                    className="w-full px-3 py-2 text-xs rounded-lg border border-border bg-background text-foreground"
                    required
                  >
                    <option value="">Select employee...</option>
                    {employees.map((e) => (
                      <option key={e.id} value={e.id}>
                        {e.fullName} ({e.code || "EMP"}) {e.departmentName ? `• ${e.departmentName}` : ""}
                      </option>
                    ))}
                  </select>
                </div>
              ) : (
                <div>
                  <label className="text-xs font-medium text-foreground block mb-1">
                    Department *
                  </label>
                  <select
                    value={selectedDeptId}
                    onChange={(e) => setSelectedDeptId(e.target.value)}
                    className="w-full px-3 py-2 text-xs rounded-lg border border-border bg-background text-foreground"
                    required
                  >
                    <option value="">Select department...</option>
                    {departments.map((d) => (
                      <option key={d.id} value={d.id}>
                        {d.name}
                      </option>
                    ))}
                  </select>
                </div>
              )}

              {/* Effective From Date */}
              {assignType === "employee" && (
                <div>
                  <label className="text-xs font-medium text-foreground block mb-1">
                    Effective From *
                  </label>
                  <input
                    type="date"
                    value={effectiveFrom}
                    onChange={(e) => setEffectiveFrom(e.target.value)}
                    className="w-full px-3 py-2 text-xs rounded-lg border border-border bg-background text-foreground"
                    required
                  />
                </div>
              )}

              <div className="flex items-center justify-end gap-2 pt-2 border-t border-border">
                <button
                  type="button"
                  onClick={() => setIsAssignModalOpen(false)}
                  className="px-3.5 py-1.5 text-xs font-medium rounded-lg border border-border text-foreground hover:bg-muted cursor-pointer"
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={assignEmpMutation.isPending || assignDeptMutation.isPending}
                  className="px-4 py-1.5 text-xs font-medium rounded-lg bg-primary text-primary-foreground hover:bg-primary/90 cursor-pointer"
                >
                  {assignEmpMutation.isPending || assignDeptMutation.isPending ? "Assigning..." : "Confirm Assignment"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  )
}
