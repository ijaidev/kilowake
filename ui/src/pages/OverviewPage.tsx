import { motion } from 'motion/react';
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
import {
  GlassButton,
  SegmentedControl,
  SpotlightCard,
  staggerContainer,
  staggerItem,
  Toggle,
} from '../components/Controls';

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
        ? `~${Math.floor(t.MinutesToThreshold / 60)}h ${t.MinutesToThreshold % 60}m`
        : `~${t.MinutesToThreshold}m`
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
    <motion.div
      variants={staggerContainer}
      initial="hidden"
      animate="show"
      exit="exit"
      className="flex flex-col gap-4"
    >
      {/* Hero Liquid Glass Battery Stage */}
      <motion.div variants={staggerItem}>
        <SpotlightCard className="rounded-2xl p-6">
          <div className="flex items-center gap-7">
            <BatteryGauge
              percent={t.HasBattery ? t.ExactPercent : 100}
              threshold={cfg.BatteryThresholdPercent}
              tone={gaugeTone}
              caption={gaugeCaption}
              charging={t.IsOnAC && t.Charging}
            />

            <div className="min-w-0 flex-1">
              <div className="flex items-center justify-between gap-4">
                <h2 className="tabular text-[22px] font-semibold tracking-tight text-white truncate">
                  {t.StatusLabel}
                </h2>
                {state.graceCountdown > 0 ? (
                  <GlassButton variant="danger" onClick={() => onAction('cancel-sleep')}>
                    <X size={14} strokeWidth={2} />
                    Cancel ({state.graceCountdown}s)
                  </GlassButton>
                ) : (
                  <span
                    className={`inline-flex items-center gap-2 rounded-full border px-3 py-1 text-[11.5px] font-medium shrink-0 ${pillColors}`}
                  >
                    <span className={`h-1.5 w-1.5 rounded-full ${dotColors}`} />
                    {state.statusText}
                  </span>
                )}
              </div>

              {/* Clean Minimal Metric Grid */}
              <div className="mt-5 grid grid-cols-3 gap-4 border-t border-white/[0.06] pt-4">
                <HeroStat
                  label="Energy"
                  value={
                    t.HasBattery
                      ? `${(t.RemainingCapacityMwh / 1000).toFixed(1)} / ${(t.MaxCapacityMwh / 1000).toFixed(1)} Wh`
                      : 'AC'
                  }
                />
                <HeroStat
                  label={etaLabel ? `Until ${cfg.BatteryThresholdPercent}% Sleep` : 'Voltage'}
                  value={
                    etaLabel
                      ? etaLabel
                      : hw.Available && hw.VoltageMv > 0
                        ? `${(hw.VoltageMv / 1000).toFixed(2)} V`
                        : '—'
                  }
                  accent={etaLabel ? 'amber' : undefined}
                />
                <HeroStat
                  label="Battery Health"
                  value={hw.Available ? `${hw.HealthPercent.toFixed(0)}%` : '—'}
                />
              </div>
            </div>
          </div>
        </SpotlightCard>
      </motion.div>

      {/* Windows Power Mode Strip */}
      <motion.div variants={staggerItem}>
        <SpotlightCard hoverable className="rounded-2xl px-5 py-3.5">
          <div className="flex items-center justify-between gap-4">
            <div className="flex items-center gap-3">
              <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-white/[0.05] border border-white/[0.07] text-zinc-200">
                <Gauge size={15} strokeWidth={1.65} />
              </div>
              <span className="text-[13.5px] font-medium text-zinc-100">Power Mode</span>
            </div>
            <SegmentedControl
              id="power-mode"
              value={ws.PowerMode}
              onChange={onSetPowerMode}
              options={[
                { value: 0, label: 'Efficiency', icon: <Leaf size={12.5} strokeWidth={1.7} /> },
                { value: 1, label: 'Balanced', icon: <Gauge size={12.5} strokeWidth={1.7} /> },
                { value: 2, label: 'Performance', icon: <Flame size={12.5} strokeWidth={1.7} /> },
              ]}
            />
          </div>
        </SpotlightCard>
      </motion.div>

      {/* 2x2 Tactile Glass Control Tiles */}
      <motion.div variants={staggerItem} className="grid grid-cols-2 gap-3.5">
        <BentoTile
          icon={<Moon size={16} strokeWidth={1.65} />}
          title="Auto-Sleep"
          meta={cfg.AutoSleepEnabled ? `≤ ${cfg.BatteryThresholdPercent}%` : 'Off'}
          checked={cfg.AutoSleepEnabled}
          onChange={(v) => onSaveConfig({ AutoSleepEnabled: v })}
        />
        <BentoTile
          icon={<Sun size={16} strokeWidth={1.65} />}
          title="Wake on AC"
          meta={state.health.WakeTaskEnabled ? 'Armed' : 'Off'}
          checked={cfg.AutoWakeEnabled && state.health.WakeTaskEnabled}
          onChange={onSetWakeTask}
        />
        <BentoTile
          icon={<Zap size={16} strokeWidth={1.65} />}
          title="Keep Awake"
          meta={
            !cfg.KeepAwakeOnAC
              ? 'Off'
              : cfg.KeepAwakeMode === 'Execution'
                ? 'Background'
                : 'Screen + CPU'
          }
          checked={cfg.KeepAwakeOnAC}
          onChange={(v) => onSaveConfig({ KeepAwakeOnAC: v })}
        />
        <BentoTile
          icon={<Lock size={16} strokeWidth={1.65} />}
          title="Wake Lock"
          meta={ws.RequirePasswordOnWake ? 'Password' : 'Unlocked'}
          checked={ws.RequirePasswordOnWake}
          disabled={busyPassword}
          tone="white"
          onChange={onSetWakePassword}
        />
      </motion.div>

      {/* Minimal Quick Actions Dock */}
      <motion.div variants={staggerItem} className="grid grid-cols-5 gap-2.5 pt-0.5">
        <GlassButton onClick={() => onAction('sleep')} className="py-2.5">
          <Moon size={14} strokeWidth={1.65} />
          Sleep
        </GlassButton>
        <GlassButton
          onClick={() => onAction('snooze', isSnoozed ? 0 : 60)}
          className="py-2.5"
        >
          <Clock size={14} strokeWidth={1.65} />
          {isSnoozed ? 'Resume' : 'Snooze 1h'}
        </GlassButton>
        <GlassButton onClick={() => onAction('lock')} className="py-2.5">
          <Lock size={14} strokeWidth={1.65} />
          Lock
        </GlassButton>
        <GlassButton onClick={() => onAction('screen-off')} className="py-2.5">
          <MonitorOff size={14} strokeWidth={1.65} />
          Display Off
        </GlassButton>
        <GlassButton onClick={() => onAction('battery-report')} className="py-2.5">
          <FileText size={14} strokeWidth={1.65} />
          Report
        </GlassButton>
      </motion.div>
    </motion.div>
  );
}

