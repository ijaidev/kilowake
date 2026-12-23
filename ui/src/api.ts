import type { AppConfig, BackdropStyle, DaemonState, LogFilter, SimpleResponse } from './types';

function getBridge() {
  return window.__PG_BRIDGE__ ?? { url: '', token: '', backdrop: 'Acrylic' as BackdropStyle };
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const { url, token } = getBridge();
  if (!url) throw new Error('Daemon bridge not initialized');
  const res = await fetch(`${url}${path}`, {
    ...init,
    headers: {
      'Content-Type': 'application/json',
      'X-PG-Token': token,
      ...(init?.headers ?? {}),
    },
  });
  return (await res.json()) as T;
}

export const api = {
  getState: () => request<DaemonState>('/api/state'),
  getLogs: (filter: LogFilter) =>
    request<{ lines: string[] }>(`/api/logs?filter=${encodeURIComponent(filter)}`),
  saveConfig: (cfg: AppConfig) =>
    request<SimpleResponse>('/api/config', { method: 'POST', body: JSON.stringify(cfg) }),
  setPowerMode: (mode: number) =>
    request<SimpleResponse>('/api/power-mode', { method: 'POST', body: JSON.stringify({ mode }) }),
  setWinPower: (sub: string, setting: string, isAc: boolean, value: number) =>
    request<SimpleResponse>('/api/win-power', {
      method: 'POST',
      body: JSON.stringify({ sub, setting, isAc, value }),
    }),
  setHibernateDc: (minutes: number) =>
    request<SimpleResponse>('/api/hibernate-dc', { method: 'POST', body: JSON.stringify({ minutes }) }),
  setUnattendedAc: (seconds: number) =>
    request<SimpleResponse>('/api/unattended-ac', { method: 'POST', body: JSON.stringify({ seconds }) }),
  setWakePassword: (value: boolean) =>
    request<SimpleResponse>('/api/wake-password', { method: 'POST', body: JSON.stringify({ value }) }),
  setTask: (name: 'wake' | 'startup', enabled: boolean) =>
    request<SimpleResponse>('/api/task', { method: 'POST', body: JSON.stringify({ name, enabled }) }),
  runAction: (action: string, minutes?: number) =>
    request<SimpleResponse>('/api/action', {
      method: 'POST',
      body: JSON.stringify({ action, minutes: minutes ?? 0 }),
    }),
};

export const hostWindow = {
  startDrag: () => window.chrome?.webview?.postMessage({ type: 'drag' }),
  minimize: () => window.chrome?.webview?.postMessage({ type: 'minimize' }),
  close: () => window.chrome?.webview?.postMessage({ type: 'close' }),
  setBackdrop: (style: BackdropStyle) =>
    window.chrome?.webview?.postMessage({ type: 'backdrop', style }),
};

export function formatDuration(seconds: number): string {
  if (seconds < 60) return `${Math.round(seconds)}s`;
  const m = Math.floor(seconds / 60);
  const s = Math.floor(seconds % 60);
  if (m < 60) return `${m}m ${s}s`;
  return `${Math.floor(m / 60)}h ${m % 60}m`;
}
