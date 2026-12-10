import { useQuery } from '@tanstack/react-query';
import { Activity, AlertTriangle, Boxes, Radio } from 'lucide-react';
import { apiFetch } from '../api/client';
import { useWarehouseRealtime } from '../hooks/useWarehouseRealtime';

interface LiveInventoryItem {
  id: string;
  sku: string;
  name: string;
  materialType: string;
  requiredStorage: string;
  unitOfMeasure: string;
  barcode?: string;
  sapMaterialNumber?: string;
  minStockLevel: number;
  reorderPoint: number;
  approvedAvailable: number;
  reservedQuantity: number;
  quarantineQuantity: number;
  isLowStock: boolean;
  activeBatches: Array<{
    id: string;
    batchNumber: string;
    status: string;
    availableQuantity: number;
    reservedQuantity: number;
    expiryDateUtc: string;
    binCode?: string;
    zoneCode?: string;
  }>;
}

interface BinItem {
  id: string;
  binCode: string;
  zoneCode: string;
  zoneName: string;
  storageCondition: string;
  maxCapacityKg: number;
  currentLoadKg: number;
  utilizationPercent: number;
  isLocked: boolean;
  batchCount: number;
}

interface MovementItem {
  id: string;
  movementType: string;
  batchNumber: string;
  materialSku: string;
  quantity: number;
  unitOfMeasure: string;
  referenceNumber?: string;
  performedBy: string;
  performedAtUtc: string;
  notes?: string;
}

