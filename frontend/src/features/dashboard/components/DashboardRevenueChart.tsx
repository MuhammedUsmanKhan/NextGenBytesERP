import { useState } from "react"
import {
  BarChart,
  Bar,
  XAxis,
  YAxis,
  CartesianGrid,
  Tooltip,
  ResponsiveContainer,
  Cell,
} from "recharts"

interface RevenuePoint {
  month: string
  revenue: number
}

export default function DashboardRevenueChart({ data }: { data: RevenuePoint[] }) {
  const [activeIndex, setActiveIndex] = useState<number | null>(null)

  return (
    <div className="h-64 mt-6">
      <ResponsiveContainer width="100%" height="100%">
        <BarChart data={data} margin={{ top: 10, right: 10, left: -20, bottom: 0 }}>
          <CartesianGrid strokeDasharray="3 3" vertical={false} stroke="#f1f5f9" />
          <XAxis
            dataKey="month"
            axisLine={false}
            tickLine={false}
            tick={{ fill: "#94a3b8", fontSize: 11, fontWeight: 500 }}
          />
          <YAxis
            axisLine={false}
            tickLine={false}
            tick={{ fill: "#94a3b8", fontSize: 11, fontWeight: 500 }}
            tickFormatter={(val) => `$${val >= 1000 ? (val / 1000).toFixed(0) + "k" : val}`}
          />
          <Tooltip
            cursor={{ fill: "#f8fafc" }}
            content={({ active, payload }) => {
              if (active && payload && payload.length) {
                return (
                  <div className="bg-slate-950 text-white px-3 py-2 rounded-lg text-xs font-mono shadow-md border border-slate-800">
                    <p className="font-semibold">{payload[0].payload.month}</p>
                    <p className="text-emerald-400 mt-0.5">
                      Revenue: ${payload[0].value?.toLocaleString()}
                    </p>
                  </div>
                )
              }
              return null
            }}
          />
          <Bar
            dataKey="revenue"
            radius={[6, 6, 0, 0]}
            onMouseEnter={(_, index) => setActiveIndex(index)}
            onMouseLeave={() => setActiveIndex(null)}
          >
            {data.map((entry, index) => (
              <Cell
                key={`cell-${index}`}
                fill={
                  activeIndex === index
                    ? "#2563eb"
                    : entry.revenue > 100000
                    ? "#e2e8f0"
                    : "#f1f5f9"
                }
                stroke={activeIndex === index ? "#1d4ed8" : "none"}
              />
            ))}
          </Bar>
        </BarChart>
      </ResponsiveContainer>
    </div>
  )
}
