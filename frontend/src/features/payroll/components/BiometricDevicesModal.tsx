import React, { useState } from "react"
import {
  X,
  Radio,
  Plus,
  RefreshCw,
  Trash2,
  AlertCircle,
  Server,
  Zap,
} from "lucide-react"
import {
  useBiometricDevices,
  useCreateBiometricDevice,
  useDeleteBiometricDevice,
  useTestBiometricDevice,
  useSyncBiometricDevice,
} from "../hooks/useBiometricAttendance"

interface Props {
  isOpen: boolean
  onClose: () => void
}

export const BiometricDevicesModal: React.FC<Props> = ({ isOpen, onClose }) => {
  const { data: devices = [], isLoading } = useBiometricDevices(isOpen)
  const createMutation = useCreateBiometricDevice()
  const deleteMutation = useDeleteBiometricDevice()
  const testMutation = useTestBiometricDevice()
  const syncMutation = useSyncBiometricDevice()

  const [isAddOpen, setIsAddOpen] = useState(false)
  const [name, setName] = useState("")
  const [ipAddress, setIpAddress] = useState("")
  const [port, setPort] = useState(4370)
  const [syncInterval, setSyncInterval] = useState(30)

  if (!isOpen) return null

  const handleCreate = (e: React.FormEvent) => {
    e.preventDefault()
    if (!name.trim() || !ipAddress.trim()) return

    createMutation.mutate(
      {
        name: name.trim(),
        ipAddress: ipAddress.trim(),
        port,
        deviceModel: "ZKTeco K40",
        syncIntervalSeconds: syncInterval,
      },
      {
        onSuccess: () => {
          setIsAddOpen(false)
          setName("")
          setIpAddress("")
        },
      }
    )
  }

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-slate-900/40 backdrop-blur-xs animate-in fade-in">
      <div className="bg-white rounded-2xl shadow-2xl border border-slate-200 w-full max-w-2xl overflow-hidden flex flex-col max-h-[85vh]">
        {/* Header */}
        <div className="px-6 py-4 border-b border-slate-100 flex items-center justify-between bg-slate-50/50">
          <div className="flex items-center gap-2.5">
            <div className="p-2 rounded-xl bg-blue-50 text-blue-600 border border-blue-200">
              <Radio className="w-5 h-5" />
            </div>
            <div>
              <h3 className="font-bold text-slate-900 text-base">ZKTeco Biometric Devices</h3>
              <p className="text-xs text-slate-500">
                Manage TCP Port 4370 network devices and real-time punch synchronization.
              </p>
            </div>
          </div>
          <button
            type="button"
            onClick={onClose}
            className="p-1.5 rounded-xl hover:bg-slate-100 text-slate-400 hover:text-slate-600 transition-colors cursor-pointer"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        {/* Content */}
        <div className="p-6 overflow-y-auto space-y-4">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold text-slate-500 uppercase tracking-wider">
              Configured Terminals ({devices.length})
            </span>
            <button
              type="button"
              onClick={() => setIsAddOpen(!isAddOpen)}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-xs font-semibold bg-blue-600 text-white hover:bg-blue-700 shadow-xs transition-colors cursor-pointer"
            >
              <Plus className="w-3.5 h-3.5" />
              Add Device
            </button>
          </div>

          {/* Add Device Form */}
          {isAddOpen && (
            <form
              onSubmit={handleCreate}
              className="p-4 rounded-xl border border-blue-200 bg-blue-50/30 space-y-3 animate-in slide-in-from-top-2"
            >
              <div className="font-semibold text-xs text-blue-900 flex items-center gap-1.5">
                <Server className="w-3.5 h-3.5 text-blue-600" />
                Configure New ZKTeco Terminal
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-4 gap-3 text-xs">
                <div>
                  <label className="block font-medium text-slate-700 mb-1">Device Name</label>
                  <input
                    type="text"
                    value={name}
                    onChange={(e) => setName(e.target.value)}
                    placeholder="e.g. Factory Gate K40"
                    className="w-full px-2.5 py-1.5 rounded-lg border border-slate-200 bg-white focus:outline-blue-500 font-medium"
                    required
                  />
                </div>
                <div>
                  <label className="block font-medium text-slate-700 mb-1">IP Address</label>
                  <input
                    type="text"
                    value={ipAddress}
                    onChange={(e) => setIpAddress(e.target.value)}
                    placeholder="192.168.1.201"
                    className="w-full px-2.5 py-1.5 rounded-lg border border-slate-200 bg-white focus:outline-blue-500 font-mono text-xs"
                    required
                  />
                </div>
                <div>
                  <label className="block font-medium text-slate-700 mb-1">Port</label>
                  <input
                    type="number"
                    value={port}
                    onChange={(e) => setPort(Number(e.target.value))}
                    className="w-full px-2.5 py-1.5 rounded-lg border border-slate-200 bg-white focus:outline-blue-500 font-mono text-xs"
                    required
                  />
                </div>
                <div>
                  <label className="block font-medium text-slate-700 mb-1">Sync (sec)</label>
                  <input
                    type="number"
                    value={syncInterval}
                    onChange={(e) => setSyncInterval(Number(e.target.value))}
                    min={5}
                    max={3600}
                    className="w-full px-2.5 py-1.5 rounded-lg border border-slate-200 bg-white focus:outline-blue-500 font-mono text-xs"
                    required
                  />
                </div>
              </div>

              <div className="flex justify-end gap-2 pt-1">
                <button
                  type="button"
                  onClick={() => setIsAddOpen(false)}
                  className="px-3 py-1.5 rounded-lg text-xs font-semibold text-slate-600 hover:bg-slate-100"
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={createMutation.isPending}
                  className="px-3.5 py-1.5 rounded-lg text-xs font-semibold bg-blue-600 text-white hover:bg-blue-700 disabled:opacity-50 cursor-pointer shadow-xs"
                >
                  {createMutation.isPending ? "Connecting..." : "Save & Activate"}
                </button>
              </div>
            </form>
          )}

          {/* Device Cards */}
          {isLoading ? (
            <div className="text-center py-10 border border-slate-200 rounded-xl p-6">
              <RefreshCw className="w-6 h-6 text-blue-500 animate-spin mx-auto mb-2" />
              <p className="text-xs text-slate-500">Loading biometric devices...</p>
            </div>
          ) : devices.length === 0 ? (
            <div className="text-center py-10 border-2 border-dashed border-slate-200 rounded-xl p-6">
              <Radio className="w-8 h-8 text-slate-300 mx-auto mb-2" />
              <p className="text-sm font-semibold text-slate-700">No Biometric Devices Configured</p>
              <p className="text-xs text-slate-400 mt-1">
                Click "Add Device" to configure your ZKTeco K40's IP address and enable real-time sync.
              </p>
            </div>
          ) : (
            <div className="space-y-3">
              {devices.map((device) => {
                const isOnline = device.status === 1
                const isTesting = testMutation.isPending && testMutation.variables === device.id
                const isSyncing = syncMutation.isPending && syncMutation.variables === device.id

                return (
                  <div
                    key={device.id}
                    className="p-4 rounded-xl border border-slate-200 hover:border-slate-300 bg-white shadow-xs transition-all space-y-3"
                  >
                    <div className="flex items-start justify-between">
                      <div className="flex items-center gap-3">
                        <div
                          className={`w-3 h-3 rounded-full shrink-0 ${
                            isOnline ? "bg-emerald-500 animate-pulse" : "bg-slate-300"
                          }`}
                        />
                        <div>
                          <div className="flex items-center gap-2">
                            <span className="font-bold text-slate-900 text-sm">{device.name}</span>
                            <span className="text-[10px] font-semibold px-2 py-0.5 rounded-full bg-slate-100 text-slate-600">
                              {device.deviceModel}
                            </span>
                            <span
                              className={`text-[10px] font-semibold px-2 py-0.5 rounded-full ${
                                isOnline
                                  ? "bg-emerald-50 text-emerald-700 border border-emerald-200"
                                  : "bg-slate-100 text-slate-500 border border-slate-200"
                              }`}
                            >
                              {isOnline ? "Connected" : "Offline"}
                            </span>
                          </div>
                          <p className="text-xs text-slate-500 font-mono mt-0.5">
                            {device.ipAddress}:{device.port}
                          </p>
                        </div>
                      </div>

                      <div className="flex items-center gap-1.5">
                        <button
                          type="button"
                          onClick={() => testMutation.mutate(device.id)}
                          disabled={isTesting}
                          title="Ping device over TCP Port 4370"
                          className="px-2.5 py-1 rounded-lg text-xs font-semibold border border-slate-200 bg-white hover:bg-slate-50 text-slate-700 cursor-pointer flex items-center gap-1 transition-colors"
                        >
                          <Zap className="w-3 h-3 text-amber-500" />
                          Test
                        </button>
                        <button
                          type="button"
                          onClick={() => syncMutation.mutate(device.id)}
                          disabled={isSyncing}
                          title="Pull logs immediately"
                          className="px-2.5 py-1 rounded-lg text-xs font-semibold bg-slate-900 hover:bg-slate-800 text-white cursor-pointer flex items-center gap-1 transition-colors shadow-xs"
                        >
                          <RefreshCw className={`w-3 h-3 ${isSyncing ? "animate-spin" : ""}`} />
                          Sync Now
                        </button>
                        <button
                          type="button"
                          onClick={() => {
                            if (confirm(`Remove device "${device.name}"?`)) {
                              deleteMutation.mutate(device.id)
                            }
                          }}
                          className="p-1.5 rounded-lg text-slate-400 hover:text-rose-600 hover:bg-rose-50 cursor-pointer transition-colors"
                        >
                          <Trash2 className="w-3.5 h-3.5" />
                        </button>
                      </div>
                    </div>

                    <div className="pt-2 border-t border-slate-100 flex items-center justify-between text-[11px] text-slate-500">
                      <div className="flex items-center gap-3">
                        <span>
                          Last Ping:{" "}
                          <strong>
                            {device.lastPingAt
                              ? new Date(device.lastPingAt).toLocaleTimeString()
                              : "Never"}
                          </strong>
                        </span>
                        <span>
                          Last Sync:{" "}
                          <strong>
                            {device.lastSyncAt
                              ? new Date(device.lastSyncAt).toLocaleTimeString()
                              : "Never"}
                          </strong>
                        </span>
                      </div>

                      {device.lastError && (
                        <span className="text-rose-600 truncate max-w-xs flex items-center gap-1">
                          <AlertCircle className="w-3 h-3 shrink-0" />
                          {device.lastError}
                        </span>
                      )}
                    </div>
                  </div>
                )
              })}
            </div>
          )}
        </div>

        {/* Footer */}
        <div className="px-6 py-3 border-t border-slate-100 bg-slate-50/50 flex justify-between items-center text-xs text-slate-500">
          <div className="flex items-center gap-1.5">
            <span className="w-2 h-2 rounded-full bg-emerald-500 animate-ping" />
            Background real-time sync active (every 15 seconds)
          </div>
          <button
            type="button"
            onClick={onClose}
            className="px-4 py-1.5 rounded-lg font-semibold bg-slate-200 hover:bg-slate-300 text-slate-700 cursor-pointer"
          >
            Close
          </button>
        </div>
      </div>
    </div>
  )
}
