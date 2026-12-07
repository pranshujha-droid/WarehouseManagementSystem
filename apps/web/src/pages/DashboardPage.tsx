import { useQuery } from '@tanstack/react-query';
import { apiFetch } from '../api/client';
import type { DashboardSummary } from '../types/wms';

interface ZoneDto {
  id: string;
  code: string;
  name: string;
  zoneType: string;
  storageCondition: string;
  minTempCelsius: number;
  maxTempCelsius: number;
  bins: { id: string; binCode: string; maxCapacityKg: number; currentLoadKg: number }[];
}

export function DashboardPage() {
  const { data: summary } = useQuery({
    queryKey: ['dashboard-summary'],
    queryFn: () => apiFetch<DashboardSummary>('/api/dashboard/summary')
  });

  const { data: zones } = useQuery({
    queryKey: ['dashboard-zones'],
    queryFn: () => apiFetch<ZoneDto[]>('/api/dashboard/zones')
  });

  const cards = [
    { label: 'Active Materials', value: summary?.totalMaterials ?? '—', color: 'text-slate-900' },
    { label: 'Active Batches', value: summary?.totalActiveBatches ?? '—', color: 'text-emerald-600' },
    { label: 'In Quarantine', value: summary?.quarantineBatches ?? '—', color: 'text-amber-600' },
    { label: 'Expiring ≤ 30d', value: summary?.expiringWithin30Days ?? '—', color: 'text-orange-600' },
    { label: 'Open Excursions', value: summary?.openExcursionAlerts ?? '—', color: 'text-red-600' },
    { label: 'Pending Picks', value: summary?.pendingPickOrders ?? '—', color: 'text-indigo-600' }
  ];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900">Plant Warehouse Overview</h1>
        <p className="text-sm text-slate-500">Real-time GxP inventory, quarantine, and environmental posture</p>
      </div>

      <div className="grid grid-cols-2 md:grid-cols-3 lg:grid-cols-6 gap-4">
        {cards.map((c) => (
          <div key={c.label} className="bg-white rounded-xl border p-4 shadow-sm">
            <div className="text-xs text-slate-500">{c.label}</div>
            <div className={`text-2xl font-bold mt-1 ${c.color}`}>{c.value}</div>
          </div>
        ))}
      </div>

      <div className="bg-white rounded-xl border p-5 shadow-sm space-y-4">
        <h2 className="text-base font-semibold text-slate-900">Storage Zones & Bins</h2>
        <div className="grid md:grid-cols-2 gap-4">
          {zones?.map((z) => (
            <div key={z.id} className="border rounded-lg p-4 space-y-2 bg-slate-50">
              <div className="flex items-center justify-between">
                <span className="font-semibold text-sm text-slate-900">
                  {z.code} — {z.name}
                </span>
                <span className="text-xs px-2 py-0.5 rounded bg-emerald-100 text-emerald-800">
                  {z.minTempCelsius}°C – {z.maxTempCelsius}°C
                </span>
              </div>
              <div className="text-xs text-slate-500">
                Type: {z.zoneType} • Condition: {z.storageCondition}
              </div>
              <div className="flex flex-wrap gap-2 pt-1">
                {z.bins.map((b) => (
                  <span
                    key={b.id}
                    className="px-2 py-1 text-xs font-mono bg-white border rounded text-slate-700"
                  >
                    {b.binCode}
                  </span>
                ))}
              </div>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
