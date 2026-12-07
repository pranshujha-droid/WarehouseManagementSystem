import React, { useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { apiFetch } from '../api/client';
import type { Material } from '../types/wms';

interface PickOrderDto {
  id: string;
  orderNumber: string;
  productionBatchRef: string;
  destination: string;
  status: string;
  lines: {
    id: string;
    materialSku: string;
    requestedQuantity: number;
    allocatedBatchNumber?: string;
    batchExpiryUtc?: string;
  }[];
}

export function PickingPage() {
  const qc = useQueryClient();
  const [bmrRef, setBmrRef] = useState('BMR-2026-042');
  const [destination, setDestination] = useState('Dispensing Booth 1');
  const [materialId, setMaterialId] = useState('');
  const [qty, setQty] = useState('100');
  const [error, setError] = useState<string | null>(null);

  const { data: materials } = useQuery({
    queryKey: ['materials'],
    queryFn: () => apiFetch<Material[]>('/api/materials')
  });

  const { data: orders } = useQuery({
    queryKey: ['pick-orders'],
    queryFn: () => apiFetch<PickOrderDto[]>('/api/picking/orders')
  });

  const createPickOrder = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    const chosenMat = materialId || materials?.[0]?.id;
    if (!chosenMat) return;
    try {
      await apiFetch('/api/picking/orders', {
        method: 'POST',
        body: JSON.stringify({
          productionBatchRef: bmrRef,
          destination,
          lines: [{ materialId: chosenMat, requestedQuantity: Number(qty) }]
        })
      });
      qc.invalidateQueries({ queryKey: ['pick-orders'] });
      qc.invalidateQueries({ queryKey: ['batches'] });
    } catch (err) {
      setError(err instanceof Error ? err.message : 'FEFO allocation failed');
    }
  };

  const completeOrder = async (id: string) => {
    await apiFetch(`/api/picking/orders/${id}/complete`, { method: 'POST' });
    qc.invalidateQueries({ queryKey: ['pick-orders'] });
    qc.invalidateQueries({ queryKey: ['batches'] });
  };

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-bold text-slate-900">FEFO Picking & Production Dispensing</h1>

      <form onSubmit={createPickOrder} className="bg-white rounded-xl border p-5 shadow-sm space-y-4">
        <h2 className="font-semibold text-slate-900">Create FEFO Pick Order</h2>
        {error && <div className="p-2.5 text-xs rounded bg-red-50 text-red-700 border border-red-200">{error}</div>}
        <div className="grid md:grid-cols-4 gap-3">
          <input
            value={bmrRef}
            onChange={(e) => setBmrRef(e.target.value)}
            placeholder="BMR / Production Ref"
            className="border rounded-lg px-3 py-2 text-sm"
            required
          />
          <input
            value={destination}
            onChange={(e) => setDestination(e.target.value)}
            placeholder="Destination"
            className="border rounded-lg px-3 py-2 text-sm"
            required
          />
          <select
            value={materialId || materials?.[0]?.id || ''}
            onChange={(e) => setMaterialId(e.target.value)}
            className="border rounded-lg px-3 py-2 text-sm"
          >
            {materials?.map((m) => (
              <option key={m.id} value={m.id}>
                {m.sku} — {m.name}
              </option>
            ))}
          </select>
          <input
            type="number"
            value={qty}
            onChange={(e) => setQty(e.target.value)}
            placeholder="Quantity"
            className="border rounded-lg px-3 py-2 text-sm"
            required
          />
        </div>
        <button className="px-4 py-2 rounded-lg bg-emerald-600 hover:bg-emerald-700 text-white text-sm font-medium">
          Allocate FEFO Stock
        </button>
      </form>

      <div className="bg-white rounded-xl border p-5 shadow-sm space-y-3">
        <h2 className="font-semibold text-slate-900">Pick Orders</h2>
        {orders?.map((o) => (
          <div key={o.id} className="border rounded-lg p-4 space-y-2">
            <div className="flex items-center justify-between">
              <div className="font-mono font-semibold text-sm">
                {o.orderNumber} • {o.productionBatchRef} → {o.destination}
              </div>
              <div className="flex items-center gap-2">
                <span className="px-2 py-0.5 text-xs rounded bg-indigo-100 text-indigo-800">{o.status}</span>
                {o.status !== 'Completed' && (
                  <button
                    onClick={() => completeOrder(o.id)}
                    className="px-3 py-1 rounded bg-emerald-600 hover:bg-emerald-700 text-white text-xs"
                  >
                    Confirm Issue
                  </button>
                )}
              </div>
            </div>
            <div className="text-xs text-slate-600 space-y-1">
              {o.lines.map((l) => (
                <div key={l.id}>
                  {l.materialSku}: {l.requestedQuantity} units from{' '}
                  <span className="font-mono font-semibold">{l.allocatedBatchNumber}</span> (Exp:{' '}
                  {l.batchExpiryUtc ? new Date(l.batchExpiryUtc).toLocaleDateString() : '—'})
                </div>
              ))}
            </div>
          </div>
        ))}
      </div>
    </div>
  );
}
