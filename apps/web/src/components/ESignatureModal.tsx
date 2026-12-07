import React, { useState } from 'react';
import { ShieldAlert, X } from 'lucide-react';

interface ESignatureModalProps {
  open: boolean;
  batchNumber: string;
  onClose: () => void;
  onSubmit: (payload: { action: number; notes: string; password: string; reason: string }) => Promise<void>;
}

export function ESignatureModal({ open, batchNumber, onClose, onSubmit }: ESignatureModalProps) {
  const [action, setAction] = useState(1); // 1=ReleaseToApproved, 2=PlaceOnHold, 3=Reject
  const [notes, setNotes] = useState('');
  const [reason, setReason] = useState('COA verified and QC analytical specs met');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  if (!open) return null;

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      await onSubmit({ action, notes, password, reason });
      setPassword('');
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'E-signature failed');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 p-4">
      <div className="bg-white rounded-xl shadow-xl max-w-md w-full p-6 space-y-4">
        <div className="flex items-center justify-between border-b pb-3">
          <div className="flex items-center gap-2 text-slate-900 font-semibold">
            <ShieldAlert className="w-5 h-5 text-amber-600" />
            21 CFR Part 11 Electronic Signature
          </div>
          <button onClick={onClose} className="text-slate-400 hover:text-slate-600">
            <X className="w-5 h-5" />
          </button>
        </div>

        <p className="text-xs text-slate-600">
          Batch: <span className="font-mono font-semibold text-slate-900">{batchNumber}</span>
        </p>

        {error && (
          <div className="p-2.5 rounded bg-red-50 border border-red-200 text-xs text-red-700">
            {error}
          </div>
        )}

        <form onSubmit={handleSubmit} className="space-y-3">
          <div>
            <label className="block text-xs font-medium text-slate-700 mb-1">QA Disposition</label>
            <select
              value={action}
              onChange={(e) => setAction(Number(e.target.value))}
              className="w-full border rounded-lg px-3 py-2 text-sm"
            >
              <option value={1}>Release to Approved Storage</option>
              <option value={2}>Place On Hold</option>
              <option value={3}>Reject / Scrap</option>
            </select>
          </div>

          <div>
            <label className="block text-xs font-medium text-slate-700 mb-1">QA Notes</label>
            <input
              type="text"
              value={notes}
              onChange={(e) => setNotes(e.target.value)}
              placeholder="e.g., QC Lab Report #4412 passed"
              className="w-full border rounded-lg px-3 py-2 text-sm"
              required
            />
          </div>

          <div>
            <label className="block text-xs font-medium text-slate-700 mb-1">E-Signature Reason</label>
            <input
              type="text"
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              className="w-full border rounded-lg px-3 py-2 text-sm"
              required
            />
          </div>

          <div>
            <label className="block text-xs font-medium text-slate-700 mb-1">Confirm Password</label>
            <input
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder="Re-enter your password to sign"
              className="w-full border rounded-lg px-3 py-2 text-sm"
              required
            />
          </div>

          <div className="flex justify-end gap-2 pt-2">
            <button
              type="button"
              onClick={onClose}
              className="px-4 py-2 text-sm rounded-lg border hover:bg-slate-50"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={submitting}
              className="px-4 py-2 text-sm rounded-lg bg-emerald-600 hover:bg-emerald-700 text-white font-medium disabled:opacity-50"
            >
              {submitting ? 'Signing...' : 'Sign & Execute'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}
