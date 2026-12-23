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
import { Divider, GlassButton } from '../components/Controls';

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
      title: 'Modern Standby (S0 Low Power Idle)',
      desc: 'ACPI EC stays responsive to AC attach while sleeping',
      ok: h.IsModernStandby,
      badge: h.IsModernStandby ? 'Active (S0)' : 'Classic S3',
    },
    {
      title: 'Wake-on-AC Event Trigger (ID 105)',
      desc: 'Task Scheduler WakeToRun launches headless daemon --wake',
      ok: h.WakeTaskEnabled,
      badge: h.WakeTaskEnabled ? 'Armed' : 'Disabled',
    },
    {
      title: 'Battery Hibernate Timeout',
      desc: 'Never keeps outages in wakeable Modern Standby',
      ok: h.BatteryHibernateMinutes === 0,
      badge: h.BatteryHibernateMinutes === 0 ? 'Never' : `${h.BatteryHibernateMinutes}m`,
    },
    {
      title: 'AC Unattended Sleep Timeout',
      desc: 'Never prevents re-sleeping 2 min after automatic wake',
      ok: h.AcUnattendedSleepSeconds === 0,
      badge: h.AcUnattendedSleepSeconds === 0 ? 'Never' : `${h.AcUnattendedSleepSeconds}s`,
    },
    {
      title: 'Named Kernel PowerRequest',
      desc: 'Modern PowerCreateRequest visible in powercfg /requests',
      ok: state.activePowerRequestMode !== 'None' || t.IsUnplugged,
      badge:
        state.activePowerRequestMode === 'None'
          ? 'Released (DC)'
          : `Holding (${state.activePowerRequestMode})`,
    },
    {
      title: 'Wakeup Lock Policy',
      desc: 'CONSOLELOCK + Modern Standby DelayLockInterval',
      ok: true,
      badge: h.RequirePasswordOnWake ? 'Lock ON' : 'Auto-Unlock',
    },
  ];

  return (
    <div className="flex flex-col gap-3 pb-2">
      {/* 4 Kernel IOCTL Battery Hardware Cards */}
      <div className="grid grid-cols-4 gap-2.5">
        <KpiCard
          icon={<HeartPulse size={13} strokeWidth={1.8} className="text-emerald-400" />}
          label="Battery Health"
          value={hw.Available ? `${hw.HealthPercent.toFixed(1)}%` : 'N/A'}
          sub={hw.Available ? `${hw.Chemistry} · ${hw.WearPercent.toFixed(1)}% wear` : 'No battery'}
        />
        <KpiCard
          icon={<BatteryCharging size={13} strokeWidth={1.8} className="text-zinc-200" />}
          label="Capacity"
          value={
            t.HasBattery
              ? `${(t.RemainingCapacityMwh / 1000).toFixed(1)}/${(t.MaxCapacityMwh / 1000).toFixed(1)} Wh`
              : 'AC Only'
          }
          sub={
            hw.Available
              ? `Design ${(hw.DesignedCapacityMwh / 1000).toFixed(1)} Wh${hw.CycleCount > 0 ? ` · ${hw.CycleCount} cyc` : ''}`
              : '—'
          }
        />
        <KpiCard
          icon={<Gauge size={13} strokeWidth={1.8} className="text-amber-400" />}
          label="Voltage & Rate"
          value={hw.Available && hw.VoltageMv > 0 ? `${(hw.VoltageMv / 1000).toFixed(2)} V` : '—'}
          sub={Math.abs(t.RateMw) > 200 ? `${t.Watts > 0 ? '+' : ''}${t.Watts.toFixed(1)} W live` : '0.0 W idle/hold'}
        />
        <KpiCard
          icon={<Cpu size={13} strokeWidth={1.8} className="text-zinc-300" />}
          label="Daemon & Lid"
          value={`${state.daemonRamMb.toFixed(1)} MB`}
          sub={`${state.lidOpen ? 'Lid Open' : 'Lid Closed'} · ${state.energySaverOn ? 'Saver' : '0% CPU'}`}
        />
      </div>

      {/* 6-Point Readiness Checklist */}
      <div className="glass-card rounded-xl px-4 py-2.5">
        <div className="mb-1.5 text-[10px] font-semibold uppercase tracking-[0.12em] text-zinc-500">
          Wake-on-AC Readiness Checks
        </div>
        {checks.map((c, idx) => (
          <div key={c.title}>
            {idx > 0 && <Divider />}
            <div className="flex items-center justify-between gap-3 py-2">
              <div className="flex items-center gap-2.5 min-w-0">
                {c.ok ? (
                  <CheckCircle2 size={14.5} strokeWidth={1.8} className="text-emerald-400 shrink-0" />
                ) : (
                  <AlertTriangle size={14.5} strokeWidth={1.8} className="text-amber-400 shrink-0" />
                )}
                <div className="min-w-0">
                  <div className="text-[12.5px] font-medium text-zinc-100 leading-tight">
                    {c.title}
                  </div>
                  <div className="text-[10.8px] text-zinc-400 mt-0.5">{c.desc}</div>
                </div>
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
          </div>
        ))}
      </div>

      {/* Action Bar */}
      <div className="glass-card rounded-xl px-4 py-3 flex items-center justify-between gap-3">
        <div className="min-w-0">
          <div className="text-[12.5px] font-medium text-zinc-100">Diagnostics &amp; Repair</div>
          <div className="text-[11px] text-zinc-400">
            Auto-fix Windows power policies, test standby, or open HTML report
          </div>
        </div>
        <div className="flex items-center gap-2 shrink-0">
          <GlassButton variant="primary" onClick={() => onAction('optimize-all')}>
            <Wrench size={13} strokeWidth={1.9} />
            Optimize All
          </GlassButton>
          <GlassButton onClick={() => onAction('test-sleep')}>
            <Moon size={13} strokeWidth={1.7} />
            {state.testSleepCountdown > 0
              ? `Sleeping ${state.testSleepCountdown}s...`
              : 'Test Sleep (3s)'}
          </GlassButton>
          <GlassButton onClick={() => onAction('battery-report')}>
            <FileText size={13} strokeWidth={1.7} />
            Report
          </GlassButton>
        </div>
      </div>
    </div>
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
    <div className="glass-card rounded-xl px-3.5 py-3">
      <div className="flex items-center gap-1.5 text-[9.5px] font-semibold uppercase tracking-[0.1em] text-zinc-400">
        {icon}
        <span className="truncate">{label}</span>
      </div>
      <div className="tabular mt-1.5 text-[16px] font-semibold tracking-tight text-white">
        {value}
      </div>
      <div className="tabular mt-0.5 text-[10.5px] text-zinc-400 truncate">{sub}</div>
    </div>
  );
}