function HeroStat({
  label,
  value,
  accent,
}: {
  label: string;
  value: string;
  accent?: 'amber';
}) {
  return (
    <div>
      <div className="text-[10.5px] font-medium uppercase tracking-[0.09em] text-zinc-500">
        {label}
      </div>
      <div
        className={`tabular mt-1 text-[14.5px] font-semibold ${
          accent === 'amber' ? 'text-amber-300' : 'text-zinc-100'
        }`}
      >
        {value}
      </div>
    </div>
  );
}

function BentoTile({
  icon,
  title,
  meta,
  checked,
  onChange,
  disabled = false,
  tone = 'emerald',
}: {
  icon: React.ReactNode;
  title: string;
  meta: string;
  checked: boolean;
  onChange: (next: boolean) => void;
  disabled?: boolean;
  tone?: 'emerald' | 'white';
}) {
  return (
    <SpotlightCard hoverable className="rounded-2xl px-5 py-4">
      <div className="flex items-center justify-between gap-3">
        <div className="flex items-center gap-3.5 min-w-0">
          <div
            className={`flex h-9 w-9 shrink-0 items-center justify-center rounded-xl border transition-colors ${
              checked
                ? 'bg-white/[0.1] border-white/[0.14] text-white'
                : 'bg-white/[0.04] border-white/[0.06] text-zinc-400'
            }`}
          >
            {icon}
          </div>
          <div className="min-w-0">
            <div className="text-[13.5px] font-medium text-zinc-100 leading-tight">{title}</div>
            <div className="tabular text-[11.5px] text-zinc-400 mt-0.5">{meta}</div>
          </div>
        </div>
        <Toggle checked={checked} onChange={onChange} disabled={disabled} tone={tone} />
      </div>
    </SpotlightCard>
  );
}
