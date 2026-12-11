import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertOctagon, ClipboardCheck, KeyRound, PackagePlus, QrCode, Snowflake } from 'lucide-react';
import { apiFetch } from '../api/client';
import { BatchLot } from '../types/wms';

type ComplianceTab = 'serials' | 'tor' | 'recall' | 'narcotics' | 'kitting' | 'capa';

export function PharmaCompliancePage() {
  const queryClient = useQueryClient();
  const [tab, setTab] = useState<ComplianceTab>('serials');

  // 1. Serialization
  const [parentSgtin, setParentSgtin] = useState('SSCC-0089012345000001');
  const [childSgtins, setChildSgtins] = useState('SGTIN-VIAL-001\nSGTIN-VIAL-002\nSGTIN-VIAL-003');
  const [lookupSgtin, setLookupSgtin] = useState('');
  const [serialHierarchy, setSerialHierarchy] = useState<Record<string, unknown> | null>(null);

  // 2. Vaccine TOR / VVM
  const [torBatchId, setTorBatchId] = useState('');
  const [torMinutes, setTorMinutes] = useState('30');
  const [vvmStage, setVvmStage] = useState('1');
  const [torResult, setTorResult] = useState<Record<string, unknown> | null>(null);

  // 3. Recall
  const [recallBatchId, setRecallBatchId] = useState('');
  const [recallReason, setRecallReason] = useState('OOS stability potency drop observed');

  // 4. Dual Custody
  const [dcBatchId, setDcBatchId] = useState('');
  const [dcQty, setDcQty] = useState('5');
  const [witnessUsername, setWitnessUsername] = useState('');
  const [witnessPassword, setWitnessPassword] = useState('');

  // 5. Vaccine Kits & Expiry
  const [vaxBatchId, setVaxBatchId] = useState('');
  const [dilBatchId, setDilBatchId] = useState('');
  const [kitsCount, setKitsCount] = useState('2');
  const [sweepResult, setSweepResult] = useState<Record<string, unknown> | null>(null);

  // 6. CAPA
  const [capaTitle, setCapaTitle] = useState('Cold Chain Excursion Investigation');
  const [capaDesc, setCapaDesc] = useState('Zone Z-CLD exceeded 8C for 20 minutes during pallet staging.');

  const { data: batches = [] } = useQuery({
    queryKey: ['batches'],
    queryFn: () => apiFetch<BatchLot[]>('/api/batches')
  });

  const { data: recalls = [] } = useQuery({
    queryKey: ['compliance-recalls'],
    queryFn: () => apiFetch<Array<Record<string, unknown>>>('/api/pharma-compliance/recalls')
  });

  const { data: controlledLogs = [] } = useQuery({
    queryKey: ['compliance-controlled'],
    queryFn: () => apiFetch<Array<Record<string, unknown>>>('/api/pharma-compliance/controlled-substances')
  });

  const { data: kits = [] } = useQuery({
    queryKey: ['compliance-kits'],
    queryFn: () => apiFetch<Array<Record<string, unknown>>>('/api/pharma-compliance/vaccine-kits')
  });

  const { data: capas = [] } = useQuery({
    queryKey: ['compliance-capas'],
    queryFn: () => apiFetch<Array<Record<string, unknown>>>('/api/pharma-compliance/capas')
  });

  const aggregateSerialsMutation = useMutation({
    mutationFn: () =>
      apiFetch('/api/pharma-compliance/serials/aggregate', {
        method: 'POST',
        body: JSON.stringify({
          batchLotId: batches[0]?.id,
          parentSgtin,
          parentLevel: 4,
          childSgtins: childSgtins.split(/\r?\n/).filter(Boolean),
          childLevel: 1
        })
      }),
    onSuccess: async () => {
      const res = await apiFetch<Record<string, unknown>>(`/api/pharma-compliance/serials/${encodeURIComponent(parentSgtin)}`);
      setSerialHierarchy(res);
    }
  });

  const lookupSerial = async () => {
    const code = lookupSgtin || parentSgtin;
    const res = await apiFetch<Record<string, unknown>>(`/api/pharma-compliance/serials/${encodeURIComponent(code)}`);
    setSerialHierarchy(res);
  };

  const torMutation = useMutation({
    mutationFn: () =>
      apiFetch<Record<string, unknown>>(`/api/pharma-compliance/vaccines/${torBatchId || batches[0]?.id}/tor`, {
        method: 'POST',
        body: JSON.stringify({ exposureMinutes: Number(torMinutes), updatedVvmStage: Number(vvmStage) })
      }),
    onSuccess: (data) => {
      setTorResult(data);
      queryClient.invalidateQueries({ queryKey: ['batches'] });
    }
  });

  const recallMutation = useMutation({
    mutationFn: () =>
      apiFetch('/api/pharma-compliance/recalls', {
        method: 'POST',
        body: JSON.stringify({ batchLotId: recallBatchId || batches[0]?.id, classLevel: 1, reason: recallReason })
      }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['compliance-recalls'] });
      queryClient.invalidateQueries({ queryKey: ['batches'] });
    }
  });

  const dualCustodyMutation = useMutation({
    mutationFn: () =>
      apiFetch('/api/pharma-compliance/controlled-substances/dual-custody', {
        method: 'POST',
        body: JSON.stringify({
          batchLotId: dcBatchId || batches[0]?.id,
          actionType: 'DispenseWitness',
          quantity: Number(dcQty),
          witnessUsername,
          witnessPassword,
          reason: 'Controlled substance 2-person verification'
        })
      }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['compliance-controlled'] })
  });

  const kitMutation = useMutation({
    mutationFn: () =>
      apiFetch('/api/pharma-compliance/vaccine-kits', {
        method: 'POST',
        body: JSON.stringify({
          vaccineBatchId: vaxBatchId || batches[0]?.id,
          diluentBatchId: dilBatchId || batches[1]?.id || batches[0]?.id,
          dosesPerKit: 10,
          kitsCount: Number(kitsCount)
        })
      }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['compliance-kits'] })
  });

  const sweepMutation = useMutation({
    mutationFn: () => apiFetch<Record<string, unknown>>('/api/pharma-compliance/expiry-sweep', { method: 'POST' }),
    onSuccess: (data) => setSweepResult(data)
  });

  const createCapaMutation = useMutation({
    mutationFn: () =>
      apiFetch('/api/pharma-compliance/capas', {
        method: 'POST',
        body: JSON.stringify({
          title: capaTitle,
          sourceType: 'ExcursionAlert',
          batchLotId: batches[0]?.id,
          description: capaDesc
        })
      }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['compliance-capas'] })
  });

  const tabs: Array<{ id: ComplianceTab; label: string; icon: typeof QrCode }> = [
    { id: 'serials', label: 'Serialization (SGTIN)', icon: QrCode },
    { id: 'tor', label: 'Vaccine TOR & VVM', icon: Snowflake },
    { id: 'recall', label: '1-Click Recall', icon: AlertOctagon },
    { id: 'narcotics', label: 'Dual-Custody', icon: KeyRound },
    { id: 'kitting', label: 'Vaccine Kits & Expiry', icon: PackagePlus },
    { id: 'capa', label: 'Deviation & CAPA', icon: ClipboardCheck }
  ];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900">Pharma & Vaccine GxP Compliance</h1>
        <p className="text-sm text-slate-500">DSCSA Serialization, Vaccine TOR/VVM, 1-Click Recall, Narcotics Dual-Custody, Kitting & CAPA</p>
      </div>

      <div className="flex flex-wrap gap-2">
        {tabs.map((t) => {
          const Icon = t.icon;
          const active = tab === t.id;
          return (
            <button
              key={t.id}
              onClick={() => setTab(t.id)}
              className={`inline-flex items-center gap-2 px-3.5 py-2 rounded-lg text-xs font-semibold border transition ${
                active ? 'bg-emerald-600 text-white border-emerald-600' : 'bg-white text-slate-700 border-slate-200 hover:bg-slate-50'
              }`}
            >
              <Icon className="w-4 h-4" />
              {t.label}
            </button>
          );
        })}
      </div>

      {tab === 'serials' && (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
            <h2 className="font-semibold text-slate-800">DSCSA Parent-Child Aggregation (SSCC → SGTIN Vials)</h2>
            <input value={parentSgtin} onChange={(e) => setParentSgtin(e.target.value)} className="w-full px-3 py-2 border rounded-lg text-sm font-mono" />
            <textarea rows={3} value={childSgtins} onChange={(e) => setChildSgtins(e.target.value)} className="w-full px-3 py-2 border rounded-lg text-xs font-mono" />
            <button onClick={() => aggregateSerialsMutation.mutate()} className="px-4 py-2 bg-emerald-600 text-white rounded-lg text-sm font-medium">
              Aggregate Serials
            </button>
          </div>
          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
            <h2 className="font-semibold text-slate-800">Verify & Inspect Serial Hierarchy</h2>
            <div className="flex gap-2">
              <input value={lookupSgtin} onChange={(e) => setLookupSgtin(e.target.value)} placeholder={parentSgtin} className="flex-1 px-3 py-2 border rounded-lg text-sm font-mono" />
              <button onClick={lookupSerial} className="px-4 py-2 bg-indigo-600 text-white rounded-lg text-sm font-medium">Lookup</button>
            </div>
            {serialHierarchy && (
              <pre className="p-3 rounded-lg bg-slate-900 text-emerald-300 text-xs overflow-auto max-h-60">
                {JSON.stringify(serialHierarchy, null, 2)}
              </pre>
            )}
          </div>
        </div>
      )}

      {tab === 'tor' && (
        <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3 max-w-xl">
          <h2 className="font-semibold text-slate-800">Record Vaccine Time-Out-of-Refrigeration (TOR) & VVM Stage</h2>
          <select value={torBatchId || batches[0]?.id || ''} onChange={(e) => setTorBatchId(e.target.value)} className="w-full px-3 py-2 border rounded-lg text-sm bg-white">
            {batches.map((b) => <option key={b.id} value={b.id}>{b.batchNumber} ({b.materialSku})</option>)}
          </select>
          <div className="grid grid-cols-2 gap-2">
            <input type="number" value={torMinutes} onChange={(e) => setTorMinutes(e.target.value)} placeholder="Exposure minutes" className="px-3 py-2 border rounded-lg text-sm" />
            <select value={vvmStage} onChange={(e) => setVvmStage(e.target.value)} className="px-3 py-2 border rounded-lg text-sm bg-white">
              <option value="1">Stage 1 (Good)</option>
              <option value="2">Stage 2 (Usable)</option>
              <option value="3">Stage 3 (Discard Point)</option>
              <option value="4">Stage 4 (Expired)</option>
            </select>
          </div>
          <button onClick={() => torMutation.mutate()} className="px-4 py-2 bg-sky-600 text-white rounded-lg text-sm font-medium">Record Exposure</button>
          {torResult && <pre className="p-3 rounded-lg bg-slate-900 text-sky-300 text-xs">{JSON.stringify(torResult, null, 2)}</pre>}
        </div>
      )}

      {tab === 'recall' && (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
            <h2 className="font-semibold text-rose-700">1-Click Batch Recall & Quarantine Freeze</h2>
            <select value={recallBatchId || batches[0]?.id || ''} onChange={(e) => setRecallBatchId(e.target.value)} className="w-full px-3 py-2 border rounded-lg text-sm bg-white">
              {batches.map((b) => <option key={b.id} value={b.id}>{b.batchNumber} ({b.materialSku})</option>)}
            </select>
            <input value={recallReason} onChange={(e) => setRecallReason(e.target.value)} className="w-full px-3 py-2 border rounded-lg text-sm" />
            <button onClick={() => recallMutation.mutate()} className="px-4 py-2 bg-rose-600 text-white rounded-lg text-sm font-medium">Execute Class I Recall</button>
          </div>
          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-2">
            <h2 className="font-semibold text-slate-800">Recall Ledger</h2>
            {recalls.map((r, idx) => (
              <div key={idx} className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-xs">
                <div className="font-mono font-semibold text-rose-900">{String(r.recallNumber)} • {String(r.batchNumber)} ({String(r.classLevel)})</div>
                <div className="text-rose-700">{String(r.reason)} • Frozen: {String(r.unitsFrozen)} units</div>
              </div>
            ))}
          </div>
        </div>
      )}

      {tab === 'narcotics' && (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
            <h2 className="font-semibold text-slate-800">2-Person Controlled Substance Dual-Custody</h2>
            <select value={dcBatchId || batches[0]?.id || ''} onChange={(e) => setDcBatchId(e.target.value)} className="w-full px-3 py-2 border rounded-lg text-sm bg-white">
              {batches.map((b) => <option key={b.id} value={b.id}>{b.batchNumber}</option>)}
            </select>
            <input type="number" value={dcQty} onChange={(e) => setDcQty(e.target.value)} placeholder="Quantity" className="w-full px-3 py-2 border rounded-lg text-sm" />
            <div className="grid grid-cols-2 gap-2">
              <input value={witnessUsername} onChange={(e) => setWitnessUsername(e.target.value)} placeholder="Witness Username" className="px-3 py-2 border rounded-lg text-sm" />
              <input type="password" value={witnessPassword} onChange={(e) => setWitnessPassword(e.target.value)} placeholder="Witness Password" className="px-3 py-2 border rounded-lg text-sm" />
            </div>
            <button onClick={() => dualCustodyMutation.mutate()} className="px-4 py-2 bg-indigo-600 text-white rounded-lg text-sm font-medium">Verify & Log Dual-Custody</button>
          </div>
          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-2">
            <h2 className="font-semibold text-slate-800">Dual-Custody Audit Log</h2>
            {controlledLogs.map((l, idx) => (
              <div key={idx} className="p-3 rounded-lg bg-slate-50 border text-xs">
                <div className="font-semibold">{String(l.batchNumber)} • {String(l.actionType)} ({String(l.quantity)})</div>
                <div className="text-slate-500">Operator: {String(l.primaryOperator)} • Witness: {String(l.witnessUsername)}</div>
              </div>
            ))}
          </div>
        </div>
      )}

      {tab === 'kitting' && (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
            <h2 className="font-semibold text-slate-800">Vaccine + Diluent Kit Bundling</h2>
            <select value={vaxBatchId || batches[0]?.id || ''} onChange={(e) => setVaxBatchId(e.target.value)} className="w-full px-3 py-2 border rounded-lg text-sm bg-white">
              {batches.map((b) => <option key={b.id} value={b.id}>Vaccine: {b.batchNumber}</option>)}
            </select>
            <select value={dilBatchId || batches[1]?.id || batches[0]?.id || ''} onChange={(e) => setDilBatchId(e.target.value)} className="w-full px-3 py-2 border rounded-lg text-sm bg-white">
              {batches.map((b) => <option key={b.id} value={b.id}>Diluent: {b.batchNumber}</option>)}
            </select>
            <input type="number" value={kitsCount} onChange={(e) => setKitsCount(e.target.value)} placeholder="Kits count" className="w-full px-3 py-2 border rounded-lg text-sm" />
            <div className="flex gap-2">
              <button onClick={() => kitMutation.mutate()} className="px-4 py-2 bg-emerald-600 text-white rounded-lg text-sm font-medium">Assemble Kits</button>
              <button onClick={() => sweepMutation.mutate()} className="px-4 py-2 bg-amber-600 text-white rounded-lg text-sm font-medium">Run Expiry/Retest Sweep</button>
            </div>
            {sweepResult && <pre className="p-2 rounded bg-slate-900 text-amber-300 text-xs">{JSON.stringify(sweepResult, null, 2)}</pre>}
          </div>
          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-2">
            <h2 className="font-semibold text-slate-800">Assembled Vaccine Kits</h2>
            {kits.map((k, idx) => (
              <div key={idx} className="p-3 rounded-lg bg-slate-50 border text-xs">
                <div className="font-mono font-semibold">{String(k.kitNumber)} • {String(k.kitsAssembled)} kits</div>
                <div className="text-slate-500">Vax: {String(k.vaccineBatch)} + Diluent: {String(k.diluentBatch)}</div>
              </div>
            ))}
          </div>
        </div>
      )}

      {tab === 'capa' && (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
            <h2 className="font-semibold text-slate-800">Log 21 CFR Part 11 Deviation / CAPA</h2>
            <input value={capaTitle} onChange={(e) => setCapaTitle(e.target.value)} className="w-full px-3 py-2 border rounded-lg text-sm" />
            <textarea rows={3} value={capaDesc} onChange={(e) => setCapaDesc(e.target.value)} className="w-full px-3 py-2 border rounded-lg text-sm" />
            <button onClick={() => createCapaMutation.mutate()} className="px-4 py-2 bg-emerald-600 text-white rounded-lg text-sm font-medium">Open CAPA</button>
          </div>
          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-2">
            <h2 className="font-semibold text-slate-800">CAPA Register</h2>
            {capas.map((c, idx) => (
              <div key={idx} className="p-3 rounded-lg bg-slate-50 border text-xs">
                <div className="font-mono font-semibold">{String(c.capaNumber)} • {String(c.status)}</div>
                <div className="text-slate-700 font-medium">{String(c.title)}</div>
                <div className="text-slate-500">{String(c.description)}</div>
              </div>
            ))}
          </div>
        </div>
      )}
    </div>
  );
}
