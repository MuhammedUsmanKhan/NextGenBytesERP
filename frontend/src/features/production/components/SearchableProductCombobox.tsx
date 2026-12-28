import { useEffect, useId, useMemo, useRef, useState } from "react"
import { Check, ChevronDown, Search, X } from "lucide-react"
import {
  getProductTypeBadgeClasses,
  type ItemRecipeProductOptionDto,
} from "@/types/item-recipe.types"

interface SearchableProductComboboxProps {
  options: ItemRecipeProductOptionDto[]
  value: string
  onChange: (productId: string, option: ItemRecipeProductOptionDto | null) => void
  placeholder?: string
  emptyMessage?: string
  disabled?: boolean
  isLoading?: boolean
  error?: string
  ariaLabel?: string
  autoFocus?: boolean
}

export function SearchableProductCombobox({
  options,
  value,
  onChange,
  placeholder = "Search by code or name...",
  emptyMessage = "No matching items found.",
  disabled = false,
  isLoading = false,
  error,
  ariaLabel = "Select product",
  autoFocus = false,
}: SearchableProductComboboxProps) {
  const listboxId = useId()
  const containerRef = useRef<HTMLDivElement | null>(null)
  const searchInputRef = useRef<HTMLInputElement | null>(null)
  const triggerRef = useRef<HTMLButtonElement | null>(null)

  const [isOpen, setIsOpen] = useState(false)
  const [searchTerm, setSearchTerm] = useState("")
  const [highlightedIndex, setHighlightedIndex] = useState(0)

  const selectedOption = useMemo(
    () => options.find((o) => o.id === value) ?? null,
    [options, value]
  )

  const filteredOptions = useMemo(() => {
    const term = searchTerm.trim().toLowerCase()
    if (!term) return options
    return options.filter(
      (o) =>
        o.productCode.toLowerCase().includes(term) ||
        o.name.toLowerCase().includes(term)
    )
  }, [options, searchTerm])

  useEffect(() => {
    if (autoFocus && triggerRef.current && !disabled) {
      triggerRef.current.focus()
    }
  }, [autoFocus, disabled])

  useEffect(() => {
    const handleClickOutside = (event: MouseEvent) => {
      if (containerRef.current && !containerRef.current.contains(event.target as Node)) {
        setIsOpen(false)
      }
    }
    document.addEventListener("mousedown", handleClickOutside)
    return () => document.removeEventListener("mousedown", handleClickOutside)
  }, [])

  useEffect(() => {
    if (isOpen) {
      setHighlightedIndex(0)
      requestAnimationFrame(() => searchInputRef.current?.focus())
    } else {
      setSearchTerm("")
    }
  }, [isOpen])

  const selectOption = (option: ItemRecipeProductOptionDto) => {
    onChange(option.id, option)
    setIsOpen(false)
    triggerRef.current?.focus()
  }

  const handleKeyDown = (e: React.KeyboardEvent) => {
    if (!isOpen) {
      if (e.key === "ArrowDown" || e.key === "Enter" || e.key === " ") {
        e.preventDefault()
        if (!disabled) setIsOpen(true)
      }
      return
    }

    if (e.key === "Escape") {
      e.preventDefault()
      setIsOpen(false)
      triggerRef.current?.focus()
    } else if (e.key === "ArrowDown") {
      e.preventDefault()
      setHighlightedIndex((prev) =>
        filteredOptions.length === 0 ? 0 : Math.min(prev + 1, filteredOptions.length - 1)
      )
    } else if (e.key === "ArrowUp") {
      e.preventDefault()
      setHighlightedIndex((prev) => Math.max(prev - 1, 0))
    } else if (e.key === "Enter") {
      e.preventDefault()
      const picked = filteredOptions[highlightedIndex]
      if (picked) selectOption(picked)
    }
  }

  return (
    <div ref={containerRef} className="relative" onKeyDown={handleKeyDown}>
      <button
        ref={triggerRef}
        type="button"
        disabled={disabled}
        aria-label={ariaLabel}
        aria-haspopup="listbox"
        aria-expanded={isOpen}
        aria-controls={listboxId}
        onClick={() => !disabled && setIsOpen((prev) => !prev)}
        className={`w-full px-3 py-2 border rounded-lg text-xs text-left bg-white flex items-center justify-between gap-2 transition-all cursor-pointer disabled:opacity-60 disabled:cursor-not-allowed focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500 ${
          error ? "border-rose-400" : "border-slate-200"
        }`}
      >
        {selectedOption ? (
          <span className="flex items-center gap-2 min-w-0 truncate">
            <span className="font-mono font-bold text-blue-600 shrink-0">
              {selectedOption.productCode}
            </span>
            <span className="text-slate-800 font-semibold truncate">{selectedOption.name}</span>
          </span>
        ) : (
          <span className="text-slate-400 truncate">{placeholder}</span>
        )}
        <ChevronDown className="w-3.5 h-3.5 text-slate-400 shrink-0" />
      </button>

      {isOpen && !disabled && (
        <div className="absolute z-40 mt-1 w-full min-w-[280px] bg-white border border-slate-200 rounded-xl shadow-xl overflow-hidden">
          <div className="p-2 border-b border-slate-100 bg-slate-50/70">
            <div className="relative flex items-center">
              <Search className="w-3.5 h-3.5 text-slate-400 absolute left-2.5 pointer-events-none" />
              <input
                ref={searchInputRef}
                type="text"
                value={searchTerm}
                onChange={(e) => {
                  setSearchTerm(e.target.value)
                  setHighlightedIndex(0)
                }}
                placeholder="Type code or name..."
                className="w-full pl-8 pr-7 py-1.5 text-xs bg-white border border-slate-200 rounded-lg text-slate-700 focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
              />
              {searchTerm && (
                <button
                  type="button"
                  aria-label="Clear search"
                  onClick={() => setSearchTerm("")}
                  className="absolute right-2 text-slate-400 hover:text-slate-600 cursor-pointer"
                >
                  <X className="w-3 h-3" />
                </button>
              )}
            </div>
          </div>

          <div
            id={listboxId}
            role="listbox"
            className="max-h-60 overflow-y-auto p-1 space-y-0.5"
          >
            {isLoading ? (
              <div className="px-3 py-4 text-center text-xs text-slate-400">
                Loading items...
              </div>
            ) : filteredOptions.length === 0 ? (
              <div className="px-3 py-4 text-center text-xs text-slate-400">{emptyMessage}</div>
            ) : (
              filteredOptions.map((option, idx) => {
                const isSelected = option.id === value
                const isHighlighted = idx === highlightedIndex
                return (
                  <button
                    key={option.id}
                    type="button"
                    role="option"
                    aria-selected={isSelected}
                    onMouseEnter={() => setHighlightedIndex(idx)}
                    onClick={() => selectOption(option)}
                    className={`w-full flex items-center justify-between gap-2 px-2.5 py-2 rounded-lg text-xs text-left transition-colors cursor-pointer ${
                      isSelected
                        ? "bg-blue-50 text-blue-700"
                        : isHighlighted
                          ? "bg-slate-100 text-slate-900"
                          : "text-slate-700 hover:bg-slate-50"
                    }`}
                  >
                    <div className="flex items-center gap-2 min-w-0">
                      <span className="font-mono font-bold text-blue-600 shrink-0">
                        {option.productCode}
                      </span>
                      <span className="font-medium truncate">{option.name}</span>
                    </div>
                    <div className="flex items-center gap-1.5 shrink-0">
                      <span
                        className={`px-1.5 py-0.5 rounded text-[10px] font-bold border ${getProductTypeBadgeClasses(
                          option.productTypeCode,
                          option.productTypeName
                        )}`}
                      >
                        {option.productTypeName}
                      </span>
                      {isSelected && <Check className="w-3.5 h-3.5 text-blue-600" />}
                    </div>
                  </button>
                )
              })
            )}
          </div>
        </div>
      )}
    </div>
  )
}
