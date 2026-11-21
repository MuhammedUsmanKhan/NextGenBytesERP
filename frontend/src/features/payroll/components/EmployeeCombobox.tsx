import { useState, useRef, useEffect, useMemo } from "react"
import { Search, User, X, Check, ChevronDown, Users } from "lucide-react"

export interface ComboboxEmployee {
  id: string
  code: string
  fullName: string
  category: string
  departmentName?: string | null
  designation?: string | null
}

interface EmployeeComboboxProps {
  employees: ComboboxEmployee[]
  selectedId: string
  onSelect: (employeeId: string) => void
  categoryFilter?: string
  placeholder?: string
  className?: string
}

export function EmployeeCombobox({
  employees,
  selectedId,
  onSelect,
  categoryFilter,
  placeholder = "Search employee by name, ID...",
  className = "",
}: EmployeeComboboxProps) {
  const [isOpen, setIsOpen] = useState(false)
  const [query, setQuery] = useState("")
  const [highlightedIndex, setHighlightedIndex] = useState<number>(-1)

  const containerRef = useRef<HTMLDivElement>(null)
  const inputRef = useRef<HTMLInputElement>(null)
  const listRef = useRef<HTMLDivElement>(null)

  // Find currently selected employee object
  const selectedEmployee = useMemo(() => {
    return employees.find((e) => e.id === selectedId) || null
  }, [employees, selectedId])

  // Filter employees based on query and active category filter
  const filteredList = useMemo(() => {
    let list = employees

    // If a specific category tab is active, filter by that category
    if (categoryFilter && categoryFilter.trim() !== "") {
      list = list.filter((e) => e.category === categoryFilter)
    }

    // Filter by search query (matching code, fullName, departmentName, designation)
    if (query.trim() !== "") {
      const q = query.toLowerCase().trim()
      list = list.filter(
        (e) =>
          e.fullName.toLowerCase().includes(q) ||
          e.code.toLowerCase().includes(q) ||
          (e.departmentName && e.departmentName.toLowerCase().includes(q)) ||
          (e.designation && e.designation.toLowerCase().includes(q))
      )
    }

    return list
  }, [employees, categoryFilter, query])

  // Close dropdown on outside click
  useEffect(() => {
    function handleClickOutside(event: MouseEvent) {
      if (containerRef.current && !containerRef.current.contains(event.target as Node)) {
        setIsOpen(false)
        setQuery("")
      }
    }

    document.addEventListener("mousedown", handleClickOutside)
    return () => document.removeEventListener("mousedown", handleClickOutside)
  }, [])

  // Scroll highlighted item into view
  useEffect(() => {
    if (highlightedIndex >= 0 && listRef.current) {
      const elements = listRef.current.querySelectorAll("[data-combobox-item]")
      const target = elements[highlightedIndex] as HTMLElement
      if (target) {
        target.scrollIntoView({ block: "nearest" })
      }
    }
  }, [highlightedIndex])

  const handleSelect = (id: string) => {
    onSelect(id)
    setIsOpen(false)
    setQuery("")
    setHighlightedIndex(-1)
  }

  const handleClear = (e: React.MouseEvent) => {
    e.stopPropagation()
    onSelect("")
    setQuery("")
    setIsOpen(false)
    inputRef.current?.focus()
  }

  const handleKeyDown = (e: React.KeyboardEvent<HTMLInputElement>) => {
    if (!isOpen) {
      if (e.key === "ArrowDown" || e.key === "Enter") {
        setIsOpen(true)
        e.preventDefault()
      }
      return
    }

    switch (e.key) {
      case "ArrowDown":
        e.preventDefault()
        setHighlightedIndex((prev) =>
          prev < filteredList.length ? prev + 1 : 0
        )
        break
      case "ArrowUp":
        e.preventDefault()
        setHighlightedIndex((prev) =>
          prev > 0 ? prev - 1 : filteredList.length
        )
        break
      case "Enter":
        e.preventDefault()
        if (highlightedIndex === 0) {
          // 0 is "All Employees"
          handleSelect("")
        } else if (highlightedIndex > 0 && highlightedIndex <= filteredList.length) {
          handleSelect(filteredList[highlightedIndex - 1].id)
        } else if (filteredList.length === 1) {
          handleSelect(filteredList[0].id)
        }
        break
      case "Escape":
        e.preventDefault()
        setIsOpen(false)
        setQuery("")
        break
    }
  }

  // Category badge styling helper
  const getCategoryBadgeClass = (category: string) => {
    switch (category) {
      case "Salaries Labor":
        return "bg-blue-50 text-blue-700 border-blue-200"
      case "Daily Wages":
        return "bg-amber-50 text-amber-700 border-amber-200"
      case "Office Staff":
        return "bg-purple-50 text-purple-700 border-purple-200"
      default:
        return "bg-slate-50 text-slate-700 border-slate-200"
    }
  }

  return (
    <div ref={containerRef} className={`relative ${className}`}>
      {/* Combobox Trigger & Search Input */}
      <div
        onClick={() => {
          setIsOpen(true)
          inputRef.current?.focus()
        }}
        className={`flex items-center gap-2 pl-3 pr-2.5 py-1.5 rounded-xl border transition-all cursor-text text-xs ${
          isOpen
            ? "border-blue-500 ring-2 ring-blue-100 bg-white shadow-xs"
            : selectedId
            ? "border-blue-200 bg-blue-50/50 hover:border-blue-300"
            : "border-slate-200 bg-slate-50 hover:bg-white hover:border-slate-300"
        }`}
      >
        {isOpen ? (
          <Search className="w-4 h-4 text-blue-500 shrink-0" />
        ) : (
          <User className={`w-4 h-4 shrink-0 ${selectedId ? "text-blue-600" : "text-slate-400"}`} />
        )}

        <div className="flex-1 min-w-0 flex items-center gap-1.5">
          {isOpen ? (
            <input
              ref={inputRef}
              type="text"
              value={query}
              onChange={(e) => {
                setQuery(e.target.value)
                setHighlightedIndex(-1)
              }}
              onKeyDown={handleKeyDown}
              placeholder={selectedEmployee ? `Current: [${selectedEmployee.code}] ${selectedEmployee.fullName}` : placeholder}
              className="w-full bg-transparent border-none p-0 text-xs text-slate-900 placeholder-slate-400 focus:outline-hidden"
              autoFocus
            />
          ) : (
            <div className="truncate font-medium text-slate-800">
              {selectedEmployee ? (
                <span className="flex items-center gap-1.5">
                  <span className="font-mono font-bold text-blue-700">[{selectedEmployee.code}]</span>
                  <span>{selectedEmployee.fullName}</span>
                  <span className="text-[10px] text-slate-500">({selectedEmployee.category})</span>
                </span>
              ) : (
                <span className="text-slate-600">
                  All Employees ({employees.length})
                </span>
              )}
            </div>
          )}
        </div>

        {/* Clear Button */}
        {selectedId && !isOpen && (
          <button
            type="button"
            onClick={handleClear}
            className="p-1 rounded-md text-slate-400 hover:text-rose-600 hover:bg-rose-50 transition-colors cursor-pointer"
            title="Clear employee filter (Show all)"
          >
            <X className="w-3.5 h-3.5" />
          </button>
        )}

        {/* Dropdown Chevron */}
        <ChevronDown
          className={`w-3.5 h-3.5 text-slate-400 transition-transform duration-200 shrink-0 ${
            isOpen ? "rotate-180 text-blue-500" : ""
          }`}
        />
      </div>

      {/* Dropdown Menu Popup */}
      {isOpen && (
        <div className="absolute left-0 top-full mt-1.5 w-full min-w-[340px] max-w-[480px] bg-white rounded-xl border border-slate-200 shadow-xl z-50 overflow-hidden animate-in fade-in zoom-in-95 duration-100">
          {/* Header summary info */}
          <div className="px-3 py-2 bg-slate-50 border-b border-slate-100 flex items-center justify-between text-[11px] text-slate-500">
            <span>
              {categoryFilter ? (
                <>
                  In <strong className="text-slate-700">{categoryFilter}</strong>:{" "}
                </>
              ) : null}
              {filteredList.length} of {employees.length} employees
            </span>
            <span className="text-[10px] text-slate-400">↑↓ to navigate • ↵ to select</span>
          </div>

          <div ref={listRef} className="max-h-72 overflow-y-auto divide-y divide-slate-100 py-1">
            {/* Option: All Employees (Show Everyone) */}
            <div
              data-combobox-item
              onClick={() => handleSelect("")}
              className={`px-3 py-2 text-xs flex items-center justify-between cursor-pointer transition-colors ${
                highlightedIndex === 0
                  ? "bg-blue-50 text-blue-700"
                  : selectedId === ""
                  ? "bg-slate-50 font-semibold text-blue-600"
                  : "text-slate-700 hover:bg-slate-50"
              }`}
            >
              <div className="flex items-center gap-2">
                <Users className="w-3.5 h-3.5 text-slate-400" />
                <span>All Employees (Show Entire Roster)</span>
              </div>
              {selectedId === "" && <Check className="w-4 h-4 text-blue-600" />}
            </div>

            {/* Filtered Employees */}
            {filteredList.length === 0 ? (
              <div className="p-6 text-center text-xs text-slate-400">
                <p className="font-medium text-slate-600">No employees found</p>
                <p className="mt-0.5 text-[11px]">
                  No matching record for "{query}"
                  {categoryFilter ? ` in ${categoryFilter}` : ""}
                </p>
              </div>
            ) : (
              filteredList.map((emp, index) => {
                const itemIndex = index + 1
                const isSelected = emp.id === selectedId
                const isHighlighted = highlightedIndex === itemIndex

                return (
                  <div
                    key={emp.id}
                    data-combobox-item
                    onClick={() => handleSelect(emp.id)}
                    className={`px-3 py-2 text-xs flex items-center justify-between cursor-pointer transition-colors ${
                      isHighlighted
                        ? "bg-blue-50 text-blue-900"
                        : isSelected
                        ? "bg-blue-50/70 font-semibold text-blue-700"
                        : "text-slate-800 hover:bg-slate-50"
                    }`}
                  >
                    <div className="min-w-0 pr-2">
                      <div className="flex items-center gap-2">
                        <span className="font-mono font-bold text-blue-700 text-[11px] shrink-0">
                          [{emp.code}]
                        </span>
                        <span className="truncate font-medium">{emp.fullName}</span>
                      </div>
                      <div className="flex items-center gap-2 mt-0.5">
                        <span
                          className={`text-[9px] font-semibold px-1.5 py-0.2 rounded border ${getCategoryBadgeClass(
                            emp.category
                          )}`}
                        >
                          {emp.category}
                        </span>
                        {emp.departmentName && (
                          <span className="text-[10px] text-slate-400 truncate">
                            {emp.departmentName}
                          </span>
                        )}
                      </div>
                    </div>
                    {isSelected && <Check className="w-4 h-4 text-blue-600 shrink-0" />}
                  </div>
                )
              })
            )}
          </div>
        </div>
      )}
    </div>
  )
}
