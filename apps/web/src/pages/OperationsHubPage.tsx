import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Building2, Factory, GitBranch, Layers, Play, Route, Users } from 'lucide-react';
import { apiFetch } from '../api/client';
import { BatchLot, Material } from '../types/wms';

type ModeTab = 'dc' | 'factory' | 'distributor' | '3pl' | 'multichannel';

interface WavePlan {
  id: string;
  waveNumber: string;
  channel: string;
  routeOrBeatCode?: string;
  slaPriority: number;
  cutOffUtc: string;
  status: string;
  orderCount: number;
  notes?: string;
}

interface ReplenishmentTask {
  id: string;
  taskNumber: string;
  materialSku: string;
  fromZoneOrBin: string;
  toPickFaceOrLine: string;
  requestedQuantity: number;
  triggerSource: string;
  status: string;
}

interface ClientTenant {
  id: string;
  clientCode: string;
  name: string;
  allocationPolicy: string;
  minShelfLifeDays: number;
  storageRatePerKgDay: number;
  pickRatePerUnit: number;
  totalBilledAmount: number;
}

interface ChannelReservation {
  id: string;
  channel: string;
  materialSku: string;
  materialName: string;
  reservedQuantity: number;
  priorityOrder: number;
  cutOffUtc: string;
}

export function OperationsHubPage() {
  const queryClient = useQueryClient();
  const [tab, setTab] = useState<ModeTab>('dc');
  const [traceBatchId, setTraceBatchId] = useState('');
  const [traceResult, setTraceResult] = useState<Record<string, unknown> | null>(null);
  const [uomUnits, setUomUnits] = useState('55');
  const [uomResult, setUomResult] = useState<{ cases: number; innerPacks: number; looseUnits: number } | null>(null);

  const { data: waves = [] } = useQuery({
    queryKey: ['ops-waves'],
    queryFn: () => apiFetch<WavePlan[]>('/api/operations/waves')
  });

  const { data: replenishments = [] } = useQuery({
    queryKey: ['ops-replenishments'],
    queryFn: () => apiFetch<ReplenishmentTask[]>('/api/operations/replenishments')
  });

  const { data: clients = [] } = useQuery({
    queryKey: ['ops-3pl-clients'],
    queryFn: () => apiFetch<ClientTenant[]>('/api/operations/3pl/clients')
  });

  const { data: channels = [] } = useQuery({
    queryKey: ['ops-channels'],
    queryFn: () => apiFetch<ChannelReservation[]>('/api/operations/channels')
  });

  const { data: batches = [] } = useQuery({
    queryKey: ['batches'],
    queryFn: () => apiFetch<BatchLot[]>('/api/batches')
  });

  const { data: materials = [] } = useQuery({
    queryKey: ['materials'],
    queryFn: () => apiFetch<Material[]>('/api/materials')
  });

  const releaseWaveMutation = useMutation({
    mutationFn: (id: string) => apiFetch(`/api/operations/waves/${id}/release`, { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['ops-waves'] })
  });

  const createReplenishMutation = useMutation({
    mutationFn: (triggerSource: string) =>
      apiFetch('/api/operations/replenishments', {
        method: 'POST',
        body: JSON.stringify({
          materialId: materials[0]?.id,
          fromZoneOrBin: 'Z-AMB',
          toPickFaceOrLine: triggerSource === 'ProductionKanban' ? 'LINE-02-KANBAN' : 'PICK-FACE-A01',
          requestedQuantity: 50,
          triggerSource
        })
      }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['ops-replenishments'] })
  });

  const completeReplenishMutation = useMutation({
    mutationFn: (id: string) => apiFetch(`/api/operations/replenishments/${id}/complete`, { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['ops-replenishments'] })
  });

  const record3plChargeMutation = useMutation({
    mutationFn: (clientTenantId: string) =>
      apiFetch('/api/operations/3pl/charges', {
        method: 'POST',
        body: JSON.stringify({
          clientTenantId,
          activityType: 3,
          referenceNumber: `ACT-${Date.now()}`,
          quantity: 100
        })
      }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['ops-3pl-clients'] })
  });

  const runTrace = async () => {
    const id = traceBatchId || batches[0]?.id;
    if (!id) return;
    const res = await apiFetch<Record<string, unknown>>(`/api/operations/trace/${id}`);
    setTraceResult(res);
  };

  const runUomBreakdown = async () => {
    const res = await apiFetch<{ cases: number; innerPacks: number; looseUnits: number }>(
      `/api/operations/uom-breakdown?totalUnits=${uomUnits}&unitsPerCase=24&unitsPerInnerPack=6`
    );
    setUomResult(res);
  };

  const tabs: Array<{ id: ModeTab; label: string; sub: string; icon: typeof Building2 }> = [
    { id: 'dc', label: '01 Central & Regional DCs', sub: 'Waves, MRP & Pick-Face Replenish', icon: Building2 },
    { id: 'factory', label: '02 Factory Warehouses', sub: 'Production Kanban & Batch Trace', icon: Factory },
    { id: 'distributor', label: '03 Distributor Warehouses', sub: 'Route Beats & Case/Inner/Loose', icon: Route },
    { id: '3pl', label: '04 3PL Warehouses', sub: 'Multi-Client Rules & Billing', icon: Users },
    { id: 'multichannel', label: '05 Multi-Channel', sub: 'B2B / D2C / Marketplace Pools', icon: Layers }
  ];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900">Warehouse Operations Hub</h1>
        <p className="text-sm text-slate-500">
          Central DCs, Factory Production, Distributor Routes, 3PL Multi-Client, and Multi-Channel Fulfilment
        </p>
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-3">
        {tabs.map((t) => {
          const Icon = t.icon;
          const active = tab === t.id;
          return (
            <button
              key={t.id}
              onClick={() => setTab(t.id)}
              className={`p-3.5 rounded-xl border text-left transition ${
                active ? 'border-emerald-600 bg-emerald-50 shadow-sm' : 'border-slate-200 bg-white hover:border-slate-300'
              }`}
            >
              <div className="flex items-center gap-2 font-semibold text-xs text-slate-900">
                <Icon className={`w-4 h-4 ${active ? 'text-emerald-600' : 'text-slate-500'}`} />
                {t.label}
              </div>
              <div className="text-[11px] text-slate-500 mt-1">{t.sub}</div>
            </button>
          );
        })}
      </div>

      {tab === 'dc' && (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
            <h2 className="font-semibold text-slate-800">SLA Wave Planning & Cut-Offs</h2>
            <div className="space-y-2">
              {waves.map((w) => (
                <div key={w.id} className="p-3 rounded-lg border border-slate-100 bg-slate-50 flex items-center justify-between">
                  <div>
                    <div className="font-mono font-semibold text-sm">{w.waveNumber} • {w.channel}</div>
                    <div className="text-xs text-slate-500">SLA P{w.slaPriority} • Cut-off: {new Date(w.cutOffUtc).toLocaleTimeString()} • {w.orderCount} orders</div>
                  </div>
                  {w.status === 'Planned' ? (
                    <button
                      onClick={() => releaseWaveMutation.mutate(w.id)}
                      className="inline-flex items-center gap-1 px-3 py-1.5 bg-emerald-600 text-white rounded-lg text-xs font-medium"
                    >
                      <Play className="w-3 h-3" /> Release Wave
                    </button>
                  ) : (
                    <span className="px-2 py-0.5 rounded-full text-xs bg-indigo-100 text-indigo-700 font-medium">{w.status}</span>
                  )}
                </div>
              ))}
            </div>
          </div>

          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
            <div className="flex items-center justify-between">
              <h2 className="font-semibold text-slate-800">Forward Pick-Face Replenishment</h2>
              <button
                onClick={() => createReplenishMutation.mutate('ForwardPickFace')}
                className="px-3 py-1.5 bg-indigo-600 text-white rounded-lg text-xs font-medium"
              >
                + Trigger Replenishment
              </button>
            </div>
            <div className="space-y-2">
              {replenishments.map((r) => (
                <div key={r.id} className="p-3 rounded-lg border border-slate-100 bg-slate-50 flex items-center justify-between text-xs">
                  <div>
                    <div className="font-mono font-semibold">{r.taskNumber} • {r.materialSku}</div>
                    <div className="text-slate-500">{r.fromZoneOrBin} → {r.toPickFaceOrLine} ({r.requestedQuantity} units)</div>
                  </div>
                  {r.status === 'Pending' ? (
                    <button
                      onClick={() => completeReplenishMutation.mutate(r.id)}
                      className="px-2.5 py-1 bg-emerald-600 text-white rounded font-medium"
                    >
                      Complete
                    </button>
                  ) : (
                    <span className="text-emerald-700 font-medium">{r.status}</span>
                  )}
                </div>
              ))}
            </div>
          </div>
        </div>
      )}

      {tab === 'factory' && (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
            <div className="flex items-center gap-2 font-semibold text-slate-800">
              <GitBranch className="w-4 h-4 text-emerald-600" />
              End-to-End Batch Genealogy Trace
            </div>
            <div className="flex gap-2">
              <select
                value={traceBatchId || batches[0]?.id || ''}
                onChange={(e) => setTraceBatchId(e.target.value)}
                className="flex-1 px-3 py-2 border rounded-lg text-sm bg-white"
              >
                {batches.map((b) => (
                  <option key={b.id} value={b.id}>{b.batchNumber} ({b.materialSku})</option>
                ))}
              </select>
              <button onClick={runTrace} className="px-4 py-2 bg-emerald-600 text-white rounded-lg text-sm font-medium">
                Trace Lot
              </button>
            </div>
            {traceResult && (
              <pre className="p-3 rounded-lg bg-slate-900 text-emerald-300 text-xs overflow-auto max-h-72">
                {JSON.stringify(traceResult, null, 2)}
              </pre>
            )}
          </div>

          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
            <div className="flex items-center justify-between">
              <h2 className="font-semibold text-slate-800">Production Line Kanban Replenishment</h2>
              <button
                onClick={() => createReplenishMutation.mutate('ProductionKanban')}
                className="px-3 py-1.5 bg-emerald-600 text-white rounded-lg text-xs font-medium"
              >
                + Request Line Kanban
              </button>
            </div>
            <p className="text-xs text-slate-500">
              Only QA-Approved batches can be issued to production; Quarantine/OnHold lots are blocked at allocation.
            </p>
          </div>
        </div>
      )}

      {tab === 'distributor' && (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
            <h2 className="font-semibold text-slate-800">Multi-UOM Case-Break Calculator (Case / Inner / Loose)</h2>
            <div className="flex gap-2">
              <input
                type="number"
                value={uomUnits}
                onChange={(e) => setUomUnits(e.target.value)}
                className="flex-1 px-3 py-2 border rounded-lg text-sm"
                placeholder="Total units"
              />
              <button onClick={runUomBreakdown} className="px-4 py-2 bg-amber-600 text-white rounded-lg text-sm font-medium">
                Convert UOM
              </button>
            </div>
            {uomResult && (
              <div className="grid grid-cols-3 gap-3 text-center pt-2">
                <div className="p-3 rounded-lg bg-amber-50 border border-amber-200">
                  <div className="text-xl font-bold text-amber-800">{uomResult.cases}</div>
                  <div className="text-xs text-amber-700">Cases (24u)</div>
                </div>
                <div className="p-3 rounded-lg bg-amber-50 border border-amber-200">
                  <div className="text-xl font-bold text-amber-800">{uomResult.innerPacks}</div>
                  <div className="text-xs text-amber-700">Inners (6u)</div>
                </div>
                <div className="p-3 rounded-lg bg-amber-50 border border-amber-200">
                  <div className="text-xl font-bold text-amber-800">{uomResult.looseUnits}</div>
                  <div className="text-xs text-amber-700">Loose Units</div>
                </div>
              </div>
            )}
          </div>

          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
            <h2 className="font-semibold text-slate-800">Beat / Route Delivery Waves</h2>
            {waves.filter((w) => w.routeOrBeatCode).map((w) => (
              <div key={w.id} className="p-3 rounded-lg border bg-slate-50 text-xs">
                <div className="font-mono font-semibold">{w.routeOrBeatCode} ({w.waveNumber})</div>
                <div className="text-slate-500">Van Departure: {new Date(w.cutOffUtc).toLocaleTimeString()} • {w.orderCount} outlet orders</div>
              </div>
            ))}
          </div>
        </div>
      )}

      {tab === '3pl' && (
        <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-4">
          <h2 className="font-semibold text-slate-800">3PL Multi-Client Operations & Billable Activity</h2>
          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            {clients.map((c) => (
              <div key={c.id} className="p-4 rounded-xl border border-slate-200 bg-slate-50 space-y-2">
                <div className="flex items-center justify-between">
                  <div>
                    <div className="font-semibold text-slate-900">{c.name}</div>
                    <div className="text-xs font-mono text-slate-500">{c.clientCode} • Policy: {c.allocationPolicy} • Min Shelf-Life: {c.minShelfLifeDays}d</div>
                  </div>
                  <div className="text-right">
                    <div className="text-sm font-bold text-indigo-700">${c.totalBilledAmount.toFixed(2)}</div>
                    <div className="text-[11px] text-slate-500">Billed Activity</div>
                  </div>
                </div>
                <button
                  onClick={() => record3plChargeMutation.mutate(c.id)}
                  className="px-3 py-1.5 bg-indigo-600 text-white rounded-lg text-xs font-medium"
                >
                  + Record 100-Unit Pick Charge (${(100 * c.pickRatePerUnit).toFixed(2)})
                </button>
              </div>
            ))}
          </div>
        </div>
      )}

      {tab === 'multichannel' && (
        <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
          <h2 className="font-semibold text-slate-800">Multi-Channel Reservations & Cut-Off Priorities (B2B / D2C / Marketplace)</h2>
          <div className="overflow-x-auto">
            <table className="w-full text-xs text-left">
              <thead className="bg-slate-50 text-slate-600 uppercase">
                <tr>
                  <th className="px-3 py-2">Priority</th>
                  <th className="px-3 py-2">Channel</th>
                  <th className="px-3 py-2">SKU</th>
                  <th className="px-3 py-2 text-right">Reserved Pool</th>
                  <th className="px-3 py-2">Cut-Off</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {channels.map((ch) => (
                  <tr key={ch.id}>
                    <td className="px-3 py-2 font-semibold">P{ch.priorityOrder}</td>
                    <td className="px-3 py-2 font-medium">{ch.channel}</td>
                    <td className="px-3 py-2 font-mono">{ch.materialSku}</td>
                    <td className="px-3 py-2 text-right font-semibold text-emerald-700">{ch.reservedQuantity}</td>
                    <td className="px-3 py-2 text-slate-500">{new Date(ch.cutOffUtc).toLocaleTimeString()}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  );
}
