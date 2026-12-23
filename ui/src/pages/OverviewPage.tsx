import {
  Clock,
  FileText,
  Flame,
  Gauge,
  Leaf,
  Lock,
  MonitorOff,
  Moon,
  Sun,
  X,
  Zap,
} from 'lucide-react';
import type { AppConfig, DaemonState } from '../types';
import { BatteryGauge } from '../components/BatteryGauge';
import { GlassButton, SegmentedControl, Toggle } from '../components/Controls';

export function OverviewPage({
  state,
  onSaveConfig,
  onSetPowerMode,
  onSetWakeTask,
  onSetWakePassword,
  onAction,
  busyPassword,
}: {
  state: DaemonState;
  onSaveConfig: (patch: Partial<AppConfig>) => void;
  onSetPowerMode: (mode: number) => void;
  onSetWakeTask: (enabled: boolean) => void;
  onSetWakePassword: (require: boolean) => void;
  onAction: (action: string, minutes?: number) => void;
  busyPassword: boolean;
}) {
  const { telemetry: t, hardware: hw, config: cfg, windowsSettings: ws } = state;
  const isSnoozed = state.snoozeRemainingMin > 0;

  const gaugeTone = t.IsOnAC
    ? 'emerald'
    : isSnoozed
      ? 'white'
      : t.HasBattery && t.Percent <= cfg.BatteryThresholdPercent
        ? 'rose'
        : 'amber';

  const gaugeCaption = t.IsOnAC
    ? t.Charging
      ? 'Charging'
      : 'AC Power'
    : isSnoozed
      ? 'Snoozed'
      : t.Percent <= cfg.BatteryThresholdPercent
        ? 'Low'
        : 'Battery';

  const etaLabel =
    t.IsUnplugged && t.MinutesToThreshold > 0
      ? t.MinutesToThreshold >= 60
        ? `~${Math.floor(t.MinutesToThreshold / 60)}h ${t.MinutesToThreshold % 60}m to ${cfg.BatteryThresholdPercent}%`
        : `~${t.MinutesToThreshold}m to ${cfg.BatteryThresholdPercent}%`
      : null;

  const pillColors =
    state.statusTone === 'green'
      ? 'bg-emerald-500/12 text-emerald-300 border-emerald-400/20'
      : state.statusTone === 'amber'
        ? 'bg-amber-500/12 text-amber-300 border-amber-400/20'
        : state.statusTone === 'rose'
          ? 'bg-rose-500/15 text-rose-300 border-rose-400/25'
          : 'bg-white/[0.07] text-zinc-200 border-white/[0.1]';

  const dotColors =
    state.statusTone === 'green'
      ? 'bg-emerald-400'
      : state.statusTone === 'amber'
        ? 'bg-amber-400'
        : state.statusTone === 'rose'
          ? 'bg-rose-400'
          : 'bg-zinc-300';

  return (
    <div className="flex flex-col gap-3">
      {/* Hero Liquid Glass Battery Card */}
      <div className="glass-card rounded-2xl px-5 py-4 flex items-center gap-5">
        <BatteryGauge
          percent={t.HasBattery ? t.ExactPercent : 100}
          threshold={cfg.BatteryThresholdPercent}
          tone={gaugeTone}
          caption={gaugeCaption}
        />

        <div className="min-w-0 flex-1">
          <div className="flex items-center justify-between gap-3">
            <h2 className="tabular text-[20px] font-semibold tracking-tight text-white truncate">
              {t.StatusLabel}
            </h2>
            {state.graceCountdown > 0 ? (
              <GlassButton variant="danger" onClick={() => onAction('cancel-sleep')}>
                <X size={13} strokeWidth={2} />
                Cancel Sleep ({state.graceCountdown}s)
              </GlassButton>
            ) : (
              <span
                className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-[11px] font-medium shrink-0 ${pillColors}`}
              >
                <span className={`h-1.5 w-1.5 rounded-full ${dotColors}`} />
                {state.statusText}
              </span>
            )}
          </div>

          {/* Crisp Telemetry Chips */}
          <div className="mt-2.5 flex flex-wrap items-center gap-2 text-[11.5px] text-zinc-400 tabular">
            {t.HasBattery && (
              <span className="glass-inset rounded-md px-2 py-0.5 text-zinc-300">
                {(t.RemainingCapacityMwh / 1000).toFixed(1)} / {(t.MaxCapacityMwh / 1000).toFixed(1)} Wh
              </span>
            )}
            {hw.Available && hw.VoltageMv > 0 && (
              <span className="glass-inset rounded-md px-2 py-0.5 text-zinc-300">
                {(hw.VoltageMv / 1000).toFixed(2)} V
              </span>
            )}
            {hw.Available && (
              <span className="glass-inset rounded-md px-2 py-0.5 text-zinc-300">
                Health {hw.HealthPercent.toFixed(0)}%
              </span>
            )}
            {etaLabel && (
              <span className="rounded-md bg-amber-500/12 border border-amber-400/20 px-2 py-0.5 text-amber-300">
                {etaLabel}
              </span>
            )}
          </div>
        </div>
      </div>

      {/* Windows 11 Power Mode Bar */}
      <div className="glass-card rounded-xl px-4 py-3 flex items-center justify-between gap-4">
        <div className="flex items-center gap-3 min-w-0">
          <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-lg bg-white/[0.05] border border-white/[0.08] text-zinc-200">
            <Gauge size={15} strokeWidth={1.7} />
          </div>
          <div className="min-w-0">
            <div className="text-[13px] font-medium text-zinc-100 leading-tight">
              Windows Power Mode
            </div>
            <div className="text-[11px] text-zinc-400 mt-0.5">
              Native Windows 11 kernel overlay scheme
            </div>
          </div>
        </div>
        <SegmentedControl
          id="power-mode"
          value={ws.PowerMode}
          onChange={onSetPowerMode}
          options={[
            { value: 0, label: 'Efficiency', icon: <Leaf size={12} strokeWidth={1.8} /> },
            { value: 1, label: 'Balanced', icon: <Gauge size={12} strokeWidth={1.8} /> },
            { value: 2, label: 'Performance', icon: <Flame size={12} strokeWidth={1.8} /> },
          ]}
        />
      </div>

      {/* 2x2 Quick Bento Controls */}
      <div className="grid grid-cols-2 gap-3">
        <BentoTile
          icon={<Moon size={16} strokeWidth={1.7} />}
          title="Auto-Sleep"
          subtitle={
            cfg.AutoSleepEnabled
              ? `Unplugged ≤ ${cfg.BatteryThresholdPercent}%`
              : 'Paused'
          }
          checked={cfg.AutoSleepEnabled}
          onChange={(v) => onSaveConfig({ AutoSleepEnabled: v })}
        />
        <BentoTile
          icon={<Sun size={16} strokeWidth={1.7} />}
          title="Wake on AC"
          subtitle={state.health.WakeTaskEnabled ? 'Event 105 Armed' : 'Disabled'}
          checked={cfg.AutoWakeEnabled && state.health.WakeTaskEnabled}
          onChange={onSetWakeTask}
        />
        <BentoTile
          icon={<Zap size={16} strokeWidth={1.7} />}
          title="Keep Awake on AC"
          subtitle={
            !cfg.KeepAwakeOnAC
              ? 'Disabled'
              : cfg.KeepAwakeMode === 'Execution'
                ? 'Background Execution'
                : 'Screen + CPU Active'
          }
          checked={cfg.KeepAwakeOnAC}
          onChange={(v) => onSaveConfig({ KeepAwakeOnAC: v })}
        />
        <BentoTile
          icon={<Lock size={16} strokeWidth={1.7} />}
          title="Wake Password"
          subtitle={ws.RequirePasswordOnWake ? 'Lock Screen ON' : 'Auto-Unlock'}
          checked={ws.RequirePasswordOnWake}
          disabled={busyPassword}
          tone="white"
          onChange={onSetWakePassword}
        />
      </div>

      {/* Quick Power Actions Strip */}
      <div className="grid grid-cols-5 gap-2">
        <GlassButton onClick={() => onAction('sleep')} className="py-2.5">
          <Moon size={13.5} strokeWidth={1.7} />
          Sleep Now
        </GlassButton>
        <GlassButton
          onClick={() => onAction('snooze', isSnoozed ? 0 : 60)}
          className="py-2.5"
        >
          <Clock size={13.5} strokeWidth={1.7} />
          {isSnoozed ? 'Resume' : 'Snooze 1h'}
        </GlassButton>
        <GlassButton onClick={() => onAction('lock')} className="py-2.5">
          <Lock size={13.5} strokeWidth={1.7} />
          Lock PC
        </GlassButton>
        <GlassButton onClick={() => onAction('screen-off')} className="py-2.5">
          <MonitorOff size={13.5} strokeWidth={1.7} />
          Screen Off
        </GlassButton>
        <GlassButton onClick={() => onAction('battery-report')} className="py-2.5">
          <FileText size={13.5} strokeWidth={1.7} />
          Bat. Report
        </GlassButton>
      </div>
    </div>
  );
}

function BentoTile({
  icon,
  title,
  subtitle,
  checked,
  onChange,
  disabled = false,
  tone = 'emerald',
}: {
  icon: React.ReactNode;
  title: string;
  subtitle: string;
  checked: boolean;
  onChange: (next: boolean) => void;
  disabled?: boolean;
  tone?: 'emerald' | 'white';
}) {
  return (
    <div className="glass-card glass-card-interactive rounded-xl px-4 py-3.5 flex items-center justify-between gap-3">
      <div className="flex items-center gap-3 min-w-0">
        <div
          className={`flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border transition-colors ${
            checked
              ? 'bg-white/[0.1] border-white/[0.14] text-white'
              : 'bg-white/[0.04] border-white/[0.07] text-zinc-400'
          }`}
        >
          {icon}
        </div>
        <div className="min-w-0">
          <div className="text-[13px] font-medium text-zinc-100 leading-tight truncate">{title}</div>
          <div className="text-[11px] text-zinc-400 mt-0.5 truncate tabular">{subtitle}</div>
        </div>
      </div>
      <Toggle checked={checked} onChange={onChange} disabled={disabled} tone={tone} />
    </div>
  );
}
