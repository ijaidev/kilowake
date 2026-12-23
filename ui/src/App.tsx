import { useCallback, useEffect, useRef, useState } from 'react';
import { AnimatePresence, motion } from 'motion/react';
import { Minus, X } from 'lucide-react';
import type { AppConfig, BackdropStyle, DaemonState, PageId } from './types';
import { api, hostWindow } from './api';
import { Sidebar } from './components/Sidebar';
import { OverviewPage } from './pages/OverviewPage';
import { AutomationPage } from './pages/AutomationPage';
import { PowerControlsPage } from './pages/PowerControlsPage';
import { HealthPage } from './pages/HealthPage';
import { HistoryPage } from './pages/HistoryPage';

const PAGE_META: Record<PageId, { title: string; subtitle: string }> = {
  overview: { title: 'Overview', subtitle: 'Live telemetry & quick controls' },
  automation: { title: 'Automation', subtitle: 'Auto-sleep thresholds, wake-on-AC & hooks' },
  power: { title: 'Power Controls', subtitle: 'Windows lid, buttons, timeouts & wake lock' },
  health: { title: 'Battery & Health', subtitle: 'Kernel IOCTL diagnostics & Wake-on-AC readiness' },
  history: { title: 'History', subtitle: 'Power backup outages, trend & event triggers' },
};

