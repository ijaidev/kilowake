import { useState } from 'react';
import {
  Clock,
  Laptop,
  Lock,
  Monitor,
  Moon,
  Power,
  ShieldAlert,
  Sparkles,
  Zap,
} from 'lucide-react';
import type { DaemonState } from '../types';
import {
  Divider,
  SegmentedControl,
  SettingRow,
  Toggle,
} from '../components/Controls';

function nearestOption(val: number, choices: number[]): number {
  let best = choices[0];
  let minDiff = Math.abs(val - best);
  for (const c of choices) {
    const d = Math.abs(val - c);
    if (d < minDiff) {
      minDiff = d;
      best = c;
    }
  }
  return best;
}

export function PowerControlsPage({
  state,
  onSetWinPower,
  onSetHibernateDc,
  onSetUnattendedAc,
  onSetWakePassword,
  onSetStartupTask,
  busyPassword,
}: {
  state: DaemonState;
  onSetWinPower: (sub: string, setting: string, isAc: boolean, value: number) => void;
  onSetHibernateDc: (minutes: number) => void;
  onSetUnattendedAc: (seconds: number) => void;
  onSetWakePassword: (require: boolean) => void;
  onSetStartupTask: (enabled: boolean) => void;
  busyPassword: boolean;
}) {
  const [scope, setScope] = useState<'dc' | 'ac'>('dc');
  const ws = state.windowsSettings;
  const isAc = scope === 'ac';

  const lidVal = isAc ? ws.LidActionAc : ws.LidActionDc;
  const pwrVal = isAc ? ws.PowerButtonAc : ws.PowerButtonDc;
  const dispVal = nearestOption(isAc ? ws.DisplayTimeoutAcMin : ws.DisplayTimeoutDcMin, [1, 3, 5, 10, 15, 0]);
  const sleepVal = nearestOption(isAc ? ws.SleepTimeoutAcMin : ws.SleepTimeoutDcMin, [3, 5, 10, 30, 0]);
  const hibVal = nearestOption(ws.HibernateTimeoutDcMin, [0, 15, 30, 60, 120]);
  const unattendVal = nearestOption(ws.AcUnattendedSleepSec, [0, 120, 300, 900]);
  const critVal = nearestOption(ws.CriticalBatteryPercentDc, [5, 10, 15, 20]);

  return (
    <div className="flex flex-col gap-3 pb-2">
      {/* Power Source Scope Switcher */}
      <div className="flex items-center justify-between gap-4">
        <span className="text-[12px] text-zinc-400">
          Hardware buttons &amp; timeouts apply to the selected power state
        </span>
        <SegmentedControl
          id="power-scope"
          value={scope}
          onChange={setScope}
          options={[
            { value: 'dc', label: 'On Battery (DC)', icon: <Moon size={12} strokeWidth={1.8} /> },
            { value: 'ac', label: 'Plugged In (AC)', icon: <Zap size={12} strokeWidth={1.8} /> },
          ]}
        />
      </div>

      {/* Physical Buttons & Lid */}
      <div className="glass-card rounded-xl px-4 py-1.5">
        <SettingRow
          icon={<Laptop size={15} strokeWidth={1.7} />}
          title="Lid Close Action"
          description={isAc ? 'When closing lid while plugged in' : 'When closing lid on battery'}
          right={
            <SegmentedControl
              id="lid-action"
              compact
              value={lidVal}
              onChange={(v) => onSetWinPower('SUB_BUTTONS', 'LIDACTION', isAc, v)}
              options={[
                { value: 0, label: 'Nothing' },
                { value: 1, label: 'Sleep' },
                { value: 2, label: 'Hibernate' },
                { value: 3, label: 'Shut down' },
              ]}
            />
          }
        />
        <Divider />
        <SettingRow
          icon={<Power size={15} strokeWidth={1.7} />}
          title="Power Button Action"
          description="Action when pressing the physical power button"
          right={
            <SegmentedControl
              id="pwr-btn"
              compact
              value={pwrVal}
              onChange={(v) => onSetWinPower('SUB_BUTTONS', 'PBUTTONACTION', isAc, v)}
              options={[
                { value: 0, label: 'Nothing' },
                { value: 1, label: 'Sleep' },
                { value: 2, label: 'Hibernate' },
                { value: 3, label: 'Shut down' },
                { value: 4, label: 'Screen Off' },
              ]}
            />
          }
        />
      </div>

      {/* Display, Sleep & Hibernate Timeouts */}
      <div className="glass-card rounded-xl px-4 py-1.5">
        <SettingRow
          icon={<Monitor size={15} strokeWidth={1.7} />}
          title="Turn Off Display After"
          description="Idle time before monitor powers off"
          right={
            <SegmentedControl
              id="disp-timeout"
              compact
              value={dispVal}
              onChange={(v) => onSetWinPower('SUB_VIDEO', 'VIDEOIDLE', isAc, v * 60)}
              options={[
                { value: 1, label: '1m' },
                { value: 3, label: '3m' },
                { value: 5, label: '5m' },
                { value: 10, label: '10m' },
                { value: 15, label: '15m' },
                { value: 0, label: 'Never' },
              ]}
            />
          }
        />
        <Divider />
        <SettingRow
          icon={<Moon size={15} strokeWidth={1.7} />}
          title="Idle Sleep After"
          description="Idle time before Windows enters Standby"
          right={
            <SegmentedControl
              id="sleep-timeout"
              compact
              value={sleepVal}
              onChange={(v) => onSetWinPower('SUB_SLEEP', 'STANDBYIDLE', isAc, v * 60)}
              options={[
                { value: 3, label: '3m' },
                { value: 5, label: '5m' },
                { value: 10, label: '10m' },
                { value: 30, label: '30m' },
                { value: 0, label: 'Never' },
              ]}
            />
          }
        />
        <Divider />
        {!isAc ? (
          <SettingRow
            icon={<Clock size={15} strokeWidth={1.7} />}
            title="Battery Hibernate After"
            description="Never keeps outages in wakeable Modern Standby (critical safety stays ON)"
            right={
              <SegmentedControl
                id="hib-dc"
                compact
                value={hibVal}
                onChange={onSetHibernateDc}
                options={[
                  { value: 0, label: 'Never' },
                  { value: 15, label: '15m' },
                  { value: 30, label: '30m' },
                  { value: 60, label: '1h' },
                  { value: 120, label: '2h' },
                ]}
              />
            }
          />
        ) : (
          <SettingRow
            icon={<Clock size={15} strokeWidth={1.7} />}
            title="AC Unattended Sleep Timeout"
            description="Never prevents Windows from re-sleeping 2 min after auto-wake"
            right={
              <SegmentedControl
                id="unattend-ac"
                compact
                value={unattendVal}
                onChange={onSetUnattendedAc}
                options={[
                  { value: 0, label: 'Never' },
                  { value: 120, label: '2m' },
                  { value: 300, label: '5m' },
                  { value: 900, label: '15m' },
                ]}
              />
            }
          />
        )}
      </div>

      {/* Protection, Lock & Startup */}
      <div className="glass-card rounded-xl px-4 py-1.5">
        <SettingRow
          icon={<ShieldAlert size={15} strokeWidth={1.7} />}
          title="Critical Battery Safety Level"
          description="Windows forces emergency Hibernate to protect work at this level"
          right={
            <SegmentedControl
              id="crit-pct"
              compact
              value={critVal}
              onChange={(v) => onSetWinPower('SUB_BATTERY', 'BATLEVELCRIT', false, v)}
              options={[
                { value: 5, label: '5%' },
                { value: 10, label: '10%' },
                { value: 15, label: '15%' },
                { value: 20, label: '20%' },
              ]}
            />
          }
        />
        <Divider />
        <SettingRow
          icon={<Lock size={15} strokeWidth={1.7} />}
          title="Require Password on Wakeup"
          description="Updates CONSOLELOCK + Modern Standby DelayLockInterval (UAC)"
          right={
            <Toggle
              checked={ws.RequirePasswordOnWake}
              disabled={busyPassword}
              tone="white"
              onChange={onSetWakePassword}
            />
          }
        />
        <Divider />
        <SettingRow
          icon={<Sparkles size={15} strokeWidth={1.7} />}
          title="Launch Headless Daemon at Login"
          description="Starts tiny ~10 MB background daemon in tray via Task Scheduler COM"
          right={
            <Toggle
              checked={state.health.StartupTaskEnabled}
              onChange={onSetStartupTask}
            />
          }
        />
      </div>
    </div>
  );
}
