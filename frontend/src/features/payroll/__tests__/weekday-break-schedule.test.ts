import { describe, it, expect } from "@jest/globals"
import { formatTime12h, getMonthBounds } from "@/lib/time-format"
import type { DayBreakScheduleItem, WeekdayIndex } from "@/types/biometric-attendance.types"

describe("Weekday break schedule, AM/PM formatting & current month defaults", () => {
  it("formats 24-hour timestamps cleanly into 12-hour AM/PM", () => {
    expect(formatTime12h("00:15")).toBe("12:15 AM")
    expect(formatTime12h("08:30:46")).toBe("08:30 AM")
    expect(formatTime12h("12:00:00")).toBe("12:00 PM")
    expect(formatTime12h("18:48:16")).toBe("06:48 PM")
  })

  it("computes dynamic month start/end bounds cleanly including leap February", () => {
    expect(getMonthBounds(new Date(2026, 11, 2))).toEqual({
      monthYear: "2026-12",
      startDate: "2026-12-01",
      endDate: "2026-12-31",
    })
    expect(getMonthBounds(new Date(2028, 1, 10))).toEqual({
      monthYear: "2028-02",
      startDate: "2028-02-01",
      endDate: "2028-02-29",
    })
  })

  it("applies selected weekdays uniformly (e.g. Mon-Thu & Sat vs Friday)", () => {
    const monToThuAndSat: WeekdayIndex[] = [1, 2, 3, 4, 6]
    const map = new Map<WeekdayIndex, DayBreakScheduleItem>()

    for (const day of monToThuAndSat) {
      map.set(day, {
        dayOfWeek: day,
        breakStart: "13:00:00",
        breakEnd: "13:30:00",
        isBreakPaid: true,
        noBreak: false,
      })
    }
    map.set(5, {
      dayOfWeek: 5,
      breakStart: "13:00:00",
      breakEnd: "14:30:00",
      isBreakPaid: true,
      noBreak: false,
    })

    expect(map.size).toBe(6)
    expect(map.get(5)?.breakEnd).toBe("14:30:00")
    expect(map.get(1)?.breakEnd).toBe("13:30:00")
    expect(map.get(6)?.breakEnd).toBe("13:30:00")
  })
})
