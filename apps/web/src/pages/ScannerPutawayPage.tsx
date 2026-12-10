import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowRight, CheckCircle2, QrCode, Radio, ScanBarcode, Sparkles } from 'lucide-react';
import { apiFetch } from '../api/client';
import { ScanAction, ScanType } from '../types/wms';

interface PendingPutawayBatch {
  id: string;
  batchNumber: string;
  materialSku: string;
  materialName: string;
  requiredStorage: string;
  status: string;
  availableQuantity: number;
  unitOfMeasure: string;
  currentBinCode?: string;
  currentZone?: string;
}

interface PutawayRecommendation {
  binId: string;
  binCode: string;
  zoneCode: string;
  zoneName: string;
  zoneType: string;
  storageCondition: string;
  availableCapacityKg: number;
  utilizationPercent: number;
  score: number;
  reason: string;
}

interface ScanHistoryItem {
  id: string;
  scanType: string;
  action: string;
  rawCode: string;
  resolvedEntityType?: string;
  resolvedLabel?: string;
  scannedBy: string;
  scannedAtUtc: string;
  isSuccess: boolean;
  notes?: string;
}

export function ScannerPutawayPage() {
  const queryClient = useQueryClient();
  const [scanCode, setScanCode] = useState('');
  const [scanType, setScanType] = useState<ScanType>(ScanType.Barcode);
  const [scanResult, setScanResult] = useState<Record<string, unknown> | null>(null);
  const [scanError, setScanError] = useState('');
  const [rfidEpcs, setRfidEpcs] = useState('3034257BF400000000000001\n3034257BF400000000000002\n3034257BF400000000000003');
  const [selectedBatchId, setSelectedBatchId] = useState<string | null>(null);

  const { data: pendingPutaway = [] } = useQuery({
    queryKey: ['putaway-pending'],
    queryFn: () => apiFetch<PendingPutawayBatch[]>('/api/putaway/pending')
  });

  const { data: recommendations = [] } = useQuery({
    queryKey: ['putaway-recommend', selectedBatchId],
    queryFn: () => apiFetch<PutawayRecommendation[]>(`/api/putaway/recommend/${selectedBatchId}`),
    enabled: !!selectedBatchId
  });

  const { data: scanHistory = [] } = useQuery({
    queryKey: ['scan-history'],
    queryFn: () => apiFetch<ScanHistoryItem[]>('/api/scanning/history?take=20')
  });

  const scanMutation = useMutation({
    mutationFn: (payload: { code: string; scanType: ScanType }) =>
      apiFetch<Record<string, unknown>>('/api/scanning/scan', {
        method: 'POST',
        body: JSON.stringify({ code: payload.code, scanType: payload.scanType, action: ScanAction.Lookup })
      }),
    onSuccess: (data) => {
      setScanError('');
      setScanResult(data);
      queryClient.invalidateQueries({ queryKey: ['scan-history'] });
    },
    onError: (err: Error) => {
      setScanResult(null);
      setScanError(err.message);
      queryClient.invalidateQueries({ queryKey: ['scan-history'] });
    }
  });

  const rfidBulkMutation = useMutation({
    mutationFn: (epcCodes: string[]) =>
      apiFetch<Record<string, unknown>>('/api/scanning/rfid-bulk', {
        method: 'POST',
        body: JSON.stringify({ epcCodes, readerDeviceId: 'RFID-GATE-01', zoneCode: 'Z-AMB' })
      }),
    onSuccess: (data) => {
      setScanError('');
      setScanResult(data);
      queryClient.invalidateQueries({ queryKey: ['scan-history'] });
    }
  });

  const putawayMutation = useMutation({
    mutationFn: (payload: { batchLotId: string; targetBinId: string }) =>
      apiFetch('/api/putaway/execute', {
        method: 'POST',
        body: JSON.stringify(payload)
      }),
    onSuccess: () => {
      setSelectedBatchId(null);
      queryClient.invalidateQueries({ queryKey: ['putaway-pending'] });
      queryClient.invalidateQueries({ queryKey: ['live-inventory'] });
      queryClient.invalidateQueries({ queryKey: ['bins'] });
    }
  });

  const handleScanSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!scanCode.trim()) return;
    scanMutation.mutate({ code: scanCode.trim(), scanType });
  };

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900">Barcode / RFID Scanning & Smart Put-Away</h1>
        <p className="text-sm text-slate-500">GS1-128, QR, USB wedge barcode scanner, RFID portal reader, and GxP bin optimization</p>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <div className="bg-white rounded-xl border border-slate-200 shadow-sm p-5 space-y-4">
          <div className="flex items-center gap-2 font-semibold text-slate-800">
            <ScanBarcode className="w-5 h-5 text-emerald-600" />
            Barcode / QR / RFID Single Scan
          </div>

          <form onSubmit={handleScanSubmit} className="space-y-3">
            <div className="flex gap-2">
              <select
                value={scanType}
                onChange={(e) => setScanType(Number(e.target.value) as ScanType)}
                className="px-3 py-2 border border-slate-300 rounded-lg text-sm bg-white"
              >
                <option value={ScanType.Barcode}>Barcode</option>
                <option value={ScanType.Gs1128}>GS1-128</option>
                <option value={ScanType.QrCode}>QR Code</option>
                <option value={ScanType.RfidEpc}>RFID EPC</option>
              </select>
              <input
                type="text"
                value={scanCode}
                onChange={(e) => setScanCode(e.target.value)}
                placeholder="Scan or enter batch, bin, GTIN, or EPC..."
                className="flex-1 px-3 py-2 border border-slate-300 rounded-lg text-sm font-mono"
              />
              <button
                type="submit"
                disabled={scanMutation.isPending}
                className="px-4 py-2 bg-emerald-600 hover:bg-emerald-500 text-white rounded-lg text-sm font-medium"
              >
                Scan
              </button>
            </div>

            <div className="flex flex-wrap gap-2 text-xs">
              <span className="text-slate-400">Quick test codes:</span>
              {[
                '(01)08901234560011(10)LOT-PARA-2026-01',
                '3034257BF400000000000003',
                'BIN-AMB-A01-01',
                'API-PARA-001'
              ].map((sample) => (
                <button
                  key={sample}
                  type="button"
                  onClick={() => setScanCode(sample)}
                  className="px-2 py-1 rounded bg-slate-100 hover:bg-slate-200 font-mono text-slate-700"
                >
                  {sample}
                </button>
              ))}
            </div>
          </form>

          <div className="pt-3 border-t border-slate-100 space-y-2">
            <div className="flex items-center gap-2 text-sm font-medium text-slate-700">
              <Radio className="w-4 h-4 text-indigo-600" />
              RFID Portal Bulk Gate Read (EPC-96)
            </div>
            <textarea
              rows={3}
              value={rfidEpcs}
              onChange={(e) => setRfidEpcs(e.target.value)}
              className="w-full px-3 py-2 border border-slate-300 rounded-lg text-xs font-mono"
            />
            <button
              type="button"
              onClick={() => rfidBulkMutation.mutate(rfidEpcs.split(/\r?\n/).filter(Boolean))}
              className="px-3 py-1.5 bg-indigo-600 hover:bg-indigo-500 text-white rounded-lg text-xs font-medium"
            >
              Simulate RFID Gate Sweep
            </button>
          </div>

          {scanError && (
            <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-700 text-xs">{scanError}</div>
          )}

          {scanResult && (
            <pre className="p-3 rounded-lg bg-slate-900 text-emerald-300 text-xs overflow-auto max-h-52">
              {JSON.stringify(scanResult, null, 2)}
            </pre>
          )}
        </div>

        <div className="bg-white rounded-xl border border-slate-200 shadow-sm p-5 space-y-4">
          <div className="flex items-center gap-2 font-semibold text-slate-800">
            <Sparkles className="w-5 h-5 text-amber-500" />
            Smart Put-Away Queue
          </div>

          <div className="space-y-2 max-h-56 overflow-y-auto">
            {pendingPutaway.length === 0 ? (
              <div className="text-sm text-slate-500 py-4">All approved batches are optimally placed in target bins.</div>
            ) : (
              pendingPutaway.map((b) => (
                <div
                  key={b.id}
                  onClick={() => setSelectedBatchId(b.id)}
                  className={`p-3 rounded-lg border cursor-pointer transition ${
                    selectedBatchId === b.id
                      ? 'border-emerald-500 bg-emerald-50'
                      : 'border-slate-200 hover:border-slate-300'
                  }`}
                >
                  <div className="flex justify-between text-sm font-semibold text-slate-800">
                    <span className="font-mono">{b.batchNumber}</span>
                    <span>{b.availableQuantity} {b.unitOfMeasure}</span>
                  </div>
                  <div className="text-xs text-slate-500 mt-0.5">
                    {b.materialSku} • {b.requiredStorage} • Status: {b.status}
                    {b.currentBinCode ? ` • Currently in ${b.currentBinCode}` : ' • Unbinned'}
                  </div>
                </div>
              ))
            )}
          </div>

          {selectedBatchId && (
            <div className="pt-3 border-t border-slate-200 space-y-2">
              <div className="text-xs font-semibold uppercase tracking-wider text-slate-500">
                Recommended Optimal Bins
              </div>
              {recommendations.map((rec) => (
                <div key={rec.binId} className="p-3 rounded-lg border border-slate-200 bg-slate-50 flex items-center justify-between gap-3">
                  <div>
                    <div className="font-mono font-semibold text-sm text-slate-900">
                      {rec.binCode} <span className="text-xs font-normal text-emerald-700">(Score {rec.score})</span>
                    </div>
                    <div className="text-xs text-slate-500">{rec.zoneName} • {rec.reason}</div>
                    <div className="text-xs text-slate-400">Free: {rec.availableCapacityKg} kg • Util: {rec.utilizationPercent}%</div>
                  </div>
                  <button
                    onClick={() => putawayMutation.mutate({ batchLotId: selectedBatchId, targetBinId: rec.binId })}
                    disabled={putawayMutation.isPending}
                    className="inline-flex items-center gap-1 px-3 py-1.5 bg-emerald-600 hover:bg-emerald-500 text-white rounded-lg text-xs font-medium shrink-0"
                  >
                    Put Away <ArrowRight className="w-3.5 h-3.5" />
                  </button>
                </div>
              ))}
            </div>
          )}
        </div>
      </div>

      <div className="bg-white rounded-xl border border-slate-200 shadow-sm p-5">
        <div className="flex items-center gap-2 font-semibold text-slate-800 mb-3">
          <QrCode className="w-4 h-4 text-slate-600" />
          Recent Scan Audit Log
        </div>
        <div className="overflow-x-auto">
          <table className="w-full text-xs text-left">
            <thead className="bg-slate-50 text-slate-600 uppercase">
              <tr>
                <th className="px-3 py-2">Time</th>
                <th className="px-3 py-2">Type</th>
                <th className="px-3 py-2">Raw Code</th>
                <th className="px-3 py-2">Resolved</th>
                <th className="px-3 py-2">User</th>
                <th className="px-3 py-2">Status</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {scanHistory.map((s) => (
                <tr key={s.id}>
                  <td className="px-3 py-2 text-slate-500">{new Date(s.scannedAtUtc).toLocaleTimeString()}</td>
                  <td className="px-3 py-2 font-medium">{s.scanType}</td>
                  <td className="px-3 py-2 font-mono">{s.rawCode}</td>
                  <td className="px-3 py-2">{s.resolvedLabel || s.notes || '-'}</td>
                  <td className="px-3 py-2">{s.scannedBy}</td>
                  <td className="px-3 py-2">
                    {s.isSuccess ? (
                      <span className="inline-flex items-center gap-1 text-emerald-700 font-medium">
                        <CheckCircle2 className="w-3.5 h-3.5" /> Matched
                      </span>
                    ) : (
                      <span className="text-rose-600 font-medium">Unmatched</span>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