export function App() {
  const [state, setState] = useState<DaemonState | null>(null);
  const [page, setPage] = useState<PageId>('overview');
  const [backdrop, setBackdrop] = useState<BackdropStyle>(
    window.__PG_BRIDGE__?.backdrop ?? 'Acrylic',
  );
  const [toast, setToast] = useState<string>('');
  const [busyPassword, setBusyPassword] = useState(false);
  const toastTimer = useRef<number | null>(null);

  const showToast = useCallback((msg: string) => {
    setToast(msg);
    if (toastTimer.current) window.clearTimeout(toastTimer.current);
    toastTimer.current = window.setTimeout(() => setToast(''), 2800);
  }, []);

  const refreshState = useCallback(async () => {
    try {
      const next = await api.getState();
      setState(next);
      if (next.config?.BackdropStyle) {
        setBackdrop(next.config.BackdropStyle);
      }
    } catch {
      // Transient retry on next poll
    }
  }, []);

  useEffect(() => {
    refreshState();
    const id = window.setInterval(refreshState, 2000);
    return () => window.clearInterval(id);
  }, [refreshState]);

  const handleSaveConfig = useCallback(
    async (patch: Partial<AppConfig>) => {
      if (!state) return;
      const merged: AppConfig = { ...state.config, ...patch };
      setState((prev) => (prev ? { ...prev, config: merged } : prev));
      const res = await api.saveConfig(merged);
      if (res.ok) showToast('Saved');
      refreshState();
    },
    [state, refreshState, showToast],
  );

  const handleBackdropChange = useCallback(
    async (style: BackdropStyle) => {
      setBackdrop(style);
      hostWindow.setBackdrop(style);
      await handleSaveConfig({ BackdropStyle: style });
      showToast(`Material: ${style === 'Acrylic' ? 'Liquid Glass' : style}`);
    },
    [handleSaveConfig, showToast],
  );

  const handleSetPowerMode = useCallback(
    async (mode: number) => {
      setState((prev) =>
        prev ? { ...prev, windowsSettings: { ...prev.windowsSettings, PowerMode: mode } } : prev,
      );
      const res = await api.setPowerMode(mode);
      showToast(res.ok ? 'Power mode updated' : 'Failed to switch mode');
      refreshState();
    },
    [refreshState, showToast],
  );

  const handleSetWinPower = useCallback(
    async (sub: string, setting: string, isAc: boolean, value: number) => {
      const res = await api.setWinPower(sub, setting, isAc, value);
      showToast(res.ok ? 'Power policy updated' : 'Failed to apply');
      refreshState();
    },
    [refreshState, showToast],
  );

  const handleSetHibernateDc = useCallback(
    async (minutes: number) => {
      const res = await api.setHibernateDc(minutes);
      showToast(res.ok ? (minutes === 0 ? 'Hibernate DC: Never' : `Hibernate DC: ${minutes}m`) : 'Failed');
      refreshState();
    },
    [refreshState, showToast],
  );

  const handleSetUnattendedAc = useCallback(
    async (seconds: number) => {
      const res = await api.setUnattendedAc(seconds);
      showToast(res.ok ? (seconds === 0 ? 'Unattended AC: Never' : `Unattended AC: ${seconds / 60}m`) : 'Failed');
      refreshState();
    },
    [refreshState, showToast],
  );

  const handleSetWakePassword = useCallback(
    async (require: boolean) => {
      setBusyPassword(true);
      showToast('Waiting for Windows permission...');
      try {
        const res = await api.setWakePassword(require);
        showToast(res.message ?? (res.ok ? 'Updated' : 'Cancelled'));
      } finally {
        setBusyPassword(false);
        refreshState();
      }
    },
    [refreshState, showToast],
  );

  const handleSetTask = useCallback(
    async (name: 'wake' | 'startup', enabled: boolean) => {
      const res = await api.setTask(name, enabled);
      showToast(res.ok ? `${name === 'wake' ? 'Wake on AC' : 'Login startup'} ${enabled ? 'ON' : 'OFF'}` : 'Update failed');
      refreshState();
    },
    [refreshState, showToast],
  );

  const handleAction = useCallback(
    async (action: string, minutes?: number) => {
      const res = await api.runAction(action, minutes);
      if (res.message) showToast(res.message);
      refreshState();
    },
    [refreshState, showToast],
  );

  const shellClass =
    backdrop === 'Solid'
      ? 'glass-shell-solid'
      : backdrop === 'Mica'
        ? 'glass-shell-mica'
        : 'glass-shell-acrylic';

  const meta = PAGE_META[page];

  return (
    <div className={`flex h-screen w-screen overflow-hidden text-zinc-100 ${shellClass}`}>
      <Sidebar
        activePage={page}
        onNavigate={setPage}
        statusText={state?.statusText ?? 'Connecting...'}
        statusTone={state?.statusTone ?? 'neutral'}
        backdrop={backdrop}
        onBackdropChange={handleBackdropChange}
        daemonRamMb={state?.daemonRamMb ?? 0}
      />

      <div className="flex min-w-0 flex-1 flex-col">
        {/* Minimal Draggable Frameless Header */}
        <header
          onMouseDown={(e) => {
            if (e.button === 0 && (e.target as HTMLElement).closest('button') === null) {
              hostWindow.startDrag();
            }
          }}
          className="flex h-[54px] shrink-0 items-center justify-between px-5 pt-2 cursor-default"
        >
          <div className="leading-tight">
            <h1 className="text-[16px] font-semibold tracking-tight text-white">{meta.title}</h1>
            <p className="text-[11px] text-zinc-400">{meta.subtitle}</p>
          </div>

          <div className="flex items-center gap-3">
            <AnimatePresence>
              {toast && (
                <motion.span
                  initial={{ opacity: 0, y: -4, scale: 0.96 }}
                  animate={{ opacity: 1, y: 0, scale: 1 }}
                  exit={{ opacity: 0, y: -4, scale: 0.96 }}
                  transition={{ duration: 0.16 }}
                  className="rounded-full bg-white/[0.1] border border-white/[0.12] px-2.5 py-0.5 text-[11px] font-medium text-zinc-100"
                >
                  {toast}
                </motion.span>
              )}
            </AnimatePresence>

            <div className="flex items-center gap-1">
              <button
                type="button"
                title="Minimize"
                onClick={() => hostWindow.minimize()}
                className="flex h-7 w-7 items-center justify-center rounded-md text-zinc-400 hover:bg-white/[0.09] hover:text-white transition-colors cursor-pointer"
              >
                <Minus size={14} strokeWidth={1.8} />
              </button>
              <button
                type="button"
                title="Close window (Daemon stays running in system tray)"
                onClick={() => hostWindow.close()}
                className="flex h-7 w-7 items-center justify-center rounded-md text-zinc-400 hover:bg-rose-500/80 hover:text-white transition-colors cursor-pointer"
              >
                <X size={14} strokeWidth={1.8} />
              </button>
            </div>
          </div>
        </header>

        {/* Page Stage with Smooth Spring Entrance */}
        <main className="min-h-0 flex-1 overflow-y-auto px-5 pt-2 pb-4">
          {!state ? (
            <div className="flex h-full items-center justify-center text-[13px] text-zinc-400">
              Connecting to PowerGuard Daemon...
            </div>
          ) : (
            <AnimatePresence mode="wait">
              <motion.div
                key={page}
                initial={{ opacity: 0, y: 8 }}
                animate={{ opacity: 1, y: 0 }}
                exit={{ opacity: 0, y: -6 }}
                transition={{ duration: 0.16, ease: [0.22, 1, 0.36, 1] }}
                className={page === 'history' ? 'h-full' : ''}
              >
                {page === 'overview' && (
                  <OverviewPage
                    state={state}
                    onSaveConfig={handleSaveConfig}
                    onSetPowerMode={handleSetPowerMode}
                    onSetWakeTask={(en) => handleSetTask('wake', en)}
                    onSetWakePassword={handleSetWakePassword}
                    onAction={handleAction}
                    busyPassword={busyPassword}
                  />
                )}
                {page === 'automation' && (
                  <AutomationPage
                    state={state}
                    onSaveConfig={handleSaveConfig}
                    onSetWakeTask={(en) => handleSetTask('wake', en)}
                  />
                )}
                {page === 'power' && (
                  <PowerControlsPage
                    state={state}
                    onSetWinPower={handleSetWinPower}
                    onSetHibernateDc={handleSetHibernateDc}
                    onSetUnattendedAc={handleSetUnattendedAc}
                    onSetWakePassword={handleSetWakePassword}
                    onSetStartupTask={(en) => handleSetTask('startup', en)}
                    busyPassword={busyPassword}
                  />
                )}
                {page === 'health' && <HealthPage state={state} onAction={handleAction} />}
                {page === 'history' && <HistoryPage state={state} onAction={handleAction} />}
              </motion.div>
            </AnimatePresence>
          )}
        </main>
      </div>
    </div>
  );
}
