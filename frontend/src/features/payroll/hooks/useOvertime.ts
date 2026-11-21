import { useQuery, useMutation, useQueryClient } from "@tanstack/react-query"
import { toast } from "sonner"
import {
  getAllOvertimePolicies,
  getOvertimePolicyById,
  createOvertimePolicy,
  updateOvertimePolicy,
  deleteOvertimePolicy,
  resolveOvertimePolicy,
  assignOvertimePolicyToEmployee,
  assignOvertimePolicyToDepartment,
  getOvertimeRequests,
  createPreApprovalRequest,
  approveOvertimeRequest,
  rejectOvertimeRequest,
  bulkApproveOvertimeRequests,
  bulkRejectOvertimeRequests,
  getOvertimeAdjustments,
  createOvertimeAdjustment,
  approveOvertimeAdjustment,
  rejectOvertimeAdjustment,
} from "@/api/overtime.api"
import type {
  CreateOvertimePolicyRequest,
  UpdateOvertimePolicyRequest,
  AssignEmployeeOvertimePolicyRequest,
  OvertimeRequestFilter,
  ApproveOvertimeRequest,
  RejectOvertimeRequest,
  BulkApproveOvertimeRequest,
  BulkRejectOvertimeRequest,
  CreatePreApprovalRequest,
  CreateOvertimeAdjustmentRequest,
} from "@/types/overtime.types"

export const OVERTIME_POLICIES_KEY = "overtime-policies"
export const OVERTIME_REQUESTS_KEY = "overtime-requests"
export const OVERTIME_ADJUSTMENTS_KEY = "overtime-adjustments"

// --- Overtime Policies Hooks ---

export function useOvertimePolicies() {
  return useQuery({
    queryKey: [OVERTIME_POLICIES_KEY],
    queryFn: getAllOvertimePolicies,
  })
}

export function useOvertimePolicy(id?: string) {
  return useQuery({
    queryKey: [OVERTIME_POLICIES_KEY, id],
    queryFn: () => getOvertimePolicyById(id!),
    enabled: Boolean(id),
  })
}

export function useResolveOvertimePolicy(employeeId?: string, workDate?: string) {
  return useQuery({
    queryKey: [OVERTIME_POLICIES_KEY, "resolve", employeeId, workDate],
    queryFn: () => resolveOvertimePolicy(employeeId!, workDate!),
    enabled: Boolean(employeeId && workDate),
  })
}

export function useCreateOvertimePolicy() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (data: CreateOvertimePolicyRequest) => createOvertimePolicy(data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [OVERTIME_POLICIES_KEY] })
      toast.success("Overtime policy created successfully")
    },
    onError: (err: any) => {
      toast.error(err.response?.data?.message || err.message || "Failed to create policy")
    },
  })
}

export function useUpdateOvertimePolicy() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: UpdateOvertimePolicyRequest }) =>
      updateOvertimePolicy(id, data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [OVERTIME_POLICIES_KEY] })
      toast.success("Overtime policy updated successfully")
    },
    onError: (err: any) => {
      toast.error(err.response?.data?.message || err.message || "Failed to update policy")
    },
  })
}

export function useDeleteOvertimePolicy() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => deleteOvertimePolicy(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [OVERTIME_POLICIES_KEY] })
      toast.success("Overtime policy deleted successfully")
    },
    onError: (err: any) => {
      toast.error(err.response?.data?.message || err.message || "Failed to delete policy")
    },
  })
}

export function useAssignEmployeeOvertimePolicy() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (data: AssignEmployeeOvertimePolicyRequest) => assignOvertimePolicyToEmployee(data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [OVERTIME_POLICIES_KEY] })
      toast.success("Policy assigned to employee successfully")
    },
    onError: (err: any) => {
      toast.error(err.response?.data?.message || err.message || "Failed to assign policy")
    },
  })
}

export function useAssignDepartmentOvertimePolicy() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ departmentId, policyId }: { departmentId: string; policyId?: string | null }) =>
      assignOvertimePolicyToDepartment(departmentId, policyId),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [OVERTIME_POLICIES_KEY] })
      toast.success("Department overtime policy updated successfully")
    },
    onError: (err: any) => {
      toast.error(err.response?.data?.message || err.message || "Failed to assign department policy")
    },
  })
}

// --- Overtime Requests & Approvals Hooks ---

