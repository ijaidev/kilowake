import { motion } from 'motion/react';
import {
  AlertTriangle,
  BatteryCharging,
  CheckCircle2,
  Cpu,
  FileText,
  Gauge,
  HeartPulse,
  Info,
  Loader2,
  Moon,
  Wrench,
} from 'lucide-react';
import type { DaemonState } from '../types';
import {
  GlassButton,
  SectionTitle,
  SpotlightCard,
  staggerContainer,
  staggerItem,
} from '../components/Controls';
import { Tooltip } from '../components/Tooltip';

export function HealthPage({
  state,
  onAction,
  busyAction,
}: {
  state: DaemonState;
  onAction: (action: string) => void;
  busyAction: string | null;
}) {
  const { telemetry: t, hardware: hw, health: h } = state;

  const checks = [
    {
      title: 'Modern Standby',
      ok: h.IsModernStandby,
      badge: h.IsModernStandby ? 'S0 Active' : 'Classic S3',
      tip: 'Windows S0 Low Power Idle keeps network/power events active so AC reconnect can wake the laptop instantly.',
    },
    {
      title: 'Wake-on-AC Task',
      ok: h.WakeTaskEnabled,
      badge: h.WakeTaskEnabled ? 'Event 105 Armed' : 'Disabled',
      tip: 'Windows Task Scheduler trigger on Kernel-Power Event 105 that wakes the display and runs post-wake actions when AC returns.',
    },
    {
      title: 'Battery Hibernate',
      ok: h.BatteryHibernateMinutes === 0,
      badge: h.BatteryHibernateMinutes === 0 ? 'Never' : `${h.BatteryHibernateMinutes}m`,
      tip: 'Must be "Never" so Windows does not convert Modern Standby into Hibernate (S4), which blocks AC auto-wake.',
    },
    {
      title: 'AC Unattended Sleep',
      ok: h.AcUnattendedSleepSeconds === 0,
      badge: h.AcUnattendedSleepSeconds === 0 ? 'Never' : `${h.AcUnattendedSleepSeconds}s`,
      tip: 'Must be "Never" so Windows stays awake after an automatic Wake-on-AC without falling back asleep after 2 minutes.',
    },
    {
      title: 'Kernel PowerRequest',
      ok: state.activePowerRequestMode !== 'None' || t.IsUnplugged,
      badge:
        state.activePowerRequestMode === 'None'
          ? 'Idle (Battery)'
          : state.activePowerRequestMode,
      tip: 'Shows the active Windows kernel PowerRequest held by Keep Awake: "Display" = screen + CPU, "Execution" = AC background (screen off), "Display (Dim)" = Battery background (dims to 0% instead of turning screen off to prevent Modern Standby sleep).',
    },
    {
      title: 'Wakeup Lock',
      ok: true,
      badge: h.RequirePasswordOnWake ? 'Password ON' : 'Auto-Unlock',
      tip: 'Shows whether Windows will prompt for a password after waking or resume straight to your desktop.',
    },
  ];

  return (
    <motion.div
      variants={staggerContainer}
      initial="hidden"
      animate="show"
      exit="exit"
      className="flex flex-col gap-5"
    >
      {/* Hardware Telemetry Bento */}
      <motion.section variants={staggerItem}>
        <SectionTitle>{hw.Available ? `${hw.Manufacturer} · ${hw.DeviceName}` : 'Hardware'}</SectionTitle>
        <div className="grid grid-cols-4 gap-3.5">
          <KpiCard
            icon={<HeartPulse size={14} strokeWidth={1.7} className="text-emerald-400" />}
            label="Health"
            value={hw.Available ? `${hw.HealthPercent.toFixed(1)}%` : 'N/A'}
            sub={hw.Available ? `${hw.Chemistry} · ${hw.WearPercent.toFixed(0)}% wear` : '—'}
          />
          <KpiCard
            icon={<BatteryCharging size={14} strokeWidth={1.7} className="text-zinc-200" />}
            label="Capacity"
            value={t.HasBattery ? `${(t.RemainingCapacityMwh / 1000).toFixed(1)} Wh` : 'AC'}
            sub={
              hw.Available
                ? `of ${(hw.DesignedCapacityMwh / 1000).toFixed(1)} Wh design`
                : '—'
            }
          />
          <KpiCard
            icon={<Gauge size={14} strokeWidth={1.7} className="text-amber-400" />}
            label="Voltage"
            value={hw.Available && hw.VoltageMv > 0 ? `${(hw.VoltageMv / 1000).toFixed(2)} V` : '—'}
            sub={
              Math.abs(t.RateMw) > 200
                ? `${t.Watts > 0 ? '+' : ''}${t.Watts.toFixed(1)} W`
                : '0.0 W idle'
            }
          />
          <KpiCard
            icon={<Cpu size={14} strokeWidth={1.7} className="text-zinc-300" />}
            label="Daemon"
            value={`${state.daemonRamMb.toFixed(1)} MB`}
            sub={`${state.lidOpen ? 'Lid Open' : 'Lid Closed'} · 0% CPU`}
          />
        </div>
      </motion.section>

      {/* Compact 2-Column Readiness Grid (Zero scroll!) */}
      <motion.section variants={staggerItem}>
        <SectionTitle>Wake-on-AC Readiness</SectionTitle>
        <div className="grid grid-cols-2 gap-3">
          {checks.map((c) => (
            <SpotlightCard key={c.title} hoverable className="rounded-xl px-4 py-3.5">
              <div className="flex items-center justify-between gap-3">
                <div className="flex items-center gap-2.5 min-w-0">
                  {c.ok ? (
                    <CheckCircle2 size={15} strokeWidth={1.75} className="text-emerald-400 shrink-0" />
                  ) : (
                    <AlertTriangle size={15} strokeWidth={1.75} className="text-amber-400 shrink-0" />
                  )}
                  <Tooltip title={c.title} content={c.tip}>
                    <span className="group inline-flex items-center gap-1.5 text-[13px] font-medium text-zinc-100 truncate cursor-help">
                      <span className="truncate">{c.title}</span>
                      <Info
                        size={11.5}
                        strokeWidth={1.8}
                        className="shrink-0 text-zinc-500/70 group-hover:text-zinc-200 transition-colors"
                      />
                    </span>
                  </Tooltip>
                </div>
                <span
                  className={`shrink-0 rounded-full border px-2.5 py-0.5 text-[11px] font-medium tabular ${
                    c.ok
                      ? 'bg-emerald-500/10 text-emerald-300 border-emerald-400/20'
                      : 'bg-amber-500/12 text-amber-300 border-amber-400/20'
                  }`}
                >
                  {c.badge}
                </span>
              </div>
            </SpotlightCard>
          ))}
        </div>
      </motion.section>

      {/* Clean Actions Footer */}
      <motion.section variants={staggerItem}>
        <SpotlightCard className="rounded-2xl px-5 py-4">
          <div className="flex items-center justify-between gap-4">
            <span className="text-[13px] font-medium text-zinc-200">Quick Diagnostics</span>
            <div className="flex items-center gap-2.5">
              <Tooltip content="Applies all recommended Windows settings for reliable Wake-on-AC (Battery Hibernate = Never, AC Unattended Sleep = Never, and arms Event 105).">
                <GlassButton
                  variant="primary"
                  disabled={busyAction === 'optimize-all'}
                  onClick={() => onAction('optimize-all')}
                >
                  {busyAction === 'optimize-all' ? (
                    <Loader2 size={13.5} strokeWidth={2} className="animate-spin" />
                  ) : (
                    <Wrench size={13.5} strokeWidth={1.8} />
                  )}
                  {busyAction === 'optimize-all' ? 'Optimizing...' : 'Optimize All'}
                </GlassButton>
              </Tooltip>
              <Tooltip content="Enters Modern Standby in 3 seconds so you can test AC reconnect wake immediately without waiting for low battery.">
                <GlassButton onClick={() => onAction('test-sleep')}>
                  <Moon size={13.5} strokeWidth={1.65} />
                  {state.testSleepCountdown > 0
                    ? `Sleeping ${state.testSleepCountdown}s...`
                    : 'Test Sleep (3s)'}
                </GlassButton>
              </Tooltip>
              <Tooltip content="Generates and opens Windows' official HTML battery capacity and drain history report.">
                <GlassButton
                  disabled={busyAction === 'battery-report'}
                  onClick={() => onAction('battery-report')}
                >
                  {busyAction === 'battery-report' ? (
                    <Loader2 size={13.5} strokeWidth={1.9} className="animate-spin" />
                  ) : (
                    <FileText size={13.5} strokeWidth={1.65} />
                  )}
                  {busyAction === 'battery-report' ? 'Opening...' : 'HTML Report'}
                </GlassButton>
              </Tooltip>
            </div>
          </div>
        </SpotlightCard>
      </motion.section>
    </motion.div>
  );
}

function KpiCard({
  icon,
  label,
  value,
  sub,
}: {
  icon: React.ReactNode;
  label: string;
  value: string;
  sub: string;
}) {
  return (
    <SpotlightCard hoverable className="rounded-2xl px-4 py-4">
      <div className="flex items-center gap-1.5 text-[10px] font-semibold uppercase tracking-[0.11em] text-zinc-500">
        {icon}
        <span>{label}</span>
      </div>
      <div className="tabular mt-2 text-[19px] font-semibold tracking-tight text-white">
        {value}
      </div>
      <div className="tabular mt-1 text-[11px] text-zinc-400 truncate">{sub}</div>
    </SpotlightCard>
  );
}
