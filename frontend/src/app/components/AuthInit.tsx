import { useEffect, useState } from "react"
import { refresh } from "@/api/auth.api"
import { useAuthStore } from "@/stores/auth.store"
import { useModuleStore } from "@/stores/module.store"
import { Loader2 } from "lucide-react"

export function AuthInit({ children }: { children: React.ReactNode }) {
  const [loading, setLoading] = useState(true)
  const setAccessToken = useAuthStore((s) => s.setAccessToken)
  const fetchModules = useModuleStore((s) => s.fetchModules)

  useEffect(() => {
    async function init() {
      const [authResult] = await Promise.allSettled([refresh(), fetchModules()])
      if (authResult.status === "fulfilled") {
        setAccessToken(authResult.value.accessToken)
      }
      setLoading(false)
    }
    init()
  }, [setAccessToken, fetchModules])

  if (loading) {
    return (
      <div className="flex h-screen items-center justify-center bg-zinc-50">
        <Loader2 className="h-8 w-8 animate-spin text-blue-600" />
      </div>
    )
  }

  return <>{children}</>
}
