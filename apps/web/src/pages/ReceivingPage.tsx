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
  const [supplierName, setSupplierName] = useState('');
  const [poNumber, setPoNumber] = useState('');
  const [materialId, setMaterialId] = useState('');
  const [supplierLot, setSupplierLot] = useState('');
  const [qty, setQty] = useState('');
  const [manufacturedDate, setManufacturedDate] = useState('');
  const [expiryDate, setExpiryDate] = useState('');
  const [coaUrl, setCoaUrl] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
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
    if (submitting) return;
    setMsg(null);
    setError(null);
    const chosenMatId = materialId || materials?.[0]?.id;
    if (!chosenMatId) return;
    if (!manufacturedDate || !expiryDate) {
      setError('Manufactured date and expiry date are required.');
      return;
    }

    setSubmitting(true);
    try {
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
              manufacturedDateUtc: new Date(manufacturedDate).toISOString(),
              expiryDateUtc: new Date(expiryDate).toISOString(),
              coaDocumentUrl: coaUrl.trim() || null
            }
          ]
        })
      });

      setMsg('GRN received into Quarantine Zone (Z-QRN).');
      qc.invalidateQueries({ queryKey: ['grns'] });
      qc.invalidateQueries({ queryKey: ['batches'] });
      qc.invalidateQueries({ queryKey: ['dashboard-summary'] });
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to receive GRN');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-bold text-slate-900">Receiving & Quarantine (GRN)</h1>

      <form onSubmit={handleReceive} className="bg-white rounded-xl border p-5 shadow-sm space-y-4">
        <h2 className="font-semibold text-slate-900">Log Incoming Material (Auto-Quarantine)</h2>
        {error && <div className="p-2.5 text-xs rounded bg-rose-50 text-rose-700 border border-rose-200">{error}</div>}
        {msg && <div className="p-2.5 text-xs rounded bg-emerald-50 text-emerald-700 border border-emerald-200">{msg}</div>}
        <div className="grid md:grid-cols-4 gap-3">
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
            step="0.01"
            min="0.01"
            value={qty}
            onChange={(e) => setQty(e.target.value)}
            placeholder="Qty"
            className="border rounded-lg px-3 py-2 text-sm"
            required
          />
          <input
            type="date"
            value={manufacturedDate}
            onChange={(e) => setManufacturedDate(e.target.value)}
            title="Manufactured Date"
            className="border rounded-lg px-3 py-2 text-sm"
            required
          />
          <input
            type="date"
            value={expiryDate}
            onChange={(e) => setExpiryDate(e.target.value)}
            title="Expiry Date"
            className="border rounded-lg px-3 py-2 text-sm"
            required
          />
          <input
            value={coaUrl}
            onChange={(e) => setCoaUrl(e.target.value)}
            placeholder="COA Reference / URL"
            className="border rounded-lg px-3 py-2 text-sm"
          />
        </div>
        <button
          disabled={submitting}
          className="px-4 py-2 rounded-lg bg-emerald-600 hover:bg-emerald-700 text-white text-sm font-medium disabled:opacity-50"
        >
          {submitting ? 'Receiving...' : 'Receive into Quarantine'}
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
