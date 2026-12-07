import { useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { apiFetch } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { ESignatureModal } from '../components/ESignatureModal';
import { BATCH_STATUS_LABELS, type BatchLot } from '../types/wms';

export function BatchesPage() {
  const { hasRole } = useAuth();
  const qc = useQueryClient();
  const [statusFilter, setStatusFilter] = useState('');
  const [selectedBatch, setSelectedBatch] = useState<BatchLot | null>(null);

  const { data: batches } = useQuery({
    queryKey: ['batches', statusFilter],
    queryFn: () =>
      apiFetch<BatchLot[]>(`/api/batches${statusFilter ? `?status=${statusFilter}` : ''}`)
  });

  const handleDisposition = async (payload: {
    action: number;
    notes: string;
    password: string;
    reason: string;
  }) => {
    if (!selectedBatch) return;
    await apiFetch(`/api/batches/${selectedBatch.id}/disposition`, {
      method: 'POST',
      body: JSON.stringify({
        action: payload.action,
        notes: payload.notes,
        eSignature: {
          password: payload.password,
          reason: payload.reason,
          meaning: 'Approval'
        }
      })
    });
    qc.invalidateQueries({ queryKey: ['batches'] });
    qc.invalidateQueries({ queryKey: ['dashboard-summary'] });
  };

  return (
    <div className="space-y-5">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Batches, Lots & QA Disposition</h1>
          <p className="text-sm text-slate-500">FEFO-ordered inventory with 21 CFR Part 11 e-signature gating</p>
        </div>
        <select
          value={statusFilter}
          onChange={(e) => setStatusFilter(e.target.value)}
          className="border rounded-lg px-3 py-2 text-sm bg-white"
        >
          <option value="">All Statuses</option>
          <option value="Quarantine">Quarantine</option>
          <option value="Approved">Approved</option>
          <option value="OnHold">OnHold</option>
          <option value="Rejected">Rejected</option>
        </select>
      </div>

      <div className="bg-white rounded-xl border shadow-sm overflow-x-auto">
        <table className="w-full text-sm text-left">
          <thead className="bg-slate-50 text-xs uppercase text-slate-500 border-b">
            <tr>
              <th className="px-4 py-3">Batch #</th>
              <th className="px-4 py-3">Material</th>
              <th className="px-4 py-3">Bin</th>
              <th className="px-4 py-3">Available</th>
              <th className="px-4 py-3">Expiry</th>
              <th className="px-4 py-3">Status</th>
              <th className="px-4 py-3">Action</th>
            </tr>
          </thead>
          <tbody className="divide-y">
            {batches?.map((b) => {
              const label = BATCH_STATUS_LABELS[b.status] ?? 'Unknown';
              return (
                <tr key={b.id} className="hover:bg-slate-50">
                  <td className="px-4 py-3 font-mono font-semibold">{b.batchNumber}</td>
                  <td className="px-4 py-3">
                    <div className="font-medium text-slate-900">{b.materialName}</div>
                    <div className="text-xs text-slate-500">{b.materialSku}</div>
                  </td>
                  <td className="px-4 py-3 font-mono text-xs">{b.binCode ?? '—'}</td>
                  <td className="px-4 py-3">
                    {b.availableQuantity} {b.unitOfMeasure}
                  </td>
                  <td className="px-4 py-3 text-xs">
                    {new Date(b.expiryDateUtc).toLocaleDateString()}
                  </td>
                  <td className="px-4 py-3">
                    <span
                      className={`px-2 py-0.5 rounded-full text-xs font-medium ${
                        label === 'Approved'
                          ? 'bg-emerald-100 text-emerald-800'
                          : label === 'Quarantine'
                          ? 'bg-amber-100 text-amber-800'
                          : 'bg-red-100 text-red-800'
                      }`}
                    >
                      {label}
                    </span>
                  </td>
                  <td className="px-4 py-3">
                    {hasRole('QaOfficer', 'Admin') && (
                      <button
                        onClick={() => setSelectedBatch(b)}
                        className="px-3 py-1 rounded bg-slate-900 hover:bg-slate-800 text-white text-xs"
                      >
                        QA Sign-Off
                      </button>
                    )}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>

      <ESignatureModal
        open={selectedBatch !== null}
        batchNumber={selectedBatch?.batchNumber ?? ''}
        onClose={() => setSelectedBatch(null)}
        onSubmit={handleDisposition}
      />
    </div>
  );
}
