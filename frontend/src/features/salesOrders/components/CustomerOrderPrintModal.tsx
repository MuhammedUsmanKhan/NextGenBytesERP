import React, { useMemo } from "react"
import { useQuery } from "@tanstack/react-query"
import { Printer, X } from "lucide-react"
import { getCompanyProfile } from "@/api/system.api"
import { useAuthStore } from "@/stores/auth.store"
import type { SalesOrderDto } from "@/types/sales-order.types"
import { CustomerOrderPrintTemplate } from "./CustomerOrderPrintTemplate"

interface CustomerOrderPrintModalProps {
  isOpen: boolean
  onClose: () => void
  order: SalesOrderDto
}

export const CustomerOrderPrintModal: React.FC<CustomerOrderPrintModalProps> = ({
  isOpen,
  onClose,
  order,
}) => {
  const currentUserEmail = useAuthStore((s) => s.currentUser?.email)
  const { data: company } = useQuery({
    queryKey: ["system", "company-profile"],
    queryFn: getCompanyProfile,
    staleTime: 1000 * 60 * 10,
    enabled: isOpen,
  })

  const printedAt = useMemo(() => new Date(), [isOpen, order.id])

  if (!isOpen) return null

  const printedBy = currentUserEmail || order.createdBy
  const printedAtFormatted = printedAt.toLocaleString("en-US", {
    year: "numeric",
    month: "short",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    hour12: true,
  })

  return (
    <>
      {/* Print-Only Container */}
      <div
        className="printable-document customer-order-print-root hidden print:block bg-white text-slate-900 w-full"
        style={
          {
            "--co-printed-footer": `"Printed: ${printedAtFormatted.replace(/"/g, '\\"')}  |  Printed By: ${printedBy.replace(/"/g, '\\"')}"`,
          } as React.CSSProperties
        }
      >
        <CustomerOrderPrintTemplate
          order={order}
          company={company}
          printedBy={printedBy}
          printedAt={printedAt}
        />
      </div>

      {/* Screen Preview Modal */}
      <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/60 backdrop-blur-xs p-2 sm:p-4 print:hidden">
        <div className="bg-white border border-slate-200 w-full max-w-5xl max-h-[94dvh] flex flex-col rounded-2xl shadow-2xl overflow-hidden animate-in fade-in zoom-in-95 duration-150">
          {/* Modal Toolbar */}
          <div className="px-5 py-3.5 bg-slate-50 border-b border-slate-200 flex items-center justify-between gap-3 shrink-0">
            <div className="flex items-center gap-2.5 min-w-0">
              <span className="px-2.5 py-1 rounded-lg bg-[#0e2a47] text-white font-bold text-xs shrink-0">
                Customer Order
              </span>
              <span className="text-xs font-mono font-semibold text-slate-700 truncate">
                {order.salesOrderNumber} — {order.customerName}
              </span>
            </div>

            <div className="flex items-center gap-2 shrink-0">
              <button
                type="button"
                onClick={() => window.print()}
                className="inline-flex items-center gap-1.5 px-4 py-2 rounded-lg bg-[#0e2a47] hover:bg-[#163a5f] text-white text-xs font-bold shadow-xs transition-colors cursor-pointer"
              >
                <Printer className="w-3.5 h-3.5" />
                Print / Save PDF
              </button>
              <button
                type="button"
                onClick={onClose}
                aria-label="Close print preview"
                className="p-1.5 rounded-lg text-slate-400 hover:text-slate-600 hover:bg-slate-200/70 transition-colors cursor-pointer"
              >
                <X className="w-4 h-4" />
              </button>
            </div>
          </div>

          {/* A4 Sheet Preview */}
          <div className="flex-1 min-h-0 overflow-y-auto bg-slate-200/70 p-4 sm:p-8">
            <div className="bg-white shadow-lg mx-auto w-full max-w-[210mm] min-h-[297mm] p-[13mm]">
              <CustomerOrderPrintTemplate
                order={order}
                company={company}
                printedBy={printedBy}
                printedAt={printedAt}
              />
            </div>
          </div>
        </div>
      </div>
    </>
  )
}
