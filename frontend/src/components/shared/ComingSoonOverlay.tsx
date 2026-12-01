import type { ReactNode } from "react"
import { Sparkles } from "lucide-react"

interface ComingSoonOverlayProps {
  title: string
  description?: string
  children: ReactNode
}

export function ComingSoonOverlay({
  title,
  description = "This section is currently under development and will be connected to live data soon.",
  children,
}: ComingSoonOverlayProps) {
  return (
    <div className="relative min-h-[70vh]">
      <div
        className="pointer-events-none select-none blur-[2px] opacity-55"
        aria-hidden="true"
      >
        {children}
      </div>

      <div className="absolute inset-0 z-20 flex items-center justify-center p-6">
        <div className="max-w-md w-full rounded-2xl border border-slate-200/80 bg-white/95 backdrop-blur-md shadow-xl p-8 text-center">
          <div className="mx-auto mb-4 flex h-12 w-12 items-center justify-center rounded-xl bg-blue-50 text-blue-600">
            <Sparkles className="h-6 w-6" />
          </div>
          <span className="inline-flex items-center rounded-full bg-blue-50 px-3 py-1 text-xs font-semibold text-blue-700 mb-3">
            Coming Soon
          </span>
          <h2 className="text-xl font-bold text-slate-900 font-display">{title}</h2>
          <p className="mt-2 text-sm text-slate-500 leading-relaxed">{description}</p>
        </div>
      </div>
    </div>
  )
}