export function useOvertimeRequests(filter: OvertimeRequestFilter) {
  return useQuery({
    queryKey: [OVERTIME_REQUESTS_KEY, filter],
    queryFn: () => getOvertimeRequests(filter),
  })
}

export function useCreatePreApproval() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (data: CreatePreApprovalRequest) => createPreApprovalRequest(data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [OVERTIME_REQUESTS_KEY] })
      toast.success("Pre-approved overtime registered successfully")
    },
    onError: (err: any) => {
      toast.error(err.response?.data?.message || err.message || "Failed to register pre-approval")
    },
  })
}

export function useApproveOvertimeRequest() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: ApproveOvertimeRequest }) =>
      approveOvertimeRequest(id, data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [OVERTIME_REQUESTS_KEY] })
      queryClient.invalidateQueries({ queryKey: ["attendance"] })
      toast.success("Overtime request approved")
    },
    onError: (err: any) => {
      toast.error(err.response?.data?.message || err.message || "Failed to approve request")
    },
  })
}

export function useRejectOvertimeRequest() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: RejectOvertimeRequest }) =>
      rejectOvertimeRequest(id, data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [OVERTIME_REQUESTS_KEY] })
      queryClient.invalidateQueries({ queryKey: ["attendance"] })
      toast.success("Overtime request rejected")
    },
    onError: (err: any) => {
      toast.error(err.response?.data?.message || err.message || "Failed to reject request")
    },
  })
}

export function useBulkApproveOvertimeRequests() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (data: BulkApproveOvertimeRequest) => bulkApproveOvertimeRequests(data),
    onSuccess: (count) => {
      queryClient.invalidateQueries({ queryKey: [OVERTIME_REQUESTS_KEY] })
      queryClient.invalidateQueries({ queryKey: ["attendance"] })
      toast.success(`Successfully approved ${count} overtime request(s)`)
    },
    onError: (err: any) => {
      toast.error(err.response?.data?.message || err.message || "Failed to bulk approve")
    },
  })
}

export function useBulkRejectOvertimeRequests() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (data: BulkRejectOvertimeRequest) => bulkRejectOvertimeRequests(data),
    onSuccess: (count) => {
      queryClient.invalidateQueries({ queryKey: [OVERTIME_REQUESTS_KEY] })
      queryClient.invalidateQueries({ queryKey: ["attendance"] })
      toast.success(`Successfully rejected ${count} overtime request(s)`)
    },
    onError: (err: any) => {
      toast.error(err.response?.data?.message || err.message || "Failed to bulk reject")
    },
  })
}

// --- Monthly Manual Overtime Adjustments Hooks ---

export function useOvertimeAdjustments(monthYear: string, employeeId?: string) {
  return useQuery({
    queryKey: [OVERTIME_ADJUSTMENTS_KEY, monthYear, employeeId],
    queryFn: () => getOvertimeAdjustments(monthYear, employeeId),
    enabled: Boolean(monthYear),
  })
}

export function useCreateOvertimeAdjustment() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (data: CreateOvertimeAdjustmentRequest) => createOvertimeAdjustment(data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [OVERTIME_ADJUSTMENTS_KEY] })
      queryClient.invalidateQueries({ queryKey: ["attendance"] })
      toast.success("Overtime adjustment recorded successfully")
    },
    onError: (err: any) => {
      toast.error(err.response?.data?.message || err.message || "Failed to create adjustment")
    },
  })
}

export function useApproveOvertimeAdjustment() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => approveOvertimeAdjustment(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [OVERTIME_ADJUSTMENTS_KEY] })
      queryClient.invalidateQueries({ queryKey: ["attendance"] })
      toast.success("Overtime adjustment approved")
    },
    onError: (err: any) => {
      toast.error(err.response?.data?.message || err.message || "Failed to approve adjustment")
    },
  })
}

export function useRejectOvertimeAdjustment() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, reason }: { id: string; reason: string }) =>
      rejectOvertimeAdjustment(id, reason),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [OVERTIME_ADJUSTMENTS_KEY] })
      queryClient.invalidateQueries({ queryKey: ["attendance"] })
      toast.success("Overtime adjustment rejected")
    },
    onError: (err: any) => {
      toast.error(err.response?.data?.message || err.message || "Failed to reject adjustment")
    },
  })
}
