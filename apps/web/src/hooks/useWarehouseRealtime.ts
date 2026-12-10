import { useEffect, useState } from 'react';
import * as signalR from '@microsoft/signalr';
import { useQueryClient } from '@tanstack/react-query';

export interface WarehouseRealtimeEvent {
  eventType: string;
  entityName: string;
  entityId: string;
  summary: string;
  timestampUtc: string;
}

export function useWarehouseRealtime() {
  const queryClient = useQueryClient();
  const [connected, setConnected] = useState(false);
  const [events, setEvents] = useState<WarehouseRealtimeEvent[]>([]);

  useEffect(() => {
    const token = localStorage.getItem('pharma_access_token');
    if (!token) return;

    const apiBase = import.meta.env.VITE_API_URL || '';
    const connection = new signalR.HubConnectionBuilder()
      .withUrl(`${apiBase}/hubs/warehouse`, {
        accessTokenFactory: () => localStorage.getItem('pharma_access_token') || ''
      })
      .withAutomaticReconnect()
      .build();

    connection.on('WarehouseEvent', (evt: WarehouseRealtimeEvent) => {
      setEvents((prev) => [evt, ...prev].slice(0, 20));
      queryClient.invalidateQueries({ queryKey: ['live-inventory'] });
      queryClient.invalidateQueries({ queryKey: ['bins'] });
      queryClient.invalidateQueries({ queryKey: ['movements'] });
      queryClient.invalidateQueries({ queryKey: ['scan-history'] });
      queryClient.invalidateQueries({ queryKey: ['putaway-pending'] });
      queryClient.invalidateQueries({ queryKey: ['shipments'] });
      queryClient.invalidateQueries({ queryKey: ['returns'] });
      queryClient.invalidateQueries({ queryKey: ['sap-logs'] });
    });

    connection
      .start()
      .then(() => setConnected(true))
      .catch(() => setConnected(false));

    connection.onreconnected(() => setConnected(true));
    connection.onclose(() => setConnected(false));

    return () => {
      connection.stop().catch(() => {});
    };
  }, [queryClient]);

  return { connected, events };
}
