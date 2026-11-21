import { describe, it, expect, afterEach, jest } from "@jest/globals"
import * as attendanceApi from "../../../api/attendance.api"
import api from "../../../api/axios"

jest.mock("../../../api/axios", () => ({
  __esModule: true,
  default: {
    get: jest.fn(),
    post: jest.fn(),
  },
}))

describe("Attendance Manual Corrections & Overrides API", () => {
  afterEach(() => {
    jest.clearAllMocks()
  })

  it("bulkUpsertAttendance calls canonical endpoint /api/v1/attendance/bulk-upsert", async () => {
    const mockPost = api.post as any
    mockPost.mockResolvedValueOnce({ data: { success: true, data: 5 } })

    const payload = {
      monthYear: "2026-08",
      overrideReason: "Management adjustment",
      items: [
        {
          employeeId: "emp-1",
          daysPresent: 24,
          absentDays: 2,
          lateMinutes: 15,
          overtimeMinutes: 60,
          overtimeHours: 1,
          nightShiftsCount: 0,
          rowVersion: "AQIDBA==",
        },
      ],
    }

    const count = await attendanceApi.bulkUpsertAttendance(payload)

    expect(mockPost).toHaveBeenCalledTimes(1)
    expect(mockPost).toHaveBeenCalledWith("/api/v1/attendance/bulk-upsert", payload)
    expect(count).toBe(5)
  })

  it("revertBiometric calls /api/v1/attendance/{id}/revert-biometric with selected fields", async () => {
    const mockPost = api.post as any
    mockPost.mockResolvedValueOnce({
      data: { success: true, data: { id: "sum-1", daysPresent: 20, isManualOverride: false } },
    })

    const req = { fields: ["DaysPresent"], rowVersion: "AQIDBA==" }
    const result = await attendanceApi.revertBiometric("sum-1", req)

    expect(mockPost).toHaveBeenCalledWith("/api/v1/attendance/sum-1/revert-biometric", req)
    expect(result.daysPresent).toBe(20)
    expect(result.isManualOverride).toBe(false)
  })

  it("forceRecalculate calls /api/v1/attendance/force-recalculate with CONFIRM text", async () => {
    const mockPost = api.post as any
    mockPost.mockResolvedValueOnce({ data: { success: true, data: true } })

    const req = {
      monthYear: "2026-08",
      confirmationText: "CONFIRM",
      reason: "Re-imported punch files from devices",
    }
    const result = await attendanceApi.forceRecalculate(req)

    expect(mockPost).toHaveBeenCalledWith("/api/v1/attendance/force-recalculate", req)
    expect(result).toBe(true)
  })

  it("createOrUpdateManualDailyAttendance calls /api/v1/attendance/daily/manual", async () => {
    const mockPost = api.post as any
    mockPost.mockResolvedValueOnce({
      data: {
        success: true,
        data: {
          id: "daily-1",
          employeeId: "emp-1",
          date: "2026-08-10",
          source: "MANUAL",
          isResolved: true,
        },
      },
    })

    const req = {
      employeeId: "emp-1",
      date: "2026-08-10",
      firstPunchIn: "08:00",
      lastPunchOut: "17:00",
      resolutionNotes: "Forgot card",
    }
    const result = await attendanceApi.createOrUpdateManualDailyAttendance(req)

    expect(mockPost).toHaveBeenCalledWith("/api/v1/attendance/daily/manual", req)
    expect(result.source).toBe("MANUAL")
    expect(result.isResolved).toBe(true)
  })

  it("getSummaryAuditHistory calls /api/v1/attendance/{id}/audit-history", async () => {
    const mockGet = api.get as any
    mockGet.mockResolvedValueOnce({
      data: {
        success: true,
        data: [
          {
            id: "aud-1",
            summaryId: "sum-1",
            action: "OVERRIDE",
            field: "DaysPresent",
            oldValue: "20",
            newValue: "24",
            userId: "hr_admin",
            reason: "Doctor slip verified",
            timestamp: "2026-08-15T10:00:00Z",
          },
        ],
      },
    })

    const audits = await attendanceApi.getSummaryAuditHistory("sum-1")

    expect(mockGet).toHaveBeenCalledWith("/api/v1/attendance/sum-1/audit-history")
    expect(audits).toHaveLength(1)
    expect(audits[0].action).toBe("OVERRIDE")
    expect(audits[0].field).toBe("DaysPresent")
  })
})
