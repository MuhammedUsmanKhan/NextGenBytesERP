/** Formats an HH:mm or HH:mm:ss string in 12-hour AM/PM format. */
export function formatTime12h(timeValue?: string | null): string {
  if (!timeValue) return ""
  const [hStr, mStr] = timeValue.split(":")
  const hours24 = Number(hStr)
  const mins = Number(mStr)
  if (Number.isNaN(hours24) || Number.isNaN(mins)) return timeValue.slice(0, 5)
  const period = hours24 >= 12 ? "PM" : "AM"
  const hours12 = hours24 % 12 === 0 ? 12 : hours24 % 12
  return `${String(hours12).padStart(2, "0")}:${String(mins).padStart(2, "0")} ${period}`
}

/** Returns YYYY-MM and YYYY-MM-01..lastDay bounds for the given local date (defaults to today). */
export function getMonthBounds(date: Date = new Date()) {
  const year = date.getFullYear()
  const monthIndex = date.getMonth()
  const monthStr = String(monthIndex + 1).padStart(2, "0")
  const monthYear = `${year}-${monthStr}`
  const lastDay = String(new Date(year, monthIndex + 1, 0).getDate()).padStart(2, "0")
  return {
    monthYear,
    startDate: `${monthYear}-01`,
    endDate: `${monthYear}-${lastDay}`,
  }
}
