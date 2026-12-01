import { Loader2, AlertTriangle, RefreshCw } from "lucide-react"

interface ModuleStatusFallbackProps {
  error: string | null
  onRetry: () => void
  title?: string
}

export function ModuleStatusFallback({
  error,
  onRetry,
  title = "Unable to verify enabled modules",
}: ModuleStatusFallbackProps) {
  if (error) {
    return (
      <div className="flex min-h-[320px] items-center justify-center p-6">
        <div className="max-w-sm w-full rounded-2xl border border-amber-200 bg-white p-6 text-center shadow-sm">
          <AlertTriangle className="mx-auto mb-3 h-7 w-7 text-amber-500" />
          <p className="text-sm font-semibold text-slate-900">{title}</p>
          <p className="mt-1 text-xs text-slate-500">{error}</p>
          <button
            type="button"
            onClick={onRetry}
            className="mt-4 inline-flex items-center gap-1.5 rounded-lg bg-blue-600 px-3.5 py-2 text-xs font-semibold text-white hover:bg-blue-700 cursor-pointer"
          >
            <RefreshCw className="h-3.5 w-3.5" />
            Retry
          </button>
        </div>
      </div>
    )
  }

  return (
    <div className="flex min-h-[320px] w-full items-center justify-center">
      <Loader2 className="h-6 w-6 animate-spin text-blue-600" />
    </div>
  )
}
