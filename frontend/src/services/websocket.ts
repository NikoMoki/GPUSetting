import type { GpuTelemetry } from '@/types';

type TelemetryListener = (telemetry: { gpu: { id: string; model: string; manufacturer: string }; telemetry: GpuTelemetry }) => void;

let ws: WebSocket | null = null;
let listeners = new Set<TelemetryListener>();
let reconnectTimer: any;
let token = '';

export function connectWebSocket(tok: string, onConnect?: () => void, onDisconnect?: () => void) {
  token = tok;
  const url = 'ws://127.0.0.1:47123/api/ws?token=' + encodeURIComponent(token);
  ws = new WebSocket(url);

  ws.onopen = () => {
    reconnectTimer = null;
    onConnect?.();
  };

  ws.onmessage = (event) => {
    try {
      const msg = JSON.parse(event.data as string);
      if (msg.type === 'telemetry') {
        listeners.forEach((cb) => cb(msg));
      }
    } catch {
      // ignore malformed messages
    }
  };

  ws.onclose = () => {
    ws = null;
    onDisconnect?.();
    scheduleReconnect(onConnect, onDisconnect);
  };

  ws.onerror = () => {
    ws?.close();
  };
}

function scheduleReconnect(onConnect?: () => void, onDisconnect?: () => void) {
  if (reconnectTimer) return;
  let attempts = 0;
  reconnectTimer = setInterval(() => {
    attempts++;
    if (attempts > 20) {
      clearInterval(reconnectTimer);
      reconnectTimer = null;
      return;
    }
    try {
      connectWebSocket(token, onConnect, onDisconnect);
    } catch {
      // retry next tick
    }
  }, 3000);
}

export function subscribeToTelemetry(listener: TelemetryListener) {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

export function disconnectWebSocket() {
  if (reconnectTimer) {
    clearInterval(reconnectTimer);
    reconnectTimer = null;
  }
  ws?.close();
  ws = null;
  listeners = new Set();
}

export function isWebSocketConnected(): boolean {
  return ws?.readyState === WebSocket.OPEN;
}
