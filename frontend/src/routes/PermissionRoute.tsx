import { Navigate, Outlet } from "react-router-dom"
import { useAuthStore } from "@/stores/auth.store"

interface PermissionRouteProps {
  permission: string | string[]
}

export function PermissionRoute({ permission }: PermissionRouteProps) {
  const currentUser = useAuthStore((s) => s.currentUser)
  const required = Array.isArray(permission) ? permission : [permission]
  const userPermissions = currentUser?.permissions ?? []

  const isAllowed = required.some((perm) => userPermissions.includes(perm))
  if (!isAllowed) {
    return <Navigate to="/" replace />
  }

  return <Outlet />
}
