import { useQuery } from '@tanstack/react-query';
import { apiFetch } from '../api/client';

interface AuditLogDto {
  id: string;
  timestampUtc: string;
  username: string;
  action: string;
  entityName: string;
  entityId: string;
  reason?: string;
}

export function AuditLogsPage() {
  const { data: logs } = useQuery({
    queryKey: ['audit-logs'],
    queryFn: () => apiFetch<AuditLogDto[]>('/api/auditlogs?take=50')
  });

  return (
    <div className="space-y-5">
      <div>
        <h1 className="text-2xl font-bold text-slate-900">21 CFR Part 11 Audit Trail</h1>
        <p className="text-sm text-slate-500">Immutable append-only record of all GxP mutations and e-signatures</p>
      </div>

      <div className="bg-white rounded-xl border shadow-sm overflow-x-auto">
        <table className="w-full text-sm text-left">
          <thead className="bg-slate-50 text-xs uppercase text-slate-500 border-b">
            <tr>
              <th className="px-4 py-3">Timestamp (UTC)</th>
              <th className="px-4 py-3">User</th>
              <th className="px-4 py-3">Action</th>
              <th className="px-4 py-3">Entity</th>
              <th className="px-4 py-3">Reason / Notes</th>
            </tr>
          </thead>
          <tbody className="divide-y">
            {logs?.map((l) => (
              <tr key={l.id} className="hover:bg-slate-50">
                <td className="px-4 py-2.5 text-xs font-mono">
                  {new Date(l.timestampUtc).toISOString()}
                </td>
                <td className="px-4 py-2.5 font-medium">{l.username}</td>
                <td className="px-4 py-2.5">
                  <span className="px-2 py-0.5 rounded bg-slate-100 text-xs font-mono">{l.action}</span>
                </td>
                <td className="px-4 py-2.5 text-xs font-mono">{l.entityName}</td>
                <td className="px-4 py-2.5 text-xs text-slate-600">{l.reason ?? '—'}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