export function LiveInventoryPage() {
  const { connected, events } = useWarehouseRealtime();

  const { data: inventory = [] } = useQuery({
    queryKey: ['live-inventory'],
    queryFn: () => apiFetch<LiveInventoryItem[]>('/api/inventory/live')
  });

  const { data: bins = [] } = useQuery({
    queryKey: ['bins'],
    queryFn: () => apiFetch<BinItem[]>('/api/inventory/bins')
  });

  const { data: movements = [] } = useQuery({
    queryKey: ['movements'],
    queryFn: () => apiFetch<MovementItem[]>('/api/inventory/movements?take=15')
  });

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Real-Time Inventory Tracking</h1>
          <p className="text-sm text-slate-500">Live stock levels, bin utilization, and instant SignalR warehouse events</p>
        </div>
        <div
          className={`flex items-center gap-2 px-3 py-1.5 rounded-full text-xs font-semibold ${
            connected ? 'bg-emerald-100 text-emerald-800' : 'bg-amber-100 text-amber-800'
          }`}
        >
          <Radio className={`w-3.5 h-3.5 ${connected ? 'animate-pulse' : ''}`} />
          {connected ? 'Live SignalR Connected' : 'Connecting Live Feed...'}
        </div>
      </div>

      {events.length > 0 && (
        <div className="bg-slate-900 text-slate-100 rounded-xl p-4">
          <div className="flex items-center gap-2 text-xs font-semibold uppercase tracking-wider text-emerald-400 mb-2">
            <Activity className="w-4 h-4" />
            Live Event Stream
          </div>
          <div className="space-y-1 max-h-28 overflow-y-auto text-xs">
            {events.map((e, idx) => (
              <div key={idx} className="flex items-center justify-between gap-4 text-slate-300">
                <span>
                  <span className="text-emerald-400 font-mono">[{e.eventType}]</span> {e.summary}
                </span>
                <span className="text-slate-500 shrink-0">{new Date(e.timestampUtc).toLocaleTimeString()}</span>
              </div>
            ))}
          </div>
        </div>
      )}

      <div className="bg-white rounded-xl border border-slate-200 shadow-sm overflow-hidden">
        <div className="px-5 py-4 border-b border-slate-200 flex items-center gap-2">
          <Boxes className="w-4 h-4 text-emerald-600" />
          <h2 className="font-semibold text-slate-800">Material Stock Matrix</h2>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full text-sm text-left">
            <thead className="bg-slate-50 text-slate-600 text-xs uppercase">
              <tr>
                <th className="px-4 py-3">SKU / SAP</th>
                <th className="px-4 py-3">Material</th>
                <th className="px-4 py-3">Storage</th>
                <th className="px-4 py-3 text-right">Approved</th>
                <th className="px-4 py-3 text-right">Reserved</th>
                <th className="px-4 py-3 text-right">Quarantine</th>
                <th className="px-4 py-3">Status</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {inventory.map((item) => (
                <tr key={item.id} className="hover:bg-slate-50">
                  <td className="px-4 py-3">
                    <div className="font-mono font-semibold text-slate-800">{item.sku}</div>
                    {item.sapMaterialNumber && (
                      <div className="text-xs text-slate-400">SAP: {item.sapMaterialNumber}</div>
                    )}
                  </td>
                  <td className="px-4 py-3">
                    <div className="font-medium text-slate-800">{item.name}</div>
                    <div className="text-xs text-slate-500">{item.activeBatches.length} active batch(es)</div>
                  </td>
                  <td className="px-4 py-3 text-xs text-slate-600">{item.requiredStorage}</td>
                  <td className="px-4 py-3 text-right font-semibold text-emerald-700">
                    {item.approvedAvailable} {item.unitOfMeasure}
                  </td>
                  <td className="px-4 py-3 text-right text-amber-700">
                    {item.reservedQuantity} {item.unitOfMeasure}
                  </td>
                  <td className="px-4 py-3 text-right text-slate-600">
                    {item.quarantineQuantity} {item.unitOfMeasure}
                  </td>
                  <td className="px-4 py-3">
                    {item.isLowStock ? (
                      <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-medium bg-rose-100 text-rose-700">
                        <AlertTriangle className="w-3 h-3" /> Low Stock
                      </span>
                    ) : (
                      <span className="px-2 py-0.5 rounded-full text-xs font-medium bg-emerald-100 text-emerald-700">
                        Healthy
                      </span>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <div className="bg-white rounded-xl border border-slate-200 shadow-sm p-5">
          <h2 className="font-semibold text-slate-800 mb-4">Storage Bin Utilization</h2>
          <div className="space-y-3">
            {bins.map((bin) => (
              <div key={bin.id} className="p-3 rounded-lg border border-slate-100 bg-slate-50">
                <div className="flex items-center justify-between text-sm mb-1">
                  <div>
                    <span className="font-mono font-semibold text-slate-800">{bin.binCode}</span>
                    <span className="ml-2 text-xs text-slate-500">({bin.zoneCode} • {bin.storageCondition})</span>
                  </div>
                  <span className="text-xs font-medium text-slate-700">
                    {bin.currentLoadKg} / {bin.maxCapacityKg} kg ({bin.utilizationPercent}%)
                  </span>
                </div>
                <div className="w-full h-2 bg-slate-200 rounded-full overflow-hidden">
                  <div
                    className={`h-full ${bin.utilizationPercent > 85 ? 'bg-rose-500' : 'bg-emerald-500'}`}
                    style={{ width: `${Math.min(100, bin.utilizationPercent)}%` }}
                  />
                </div>
              </div>
            ))}
          </div>
        </div>

        <div className="bg-white rounded-xl border border-slate-200 shadow-sm p-5">
          <h2 className="font-semibold text-slate-800 mb-4">Recent Inventory Movements</h2>
          <div className="space-y-2 max-h-96 overflow-y-auto">
            {movements.map((m) => (
              <div key={m.id} className="p-3 rounded-lg border border-slate-100 text-xs flex justify-between gap-3">
                <div>
                  <div className="font-semibold text-slate-800">
                    {m.movementType} • <span className="font-mono">{m.batchNumber}</span> ({m.materialSku})
                  </div>
                  <div className="text-slate-500 mt-0.5">{m.notes || m.referenceNumber}</div>
                  <div className="text-slate-400 mt-0.5">By {m.performedBy}</div>
                </div>
                <div className="text-right shrink-0">
                  <div className="font-semibold text-slate-900">{m.quantity} {m.unitOfMeasure}</div>
                  <div className="text-slate-400">{new Date(m.performedAtUtc).toLocaleTimeString()}</div>
                </div>
              </div>
            ))}
          </div>
        </div>
      </div>
    </div>
  );
}
