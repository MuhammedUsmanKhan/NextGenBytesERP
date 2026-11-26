import { useEffect, useRef, useState, useCallback } from "react"
import * as signalR from "@microsoft/signalr"
import { useQueryClient } from "@tanstack/react-query"
import { useAuthStore } from "@/stores/auth.store"
import type { LivePunchNotificationDto } from "@/types/biometric-attendance.types"

export function useLiveAttendance(onPunchReceived?: (punch: LivePunchNotificationDto) => void) {
  const queryClient = useQueryClient()
  const isAuthenticated = useAuthStore((s) => s.isAuthenticated)
  const hasPayrollView = useAuthStore((s) => s.currentUser?.permissions?.includes("Payroll.View") ?? false)
  const connectionRef = useRef<signalR.HubConnection | null>(null)
  const [isConnected, setIsConnected] = useState(false)
  const [latestPunch, setLatestPunch] = useState<LivePunchNotificationDto | null>(null)
  const [recentPunches, setRecentPunches] = useState<LivePunchNotificationDto[]>([])

  // Keep latest callback in a ref to avoid recreation of SignalR listeners and connection churn
  const onPunchReceivedRef = useRef(onPunchReceived)
  useEffect(() => {
    onPunchReceivedRef.current = onPunchReceived
  }, [onPunchReceived])

  // Debounced cache invalidation to prevent fetch storms during high-frequency morning rushes
  const debounceTimerRef = useRef<ReturnType<typeof setTimeout> | null>(null)
  const scheduleQueryInvalidation = useCallback(() => {
    if (debounceTimerRef.current) {
      clearTimeout(debounceTimerRef.current)
    }
    debounceTimerRef.current = setTimeout(() => {
      queryClient.invalidateQueries({ queryKey: ["daily-attendance"] })
      queryClient.invalidateQueries({ queryKey: ["attendance-exceptions"] })
      queryClient.invalidateQueries({ queryKey: ["attendance"] })
    }, 400)
  }, [queryClient])

  useEffect(() => {
    if (!isAuthenticated || !hasPayrollView) {
      setIsConnected(false)
      return
    }

    // Use relative path through dev proxy/origin unless explicit API base URL is configured
    const rawApiUrl = (import.meta.env.VITE_API_URL || import.meta.env.VITE_API_BASE_URL || "") as string
    const cleanBase = rawApiUrl.replace(/\/api\/v1\/?$/, "").replace(/\/$/, "")
    const hubUrl = cleanBase ? `${cleanBase}/hubs/attendance` : "/hubs/attendance"

    const connection = new signalR.HubConnectionBuilder()
      .withUrl(hubUrl, {
        transport: signalR.HttpTransportType.WebSockets | signalR.HttpTransportType.LongPolling,
        accessTokenFactory: () => useAuthStore.getState().accessToken ?? "",
        withCredentials: true,
      })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(signalR.LogLevel.Warning)
      .build()

    connection.on("ReceiveLivePunch", (punch: LivePunchNotificationDto) => {
      setLatestPunch(punch)
      setRecentPunches((prev) => [punch, ...prev.slice(0, 9)])
      scheduleQueryInvalidation()

      if (onPunchReceivedRef.current) {
        onPunchReceivedRef.current(punch)
      }
    })

    let isDisposed = false
    const startPromise = connection
      .start()
      .then(() => {
        if (!isDisposed) {
          setIsConnected(true)
        }
      })
      .catch(() => {
        if (!isDisposed) {
          setIsConnected(false)
        }
      })

    connection.onreconnecting(() => setIsConnected(false))
    connection.onreconnected(() => setIsConnected(true))
    connection.onclose(() => setIsConnected(false))

    connectionRef.current = connection

    return () => {
      isDisposed = true
      if (debounceTimerRef.current) {
        clearTimeout(debounceTimerRef.current)
      }
      // Wait for initial negotiate/start handshake to settle before stopping (prevents StrictMode console error)
      void startPromise.finally(() => {
        void connection.stop()
      })
    }
  }, [scheduleQueryInvalidation])

  return {
    isConnected,
    latestPunch,
    recentPunches,
  }
}
