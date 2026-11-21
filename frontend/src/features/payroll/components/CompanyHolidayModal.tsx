import { useState, useMemo, useEffect } from "react"
import {
  Calendar,
  Plus,
  Trash2,
  RefreshCw,
  Info,
  X,
  AlertCircle,
  Repeat,
} from "lucide-react"
import {
  useCompanyHolidays,
  useCreateCompanyHoliday,
  useDeleteCompanyHoliday,
  useRecalculateAttendance,
} from "../hooks/useBiometricAttendance"
import dayjs from "dayjs"

interface CompanyHolidayModalProps {
  isOpen: boolean
  onClose: () => void
  monthYear: string
}

export function CompanyHolidayModal({
  isOpen,
  onClose,
  monthYear,
}: CompanyHolidayModalProps) {
  const { data: holidays = [], isLoading } = useCompanyHolidays(monthYear)
  const createHolidayMutation = useCreateCompanyHoliday()
  const deleteHolidayMutation = useDeleteCompanyHoliday()
  const recalculateMutation = useRecalculateAttendance()

  const defaultDate = monthYear ? `${monthYear}-01` : dayjs().format("YYYY-MM-DD")
  const [date, setDate] = useState(defaultDate)
  const [title, setTitle] = useState("")
  const [isRecurringYearly, setIsRecurringYearly] = useState(false)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  useEffect(() => {
    if (monthYear) {
      setDate(`${monthYear}-01`)
    }
  }, [monthYear])

  const filteredHolidays = useMemo(() => {
    if (!monthYear) return holidays
    return holidays.filter((h) => dayjs(h.date).format("YYYY-MM") === monthYear)
  }, [holidays, monthYear])

  if (!isOpen) return null

  const handleAddHoliday = async (e: React.FormEvent) => {
    e.preventDefault()
    setErrorMessage(null)

    if (!title.trim()) {
      setErrorMessage("Please enter a holiday title.")
      return
    }
    if (!date) {
      setErrorMessage("Please select a date.")
      return
    }

    try {
      await createHolidayMutation.mutateAsync({
        date,
        title: title.trim(),
        isRecurringYearly,
      })
      setTitle("")
      setIsRecurringYearly(false)
    } catch {
      // Error handled by hook toast
    }
  }

  const handleDelete = async (id: string, holidayTitle: string) => {
    if (confirm(`Are you sure you want to remove the holiday "${holidayTitle}"?`)) {
      await deleteHolidayMutation.mutateAsync(id)
    }
  }

  const handleRecalculate = async () => {
    await recalculateMutation.mutateAsync({ monthYear })
  }

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/60 p-4 backdrop-blur-sm animate-in fade-in duration-200">
      <div className="w-full max-w-2xl rounded-2xl bg-white shadow-2xl border border-slate-200 overflow-hidden flex flex-col max-h-[90vh]">
        {/* Header */}
        <div className="flex items-center justify-between border-b border-slate-200 px-6 py-4 bg-slate-50">
          <div className="flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-sky-100 text-sky-700">
              <Calendar className="h-5 w-5" />
            </div>
            <div>
              <h2 className="text-lg font-bold text-slate-900">
                Company Calendar & Holidays
              </h2>
              <p className="text-xs text-slate-500">
                Official paid holidays exempt scheduled days from absence salary deductions ({monthYear})
              </p>
            </div>
          </div>
          <button
            onClick={onClose}
            className="rounded-lg p-2 text-slate-400 hover:bg-slate-100 hover:text-slate-600 transition"
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        {/* Content */}
        <div className="p-6 overflow-y-auto space-y-6 flex-1">
          {/* Add Holiday Form */}
          <form
            onSubmit={handleAddHoliday}
            className="rounded-xl border border-slate-200 bg-slate-50/70 p-4 space-y-4"
          >
            <div className="flex items-center justify-between">
              <span className="text-xs font-semibold uppercase tracking-wider text-slate-600 flex items-center gap-1.5">
                <Plus className="h-4 w-4 text-sky-600" />
                Add Official Holiday
              </span>
            </div>

            {errorMessage && (
              <div className="flex items-center gap-2 rounded-lg bg-rose-50 border border-rose-200 p-2.5 text-xs text-rose-700">
                <AlertCircle className="h-4 w-4 shrink-0" />
                <span>{errorMessage}</span>
              </div>
            )}

            <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
              <div>
                <label className="block text-xs font-medium text-slate-700 mb-1">
                  Holiday Date
                </label>
                <input
                  type="date"
                  value={date}
                  onChange={(e) => setDate(e.target.value)}
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm text-slate-900 shadow-sm focus:border-sky-500 focus:outline-none focus:ring-1 focus:ring-sky-500"
                  required
                />
              </div>
              <div>
                <label className="block text-xs font-medium text-slate-700 mb-1">
                  Holiday Name / Title
                </label>
                <input
                  type="text"
                  placeholder="e.g. Independence Day, Eid-ul-Fitr"
                  value={title}
                  onChange={(e) => setTitle(e.target.value)}
                  className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm text-slate-900 shadow-sm focus:border-sky-500 focus:outline-none focus:ring-1 focus:ring-sky-500"
                  required
                />
              </div>
            </div>

            <div className="flex items-center justify-between pt-1">
              <label className="flex items-center gap-2 cursor-pointer select-none text-xs text-slate-700">
                <input
                  type="checkbox"
                  checked={isRecurringYearly}
                  onChange={(e) => setIsRecurringYearly(e.target.checked)}
                  className="h-4 w-4 rounded border-slate-300 text-sky-600 focus:ring-sky-500"
                />
                <span className="flex items-center gap-1 font-medium">
                  <Repeat className="h-3.5 w-3.5 text-sky-600" />
                  Repeat every year on this date (e.g. Aug 14, May 1)
                </span>
              </label>

              <button
                type="submit"
                disabled={createHolidayMutation.isPending}
                className="inline-flex items-center gap-1.5 rounded-lg bg-sky-600 px-4 py-2 text-xs font-semibold text-white shadow-sm hover:bg-sky-700 active:scale-95 disabled:opacity-50 transition"
              >
                <Plus className="h-3.5 w-3.5" />
                {createHolidayMutation.isPending ? "Adding..." : "Add Holiday"}
              </button>
            </div>
          </form>

          {/* Holiday List */}
          <div className="space-y-3">
            <div className="flex items-center justify-between">
              <h3 className="text-xs font-semibold uppercase tracking-wider text-slate-600">
                Registered Holidays for {monthYear} ({filteredHolidays.length})
              </h3>
              <button
                type="button"
                onClick={handleRecalculate}
                disabled={recalculateMutation.isPending}
                className="inline-flex items-center gap-1.5 text-xs text-sky-600 hover:text-sky-800 font-medium hover:underline disabled:opacity-50"
              >
                <RefreshCw className={`h-3 w-3 ${recalculateMutation.isPending ? "animate-spin" : ""}`} />
                Recalculate Roster
              </button>
            </div>

            {isLoading ? (
              <div className="py-8 text-center text-sm text-slate-400">Loading holidays...</div>
            ) : filteredHolidays.length === 0 ? (
              <div className="rounded-xl border border-dashed border-slate-200 p-8 text-center bg-slate-50/50">
                <Calendar className="mx-auto h-8 w-8 text-slate-300 mb-2" />
                <p className="text-sm font-medium text-slate-600">No holidays registered for this month</p>
                <p className="text-xs text-slate-400 mt-1">
                  Add national or declared company holidays above so workers aren't marked absent on non-working days.
                </p>
              </div>
            ) : (
              <div className="divide-y divide-slate-100 rounded-xl border border-slate-200 bg-white shadow-sm overflow-hidden">
                {filteredHolidays.map((h) => (
                  <div
                    key={h.id}
                    className="flex items-center justify-between px-4 py-3 hover:bg-slate-50 transition"
                  >
                    <div className="flex items-center gap-3">
                      <div className="flex flex-col items-center justify-center w-12 h-12 rounded-lg bg-sky-50 border border-sky-100 text-sky-800">
                        <span className="text-[10px] font-bold uppercase tracking-wider">
                          {dayjs(h.date).format("MMM")}
                        </span>
                        <span className="text-base font-black leading-none">
                          {dayjs(h.date).format("DD")}
                        </span>
                      </div>
                      <div>
                        <div className="text-sm font-semibold text-slate-900 flex items-center gap-2">
                          {h.title}
                          {h.isRecurringYearly && (
                            <span className="inline-flex items-center gap-1 rounded-full bg-indigo-50 border border-indigo-200 px-2 py-0.5 text-[10px] font-medium text-indigo-700">
                              <Repeat className="h-2.5 w-2.5" />
                              Yearly Recurring
                            </span>
                          )}
                        </div>
                        <p className="text-xs text-slate-500">
                          {dayjs(h.date).format("dddd, MMMM DD, YYYY")}
                        </p>
                      </div>
                    </div>

                    <button
                      type="button"
                      onClick={() => handleDelete(h.id, h.title)}
                      disabled={deleteHolidayMutation.isPending}
                      className="rounded-lg p-2 text-slate-400 hover:bg-rose-50 hover:text-rose-600 transition"
                      title="Delete holiday"
                    >
                      <Trash2 className="h-4 w-4" />
                    </button>
                  </div>
                ))}
              </div>
            )}
          </div>

          {/* Explanatory Policy Alert */}
          <div className="flex items-start gap-3 rounded-xl border border-sky-200 bg-sky-50/60 p-4 text-xs text-sky-900">
            <Info className="h-5 w-5 text-sky-600 shrink-0 mt-0.5" />
            <div className="space-y-1">
              <span className="font-semibold block">Salary Deduction Exemption Rule:</span>
              <p className="text-sky-800">
                Any registered holiday date is automatically treated as a non-working day for salaried employees.
                Even if zero punches exist on this day, the payroll engine marks <code className="bg-sky-100 px-1 py-0.5 rounded text-sky-900 font-mono">IsHoliday = true</code> and <code className="bg-sky-100 px-1 py-0.5 rounded text-sky-900 font-mono">IsAbsent = false</code>, preventing salary penalty deductions.
              </p>
            </div>
          </div>
        </div>

        {/* Footer */}
        <div className="flex items-center justify-between border-t border-slate-200 px-6 py-4 bg-slate-50">
          <button
            type="button"
            onClick={handleRecalculate}
            disabled={recalculateMutation.isPending}
            className="inline-flex items-center gap-2 rounded-lg border border-slate-300 bg-white px-4 py-2 text-xs font-semibold text-slate-700 shadow-sm hover:bg-slate-50 disabled:opacity-50 transition"
          >
            <RefreshCw className={`h-3.5 w-3.5 ${recalculateMutation.isPending ? "animate-spin" : ""}`} />
            {recalculateMutation.isPending ? "Recalculating..." : "Apply & Sync Monthly Roster"}
          </button>

          <button
            type="button"
            onClick={onClose}
            className="rounded-lg bg-slate-900 px-5 py-2 text-xs font-semibold text-white shadow-sm hover:bg-slate-800 transition"
          >
            Done
          </button>
        </div>
      </div>
    </div>
  )
}
