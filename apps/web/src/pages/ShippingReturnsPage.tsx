import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { RotateCcw, Send, Truck } from 'lucide-react';
import { apiFetch } from '../api/client';
import { BatchLot, BatchStatus, Material, ReturnCondition, ReturnStatus, ReturnType } from '../types/wms';

interface Shipment {
  id: string;
  shipmentNumber: string;
  salesOrderRef?: string;
  customerName: string;
  shipToAddress: string;
  carrierName: string;
  trackingNumber?: string;
  status: string;
  sapDeliveryNumber?: string;
  lines: Array<{ id: string; batchNumber: string; materialSku: string; quantity: number; unitOfMeasure: string }>;
}

interface ReturnOrder {
  id: string;
  rmaNumber: string;
  returnType: string;
  partyName: string;
  condition: string;
  status: string;
  reason: string;
  sapReturnDocNumber?: string;
  lines: Array<{ id: string; materialSku: string; returnedBatchNumber?: string; quantity: number; unitOfMeasure: string }>;
}

export function ShippingReturnsPage() {
  const queryClient = useQueryClient();
  const [tab, setTab] = useState<'shipping' | 'returns'>('shipping');

  // Shipment form
  const [customerName, setCustomerName] = useState('Apollo Hospital Supply');
  const [shipToAddress, setShipToAddress] = useState('Mumbai Central Pharma Hub, IN');
  const [carrierName, setCarrierName] = useState('DHL Medical Express');
  const [salesOrderRef, setSalesOrderRef] = useState('SO-2026-881');
  const [selectedBatchId, setSelectedBatchId] = useState('');
  const [shipQty, setShipQty] = useState('10');

  // Return form
  const [partyName, setPartyName] = useState('MedPlus Pharmacy Chain');
  const [returnMaterialId, setReturnMaterialId] = useState('');
  const [returnQty, setReturnQty] = useState('5');
  const [returnCondition, setReturnCondition] = useState<ReturnCondition>(ReturnCondition.Good);
  const [returnReason, setReturnReason] = useState('Outer carton seal damaged in transit');

  const { data: batches = [] } = useQuery({
    queryKey: ['batches'],
    queryFn: () => apiFetch<BatchLot[]>('/api/batches')
  });

  const { data: materials = [] } = useQuery({
    queryKey: ['materials'],
    queryFn: () => apiFetch<Material[]>('/api/materials')
  });

  const { data: shipments = [] } = useQuery({
    queryKey: ['shipments'],
    queryFn: () => apiFetch<Shipment[]>('/api/shipping-returns/shipments')
  });

  const { data: returns = [] } = useQuery({
    queryKey: ['returns'],
    queryFn: () => apiFetch<ReturnOrder[]>('/api/shipping-returns/returns')
  });

  const approvedBatches = batches.filter((b) => b.status === BatchStatus.Approved && b.availableQuantity > 0);

  const createShipmentMutation = useMutation({
    mutationFn: () =>
      apiFetch('/api/shipping-returns/shipments', {
        method: 'POST',
        body: JSON.stringify({
          customerName,
          shipToAddress,
          carrierName,
          salesOrderRef,
          lines: [{ batchLotId: selectedBatchId || approvedBatches[0]?.id, quantity: Number(shipQty) }]
        })
      }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['shipments'] });
      queryClient.invalidateQueries({ queryKey: ['batches'] });
    }
  });

  const dispatchMutation = useMutation({
    mutationFn: (id: string) =>
      apiFetch(`/api/shipping-returns/shipments/${id}/dispatch`, {
        method: 'POST',
        body: JSON.stringify({ syncToSap: true })
      }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['shipments'] });
      queryClient.invalidateQueries({ queryKey: ['sap-logs'] });
    }
  });

  const createReturnMutation = useMutation({
    mutationFn: () =>
      apiFetch('/api/shipping-returns/returns', {
        method: 'POST',
        body: JSON.stringify({
          returnType: ReturnType.CustomerReturn,
          partyName,
          condition: returnCondition,
          reason: returnReason,
          lines: [{ materialId: returnMaterialId || materials[0]?.id, quantity: Number(returnQty) }]
        })
      }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['returns'] });
      queryClient.invalidateQueries({ queryKey: ['batches'] });
    }
  });

  const dispositionReturnMutation = useMutation({
    mutationFn: ({ id, targetStatus }: { id: string; targetStatus: ReturnStatus }) =>
      apiFetch(`/api/shipping-returns/returns/${id}/disposition`, {
        method: 'POST',
        body: JSON.stringify({ targetStatus, notes: 'QA dispositioned via UI', syncToSap: true })
      }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['returns'] });
      queryClient.invalidateQueries({ queryKey: ['sap-logs'] });
    }
  });

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Shipping & Returns (RMA)</h1>
          <p className="text-sm text-slate-500">Outbound dispatch with SAP VL01N sync and GxP quarantine returns workflow</p>
        </div>
        <div className="flex gap-2 bg-slate-200 p-1 rounded-lg">
          <button
            onClick={() => setTab('shipping')}
            className={`px-4 py-1.5 rounded-md text-sm font-medium ${tab === 'shipping' ? 'bg-white shadow text-slate-900' : 'text-slate-600'}`}
          >
            Outbound Shipping
          </button>
          <button
            onClick={() => setTab('returns')}
            className={`px-4 py-1.5 rounded-md text-sm font-medium ${tab === 'returns' ? 'bg-white shadow text-slate-900' : 'text-slate-600'}`}
          >
            Returns (RMA)
          </button>
        </div>
      </div>

      {tab === 'shipping' ? (
        <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
          <form
            onSubmit={(e) => {
              e.preventDefault();
              createShipmentMutation.mutate();
            }}
            className="bg-white rounded-xl border border-slate-200 shadow-sm p-5 space-y-3"
          >
            <div className="flex items-center gap-2 font-semibold text-slate-800">
              <Truck className="w-4 h-4 text-emerald-600" />
              Create Outbound Shipment
            </div>
            <input value={customerName} onChange={(e) => setCustomerName(e.target.value)} placeholder="Customer" className="w-full px-3 py-2 border rounded-lg text-sm" />
            <input value={shipToAddress} onChange={(e) => setShipToAddress(e.target.value)} placeholder="Ship To Address" className="w-full px-3 py-2 border rounded-lg text-sm" />
            <div className="grid grid-cols-2 gap-2">
              <input value={carrierName} onChange={(e) => setCarrierName(e.target.value)} placeholder="Carrier" className="px-3 py-2 border rounded-lg text-sm" />
              <input value={salesOrderRef} onChange={(e) => setSalesOrderRef(e.target.value)} placeholder="Sales Order" className="px-3 py-2 border rounded-lg text-sm" />
            </div>
            <select
              value={selectedBatchId || approvedBatches[0]?.id || ''}
              onChange={(e) => setSelectedBatchId(e.target.value)}
              className="w-full px-3 py-2 border rounded-lg text-sm bg-white"
            >
              {approvedBatches.map((b) => (
                <option key={b.id} value={b.id}>
                  {b.batchNumber} ({b.materialSku} - {b.availableQuantity} {b.unitOfMeasure})
                </option>
              ))}
            </select>
            <input type="number" step="0.01" value={shipQty} onChange={(e) => setShipQty(e.target.value)} placeholder="Quantity" className="w-full px-3 py-2 border rounded-lg text-sm" />
            <button type="submit" className="w-full py-2 bg-emerald-600 hover:bg-emerald-500 text-white rounded-lg text-sm font-medium">
              Pack Shipment
            </button>
          </form>

          <div className="lg:col-span-2 bg-white rounded-xl border border-slate-200 shadow-sm p-5 space-y-3">
            <h2 className="font-semibold text-slate-800">Shipments Queue</h2>
            <div className="space-y-3">
              {shipments.map((s) => (
                <div key={s.id} className="p-4 rounded-lg border border-slate-200 flex flex-wrap items-center justify-between gap-3">
                  <div>
                    <div className="font-mono font-semibold text-slate-900">
                      {s.shipmentNumber} <span className="ml-2 text-xs px-2 py-0.5 rounded-full bg-slate-100">{s.status}</span>
                    </div>
                    <div className="text-xs text-slate-600 mt-1">
                      {s.customerName} • {s.carrierName} {s.trackingNumber ? `• Tracking: ${s.trackingNumber}` : ''}
                    </div>
                    {s.sapDeliveryNumber && (
                      <div className="text-xs text-indigo-600 font-mono mt-0.5">SAP Delivery: {s.sapDeliveryNumber}</div>
                    )}
                  </div>
                  {s.status !== 'Dispatched' && (
                    <button
                      onClick={() => dispatchMutation.mutate(s.id)}
                      className="inline-flex items-center gap-1.5 px-3 py-1.5 bg-indigo-600 hover:bg-indigo-500 text-white rounded-lg text-xs font-medium"
                    >
                      <Send className="w-3.5 h-3.5" /> Dispatch & Sync SAP
                    </button>
                  )}
                </div>
              ))}
            </div>
          </div>
        </div>
      ) : (
        <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
          <form
            onSubmit={(e) => {
              e.preventDefault();
              createReturnMutation.mutate();
            }}
            className="bg-white rounded-xl border border-slate-200 shadow-sm p-5 space-y-3"
          >
            <div className="flex items-center gap-2 font-semibold text-slate-800">
              <RotateCcw className="w-4 h-4 text-amber-600" />
              Log Return (RMA to Quarantine)
            </div>
            <input value={partyName} onChange={(e) => setPartyName(e.target.value)} placeholder="Customer / Supplier" className="w-full px-3 py-2 border rounded-lg text-sm" />
            <select
              value={returnMaterialId || materials[0]?.id || ''}
              onChange={(e) => setReturnMaterialId(e.target.value)}
              className="w-full px-3 py-2 border rounded-lg text-sm bg-white"
            >
              {materials.map((m) => (
                <option key={m.id} value={m.id}>{m.sku} - {m.name}</option>
              ))}
            </select>
            <div className="grid grid-cols-2 gap-2">
              <input type="number" step="0.01" value={returnQty} onChange={(e) => setReturnQty(e.target.value)} placeholder="Qty" className="px-3 py-2 border rounded-lg text-sm" />
              <select value={returnCondition} onChange={(e) => setReturnCondition(Number(e.target.value) as ReturnCondition)} className="px-3 py-2 border rounded-lg text-sm bg-white">
                <option value={ReturnCondition.Good}>Good</option>
                <option value={ReturnCondition.Damaged}>Damaged</option>
                <option value={ReturnCondition.Expired}>Expired</option>
                <option value={ReturnCondition.Recall}>Recall</option>
                <option value={ReturnCondition.TemperatureExcursion}>Temp Excursion</option>
              </select>
            </div>
            <input value={returnReason} onChange={(e) => setReturnReason(e.target.value)} placeholder="Return Reason" className="w-full px-3 py-2 border rounded-lg text-sm" />
            <button type="submit" className="w-full py-2 bg-amber-600 hover:bg-amber-500 text-white rounded-lg text-sm font-medium">
              Receive into Quarantine
            </button>
          </form>

          <div className="lg:col-span-2 bg-white rounded-xl border border-slate-200 shadow-sm p-5 space-y-3">
            <h2 className="font-semibold text-slate-800">Return Orders (RMA)</h2>
            <div className="space-y-3">
              {returns.map((r) => (
                <div key={r.id} className="p-4 rounded-lg border border-slate-200 flex flex-wrap items-center justify-between gap-3">
                  <div>
                    <div className="font-mono font-semibold text-slate-900">
                      {r.rmaNumber} <span className="ml-2 text-xs px-2 py-0.5 rounded-full bg-amber-100 text-amber-800">{r.status}</span>
                    </div>
                    <div className="text-xs text-slate-600 mt-1">{r.partyName} • {r.condition} • {r.reason}</div>
                    {r.sapReturnDocNumber && (
                      <div className="text-xs text-indigo-600 font-mono mt-0.5">SAP Return Doc: {r.sapReturnDocNumber}</div>
                    )}
                  </div>
                  {r.status === 'QuarantineInspection' && (
                    <div className="flex gap-2">
                      <button
                        onClick={() => dispositionReturnMutation.mutate({ id: r.id, targetStatus: ReturnStatus.Restocked })}
                        className="px-3 py-1.5 bg-emerald-600 text-white rounded-lg text-xs font-medium"
                      >
                        Restock & Sync SAP
                      </button>
                      <button
                        onClick={() => dispositionReturnMutation.mutate({ id: r.id, targetStatus: ReturnStatus.Scrapped })}
                        className="px-3 py-1.5 bg-rose-600 text-white rounded-lg text-xs font-medium"
                      >
                        Scrap
                      </button>
                    </div>
                  )}
                </div>
              ))}
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
