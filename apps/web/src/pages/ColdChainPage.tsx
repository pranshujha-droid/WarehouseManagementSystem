import React, { useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { apiFetch } from '../api/client';
import type { AgentChatResponse } from '../types/wms';

interface AlertDto {
  id: string;
  zoneCode: string;
  zoneName: string;
  severity: string;
  recordedTempCelsius: number;
  allowedRange: string;
  status: string;
  createdAtUtc: string;
}

interface ZoneDto {
  id: string;
  code: string;
  name: string;
}

export function ColdChainPage() {
  const qc = useQueryClient();
  const [zoneId, setZoneId] = useState('');
  const [sensorId, setSensorId] = useState('');
  const [temp, setTemp] = useState('');
  const [humidity, setHumidity] = useState('');
  const [triageOutput, setTriageOutput] = useState<string | null>(null);

  const { data: zones } = useQuery({
    queryKey: ['dashboard-zones'],
    queryFn: () => apiFetch<ZoneDto[]>('/api/dashboard/zones')
  });

  const { data: alerts } = useQuery({
    queryKey: ['excursion-alerts'],
    queryFn: () => apiFetch<AlertDto[]>('/api/coldchain/alerts')
  });

  const simulateReading = async (e: React.FormEvent) => {
    e.preventDefault();
    const targetZone = zoneId || zones?.find((z) => z.code === 'Z-CLD')?.id || zones?.[0]?.id;
    if (!targetZone) return;

    await apiFetch('/api/coldchain/readings', {
      method: 'POST',
      body: JSON.stringify({
        zoneId: targetZone,
        sensorId: sensorId.trim(),
        temperatureCelsius: Number(temp),
        humidityPercent: humidity ? Number(humidity) : null
      })
    });
    qc.invalidateQueries({ queryKey: ['excursion-alerts'] });
    qc.invalidateQueries({ queryKey: ['dashboard-summary'] });
  };

  const runMafTriage = async (alert: AlertDto) => {
    const res = await apiFetch<AgentChatResponse>('/api/agents/workflows/excursion-triage', {
      method: 'POST',
      body: JSON.stringify({
        zoneCode: alert.zoneCode,
        recordedTempCelsius: alert.recordedTempCelsius,
        allowedRange: alert.allowedRange
      })
    });
    setTriageOutput(res.reply);
  };

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-bold text-slate-900">Cold Chain & Excursion Monitoring</h1>

      <form onSubmit={simulateReading} className="bg-white rounded-xl border p-5 shadow-sm flex flex-wrap gap-3 items-end">
        <div>
          <label className="block text-xs font-medium text-slate-600 mb-1">Zone</label>
          <select
            value={zoneId || zones?.find((z) => z.code === 'Z-CLD')?.id || ''}
            onChange={(e) => setZoneId(e.target.value)}
            className="border rounded-lg px-3 py-2 text-sm"
          >
            {zones?.map((z) => (
              <option key={z.id} value={z.id}>
                {z.code} — {z.name}
              </option>
            ))}
          </select>
        </div>
        <div>
          <label className="block text-xs font-medium text-slate-600 mb-1">Sensor ID</label>
          <input
            value={sensorId}
            onChange={(e) => setSensorId(e.target.value)}
            placeholder="SENS-CLD-01"
            className="border rounded-lg px-3 py-2 text-sm w-32"
            required
          />
        </div>
        <div>
          <label className="block text-xs font-medium text-slate-600 mb-1">Temp (°C)</label>
          <input
            type="number"
            step="0.1"
            value={temp}
            onChange={(e) => setTemp(e.target.value)}
            className="border rounded-lg px-3 py-2 text-sm w-28"
            required
          />
        </div>
        <div>
          <label className="block text-xs font-medium text-slate-600 mb-1">Humidity (%)</label>
          <input
            type="number"
            step="0.1"
            value={humidity}
            onChange={(e) => setHumidity(e.target.value)}
            className="border rounded-lg px-3 py-2 text-sm w-24"
          />
        </div>
        <button className="px-4 py-2 rounded-lg bg-amber-600 hover:bg-amber-700 text-white text-sm font-medium">
          Record Sensor Reading
        </button>
      </form>

      {triageOutput && (
        <div className="bg-indigo-50 border border-indigo-200 rounded-xl p-4 text-sm text-indigo-950 whitespace-pre-wrap">
          <div className="font-semibold text-indigo-700 mb-1">MAF Multi-Agent Excursion Triage Output:</div>
          {triageOutput}
        </div>
      )}

      <div className="bg-white rounded-xl border p-5 shadow-sm space-y-3">
        <h2 className="font-semibold text-slate-900">Excursion Alerts</h2>
        {alerts?.length === 0 && <div className="text-sm text-slate-500">No excursions recorded.</div>}
        {alerts?.map((a) => (
          <div key={a.id} className="border rounded-lg p-3 flex items-center justify-between text-sm">
            <div>
              <span className="font-semibold text-red-700">{a.severity}</span> • {a.zoneCode} recorded{' '}
              <span className="font-mono font-bold">{a.recordedTempCelsius}°C</span> (Allowed: {a.allowedRange})
            </div>
            <button
              onClick={() => runMafTriage(a)}
              className="px-3 py-1.5 rounded bg-indigo-600 hover:bg-indigo-700 text-white text-xs font-medium"
            >
              Run AI QA Triage
            </button>
          </div>
        ))}
      </div>
    </div>
  );
}
