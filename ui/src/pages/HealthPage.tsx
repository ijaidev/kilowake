import { motion } from 'motion/react';
import {
  AlertTriangle,
  BatteryCharging,
  CheckCircle2,
  Cpu,
  FileText,
  Gauge,
  HeartPulse,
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

export function HealthPage({
  state,
  onAction,
}: {
  state: DaemonState;
  onAction: (action: string) => void;
}) {
  const { telemetry: t, hardware: hw, health: h } = state;

  const checks = [
    {
      title: 'Modern Standby',
      ok: h.IsModernStandby,
      badge: h.IsModernStandby ? 'S0 Active' : 'Classic S3',
    },
    {
      title: 'Wake-on-AC Task',
      ok: h.WakeTaskEnabled,
      badge: h.WakeTaskEnabled ? 'Event 105 Armed' : 'Disabled',
    },
    {
      title: 'Battery Hibernate',
      ok: h.BatteryHibernateMinutes === 0,
      badge: h.BatteryHibernateMinutes === 0 ? 'Never' : `${h.BatteryHibernateMinutes}m`,
    },
    {
      title: 'AC Unattended Sleep',
      ok: h.AcUnattendedSleepSeconds === 0,
      badge: h.AcUnattendedSleepSeconds === 0 ? 'Never' : `${h.AcUnattendedSleepSeconds}s`,
    },
    {
      title: 'Kernel PowerRequest',
      ok: state.activePowerRequestMode !== 'None' || t.IsUnplugged,
      badge:
        state.activePowerRequestMode === 'None'
          ? 'Idle (Battery)'
          : state.activePowerRequestMode,
    },
    {
      title: 'Wakeup Lock',
      ok: true,
      badge: h.RequirePasswordOnWake ? 'Password ON' : 'Auto-Unlock',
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
                  <span className="text-[13px] font-medium text-zinc-100 truncate">{c.title}</span>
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
              <GlassButton variant="primary" onClick={() => onAction('optimize-all')}>
                <Wrench size={13.5} strokeWidth={1.8} />
                Optimize All
              </GlassButton>
              <GlassButton onClick={() => onAction('test-sleep')}>
                <Moon size={13.5} strokeWidth={1.65} />
                {state.testSleepCountdown > 0
                  ? `Sleeping ${state.testSleepCountdown}s...`
                  : 'Test Sleep (3s)'}
              </GlassButton>
              <GlassButton onClick={() => onAction('battery-report')}>
                <FileText size={13.5} strokeWidth={1.65} />
                HTML Report
              </GlassButton>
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
