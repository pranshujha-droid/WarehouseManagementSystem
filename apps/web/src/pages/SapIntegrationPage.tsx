import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, Database, RefreshCw } from 'lucide-react';
import { apiFetch } from '../api/client';

interface SapStatus {
  connected: boolean;
  mode: string;
  endpoint: string;
  companyCode: string;
  plantCode: string;
  syncedCount: number;
  failedCount: number;
}

interface SapSyncLog {
  id: string;
  documentType: string;
  localEntityName: string;
  localReference: string;
  sapDocumentNumber?: string;
  status: string;
  errorMessage?: string;
  createdAtUtc: string;
}

export function SapIntegrationPage() {
  const queryClient = useQueryClient();

  const { data: sapStatus } = useQuery({
    queryKey: ['sap-status'],
    queryFn: () => apiFetch<SapStatus>('/api/sap/status')
  });

  const { data: sapLogs = [] } = useQuery({
    queryKey: ['sap-logs'],
    queryFn: () => apiFetch<SapSyncLog[]>('/api/sap/logs?take=50')
  });

  const retrySapMutation = useMutation({
    mutationFn: (id: string) => apiFetch(`/api/sap/logs/${id}/retry`, { method: 'POST' }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['sap-logs'] });
      queryClient.invalidateQueries({ queryKey: ['sap-status'] });
    }
  });

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">SAP ERP Integration</h1>
          <p className="text-sm text-slate-500">
            Bidirectional S/4HANA OData sync for Goods Receipts (MIGO), Put-Away Transfers (311), Goods Issues (261), Deliveries (VL01N), and Returns
          </p>
        </div>
        {sapStatus && (
          <div className="px-4 py-2.5 rounded-lg bg-indigo-50 border border-indigo-200 text-xs text-indigo-900">
            <div className="font-semibold flex items-center gap-1.5">
              <Database className="w-3.5 h-3.5" /> {sapStatus.mode}
            </div>
            <div className="text-indigo-700 mt-0.5">
              Company {sapStatus.companyCode} • Plant {sapStatus.plantCode} • Synced: {sapStatus.syncedCount} • Failed: {sapStatus.failedCount}
            </div>
          </div>
        )}
      </div>

      <div className="bg-white rounded-xl border border-slate-200 shadow-sm p-5">
        <h2 className="font-semibold text-slate-800 mb-3">SAP ERP Integration Sync Ledger</h2>
        <div className="overflow-x-auto">
          <table className="w-full text-xs text-left">
            <thead className="bg-slate-50 text-slate-600 uppercase">
              <tr>
                <th className="px-3 py-2">Time</th>
                <th className="px-3 py-2">SAP Doc Type</th>
                <th className="px-3 py-2">Entity</th>
                <th className="px-3 py-2">WMS Reference</th>
                <th className="px-3 py-2">SAP Document #</th>
                <th className="px-3 py-2">Status</th>
                <th className="px-3 py-2">Action</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {sapLogs.length === 0 ? (
                <tr>
                  <td colSpan={7} className="px-3 py-6 text-center text-slate-400">
                    No SAP sync events recorded yet. Execute a put-away, pick order, shipment dispatch, or return disposition to sync with SAP.
                  </td>
                </tr>
              ) : (
                sapLogs.map((l) => (
                  <tr key={l.id}>
                    <td className="px-3 py-2 text-slate-500">{new Date(l.createdAtUtc).toLocaleTimeString()}</td>
                    <td className="px-3 py-2 font-medium">{l.documentType}</td>
                    <td className="px-3 py-2 text-slate-600">{l.localEntityName}</td>
                    <td className="px-3 py-2 font-mono">{l.localReference}</td>
                    <td className="px-3 py-2 font-mono text-indigo-700">
                      {l.sapDocumentNumber ? (
                        <span className="inline-flex items-center gap-1">
                          <CheckCircle2 className="w-3.5 h-3.5 text-emerald-600" />
                          {l.sapDocumentNumber}
                        </span>
                      ) : (
                        '-'
                      )}
                    </td>
                    <td className="px-3 py-2">
                      <span
                        className={`px-2 py-0.5 rounded-full font-medium ${
                          l.status === 'Synced' ? 'bg-emerald-100 text-emerald-700' : 'bg-rose-100 text-rose-700'
                        }`}
                      >
                        {l.status}
                      </span>
                    </td>
                    <td className="px-3 py-2">
                      {l.status === 'Failed' && (
                        <button
                          onClick={() => retrySapMutation.mutate(l.id)}
                          className="inline-flex items-center gap-1 text-indigo-600 hover:underline"
                        >
                          <RefreshCw className="w-3 h-3" /> Retry
                        </button>
                      )}
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
