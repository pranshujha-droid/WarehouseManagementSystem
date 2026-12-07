import React, { useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { apiFetch } from '../api/client';
import type { Material } from '../types/wms';

interface GrnDto {
  id: string;
  grnNumber: string;
  supplierName: string;
  purchaseOrderNumber: string;
  receivedAtUtc: string;
  status: string;
  lines: {
    id: string;
    materialSku: string;
    materialName: string;
    supplierLotNumber: string;
    receivedQuantity: number;
    unitOfMeasure: string;
  }[];
}

export function ReceivingPage() {
  const qc = useQueryClient();
  const [supplierName, setSupplierName] = useState('ChemSource Pharma Ltd');
  const [poNumber, setPoNumber] = useState('PO-2026-881');
  const [materialId, setMaterialId] = useState('');
  const [supplierLot, setSupplierLot] = useState('SUP-LOT-2026');
  const [qty, setQty] = useState('250');
  const [msg, setMsg] = useState<string | null>(null);

  const { data: materials } = useQuery({
    queryKey: ['materials'],
    queryFn: () => apiFetch<Material[]>('/api/materials')
  });

  const { data: grns } = useQuery({
    queryKey: ['grns'],
    queryFn: () => apiFetch<GrnDto[]>('/api/receiving/grns')
  });

  const handleReceive = async (e: React.FormEvent) => {
    e.preventDefault();
    setMsg(null);
    const chosenMatId = materialId || materials?.[0]?.id;
    if (!chosenMatId) return;

    const now = new Date();
    const exp = new Date(now.getTime() + 365 * 24 * 60 * 60 * 1000);

    await apiFetch('/api/receiving/grns', {
      method: 'POST',
      body: JSON.stringify({
        supplierName,
        purchaseOrderNumber: poNumber,
        lines: [
          {
            materialId: chosenMatId,
            supplierLotNumber: supplierLot,
            receivedQuantity: Number(qty),
            manufacturedDateUtc: now.toISOString(),
            expiryDateUtc: exp.toISOString(),
            coaDocumentUrl: 'COA-UPLOADED'
          }
        ]
      })
    });

    setMsg('GRN received into Quarantine Zone (Z-QRN).');
    qc.invalidateQueries({ queryKey: ['grns'] });
    qc.invalidateQueries({ queryKey: ['batches'] });
    qc.invalidateQueries({ queryKey: ['dashboard-summary'] });
  };

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-bold text-slate-900">Receiving & Quarantine (GRN)</h1>

      <form onSubmit={handleReceive} className="bg-white rounded-xl border p-5 shadow-sm space-y-4">
        <h2 className="font-semibold text-slate-900">Log Incoming Material (Auto-Quarantine)</h2>
        {msg && <div className="p-2.5 text-xs rounded bg-emerald-50 text-emerald-700 border border-emerald-200">{msg}</div>}
        <div className="grid md:grid-cols-5 gap-3">
          <input
            value={supplierName}
            onChange={(e) => setSupplierName(e.target.value)}
            placeholder="Supplier"
            className="border rounded-lg px-3 py-2 text-sm"
            required
          />
          <input
            value={poNumber}
            onChange={(e) => setPoNumber(e.target.value)}
            placeholder="PO Number"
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
            value={supplierLot}
            onChange={(e) => setSupplierLot(e.target.value)}
            placeholder="Supplier Lot #"
            className="border rounded-lg px-3 py-2 text-sm"
            required
          />
          <input
            type="number"
            value={qty}
            onChange={(e) => setQty(e.target.value)}
            placeholder="Qty"
            className="border rounded-lg px-3 py-2 text-sm"
            required
          />
        </div>
        <button className="px-4 py-2 rounded-lg bg-emerald-600 hover:bg-emerald-700 text-white text-sm font-medium">
          Receive into Quarantine
        </button>
      </form>

      <div className="bg-white rounded-xl border p-5 shadow-sm">
        <h2 className="font-semibold text-slate-900 mb-3">Recent Goods Receipt Notes</h2>
        <div className="space-y-2">
          {grns?.map((g) => (
            <div key={g.id} className="border rounded-lg p-3 flex items-center justify-between text-sm">
              <div>
                <span className="font-mono font-semibold">{g.grnNumber}</span> • {g.supplierName} (PO: {g.purchaseOrderNumber})
              </div>
              <span className="px-2.5 py-0.5 rounded-full text-xs bg-amber-100 text-amber-800">{g.status}</span>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
