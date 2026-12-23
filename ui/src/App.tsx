import { useCallback, useEffect, useRef, useState } from 'react';
import { AnimatePresence, motion } from 'motion/react';
import { Check, Minus, X } from 'lucide-react';
import type { AppConfig, BackdropStyle, DaemonState, PageId } from './types';
import { api, hostWindow } from './api';
import { Sidebar } from './components/Sidebar';
import { OverviewPage } from './pages/OverviewPage';
import { AutomationPage } from './pages/AutomationPage';
import { PowerControlsPage } from './pages/PowerControlsPage';
import { HealthPage } from './pages/HealthPage';
import { HistoryPage } from './pages/HistoryPage';

const PAGE_TITLES: Record<PageId, string> = {
  overview: 'Overview',
  automation: 'Automation',
  power: 'Power Controls',
  health: 'Battery & Health',
  history: 'History',
};

const PAGE_ORDER: PageId[] = ['overview', 'automation', 'power', 'health', 'history'];

export function App() {
  const [state, setState] = useState<DaemonState | null>(null);
  const [page, setPage] = useState<PageId>('overview');
  const [backdrop, setBackdrop] = useState<BackdropStyle>(
    window.__PG_BRIDGE__?.backdrop ?? 'Acrylic',
  );
  const [toast, setToast] = useState<string>('');
  const [busyPassword, setBusyPassword] = useState(false);
  const [busyAction, setBusyAction] = useState<string | null>(null);
  const toastTimer = useRef<number | null>(null);

  const showToast = useCallback((msg: string) => {
    setToast(msg);
    if (toastTimer.current) window.clearTimeout(toastTimer.current);
    toastTimer.current = window.setTimeout(() => setToast(''), 2400);
  }, []);

  const refreshState = useCallback(async () => {
    try {
      const next = await api.getState();
      setState(next);
      if (next.config?.BackdropStyle) {
        setBackdrop(next.config.BackdropStyle);
      }
    } catch {
      // Retry on next interval
    }
  }, []);

  // Adaptive polling: 1s during active countdown, 2.5s normally
  const isCountingDown = Boolean(
    state && (state.graceCountdown > 0 || state.testSleepCountdown > 0),
  );

  useEffect(() => {
    refreshState();
    const id = window.setInterval(refreshState, isCountingDown ? 1000 : 2500);
    return () => window.clearInterval(id);
  }, [refreshState, isCountingDown]);

  // Keyboard shortcuts: 1-5 switch pages seamlessly
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      const tag = (e.target as HTMLElement)?.tagName;
      if (tag === 'INPUT' || tag === 'TEXTAREA') return;
      const idx = Number(e.key) - 1;
      if (idx >= 0 && idx < PAGE_ORDER.length) {
        setPage(PAGE_ORDER[idx]);
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);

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
      showToast(style === 'Acrylic' ? 'Liquid Glass' : style);
    },
    [handleSaveConfig, showToast],
  );

  const handleSetPowerMode = useCallback(
    async (mode: number) => {
      setState((prev) =>
        prev ? { ...prev, windowsSettings: { ...prev.windowsSettings, PowerMode: mode } } : prev,
      );
      const res = await api.setPowerMode(mode);
      showToast(res.ok ? 'Power mode updated' : 'Failed');
      refreshState();
    },
    [refreshState, showToast],
  );

  const handleSetWinPower = useCallback(
    async (sub: string, setting: string, isAc: boolean, value: number) => {
      const res = await api.setWinPower(sub, setting, isAc, value);
      showToast(res.ok ? 'Updated' : 'Failed');
      refreshState();
    },
    [refreshState, showToast],
  );

  const handleSetHibernateDc = useCallback(
    async (minutes: number) => {
      const res = await api.setHibernateDc(minutes);
      showToast(res.ok ? (minutes === 0 ? 'Hibernate: Never' : `Hibernate: ${minutes}m`) : 'Failed');
      refreshState();
    },
    [refreshState, showToast],
  );

  const handleSetUnattendedAc = useCallback(
    async (seconds: number) => {
      const res = await api.setUnattendedAc(seconds);
      showToast(
        res.ok ? (seconds === 0 ? 'Unattended: Never' : `Unattended: ${seconds / 60}m`) : 'Failed',
      );
      refreshState();
    },
    [refreshState, showToast],
  );

  const handleSetWakePassword = useCallback(
    async (require: boolean) => {
      setBusyPassword(true);
      showToast('Waiting for Windows UAC...');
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
      showToast(res.ok ? `${name === 'wake' ? 'Wake on AC' : 'Startup'} ${enabled ? 'ON' : 'OFF'}` : 'Failed');
      refreshState();
    },
    [refreshState, showToast],
  );

  const handleAction = useCallback(
    async (action: string, minutes?: number) => {
      const trackBusy = action === 'battery-report' || action === 'optimize-all';
      if (trackBusy) {
        setBusyAction(action);
        if (action === 'battery-report') showToast('Generating battery report...');
      }
      try {
        const res = await api.runAction(action, minutes);
        if (res.message) showToast(res.message);
      } finally {
        if (trackBusy) setBusyAction((curr) => (curr === action ? null : curr));
        refreshState();
      }
    },
    [refreshState, showToast],
  );

  const shellClass =
    backdrop === 'Solid'
      ? 'glass-shell-solid'
      : backdrop === 'Mica'
        ? 'glass-shell-mica'
        : 'glass-shell-acrylic';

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

      <div className="flex min-w-0 flex-1 flex-col overflow-hidden">
        {/* Ultra-Clean Minimal Draggable Top Bar */}
        <header
          onMouseDown={(e) => {
            if (e.button === 0 && (e.target as HTMLElement).closest('button') === null) {
              hostWindow.startDrag();
            }
          }}
          className="flex h-[58px] shrink-0 items-center justify-between px-7 pt-2 cursor-default"
        >
          <AnimatePresence mode="wait">
            <motion.h1
              key={page}
              initial={{ opacity: 0, y: 4 }}
              animate={{ opacity: 1, y: 0 }}
              exit={{ opacity: 0, y: -4 }}
              transition={{ duration: 0.14 }}
              className="text-[18px] font-semibold tracking-tight text-white"
            >
              {PAGE_TITLES[page]}
            </motion.h1>
          </AnimatePresence>

          <div className="flex items-center gap-3">
            <AnimatePresence>
              {toast && (
                <motion.div
                  initial={{ opacity: 0, y: -8, scale: 0.92 }}
                  animate={{ opacity: 1, y: 0, scale: 1 }}
                  exit={{ opacity: 0, y: -6, scale: 0.94 }}
                  transition={{ type: 'spring', stiffness: 520, damping: 32 }}
                  className="inline-flex items-center gap-1.5 rounded-full bg-white/[0.1] border border-white/[0.14] px-3 py-1 text-[11.5px] font-medium text-zinc-100 shadow-sm"
                >
                  <Check size={12} strokeWidth={2.2} className="text-emerald-400" />
                  {toast}
                </motion.div>
              )}
            </AnimatePresence>

            <div className="flex items-center gap-1">
              <motion.button
                type="button"
                whileTap={{ scale: 0.9 }}
                title="Minimize"
                onClick={() => hostWindow.minimize()}
                className="flex h-8 w-8 items-center justify-center rounded-lg text-zinc-400 hover:bg-white/[0.08] hover:text-white transition-colors cursor-pointer"
              >
                <Minus size={14} strokeWidth={1.8} />
              </motion.button>
              <motion.button
                type="button"
                whileTap={{ scale: 0.9 }}
                title="Close window (Daemon keeps running in tray)"
                onClick={() => hostWindow.close()}
                className="flex h-8 w-8 items-center justify-center rounded-lg text-zinc-400 hover:bg-rose-500/80 hover:text-white transition-colors cursor-pointer"
              >
                <X size={14} strokeWidth={1.8} />
              </motion.button>
            </div>
          </div>
        </header>

        {/* Generous Content Stage (vertical-only scroll + Motion layoutScroll) */}
        <motion.main
          layoutScroll
          className={`min-h-0 flex-1 overflow-x-hidden overscroll-x-none touch-pan-y px-7 pt-2 pb-6 ${
            page === 'history' ? 'overflow-hidden' : 'overflow-y-auto'
          }`}
        >
          {!state ? (
            <div className="flex h-full items-center justify-center text-[13px] text-zinc-500">
              Connecting...
            </div>
          ) : (
            <AnimatePresence mode="wait">
              <div
                key={page}
                className={
                  page === 'history'
                    ? 'h-full min-h-0 w-full overflow-hidden'
                    : 'w-full overflow-x-hidden'
                }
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
                    busyAction={busyAction}
                  />
                )}
                {page === 'automation' && (
                  <AutomationPage
                    state={state}
                    onSaveConfig={handleSaveConfig}
                    onSetWakeTask={(en) => handleSetTask('wake', en)}
                    onAction={handleAction}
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
                {page === 'health' && (
                  <HealthPage state={state} onAction={handleAction} busyAction={busyAction} />
                )}
                {page === 'history' && <HistoryPage state={state} onAction={handleAction} />}
              </div>
            </AnimatePresence>
          )}
        </motion.main>
      </div>
    </div>
  );
}
