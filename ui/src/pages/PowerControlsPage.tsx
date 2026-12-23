import { useState } from 'react';
import { motion } from 'motion/react';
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
  SectionTitle,
  SegmentedControl,
  SettingRow,
  SpotlightCard,
  staggerContainer,
  staggerItem,
  Toggle,
} from '../components/Controls';
import { InfoTip } from '../components/Tooltip';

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
    <motion.div
      variants={staggerContainer}
      initial="hidden"
      animate="show"
      exit="exit"
      className="flex flex-col gap-5 pb-3"
    >
      {/* Hardware Buttons */}
      <motion.section variants={staggerItem}>
        <SectionTitle
          right={
            <div className="flex items-center gap-2">
              <InfoTip
                title="Battery vs Plugged In Profiles"
                content="Windows saves separate button and timeout rules for On Battery (DC) and Plugged In (AC). Switch here to edit either profile directly in Windows."
                placement="bottom"
              />
              <SegmentedControl
                id="power-scope"
                compact
                value={scope}
                onChange={setScope}
                options={[
                  { value: 'dc', label: 'On Battery', icon: <Moon size={12} strokeWidth={1.7} /> },
                  { value: 'ac', label: 'Plugged In', icon: <Zap size={12} strokeWidth={1.7} /> },
                ]}
              />
            </div>
          }
        >
          Buttons &amp; Lid
        </SectionTitle>

        <SpotlightCard className="rounded-2xl px-5 py-1.5">
          <SettingRow
            icon={<Laptop size={15} strokeWidth={1.65} />}
            title="Lid Close"
            tooltip={{
              title: 'Lid Close Action',
              content:
                'Permanent Windows rule when you shut the laptop lid. "Nothing" keeps the laptop awake and running with the lid closed; "Sleep" pauses all apps.',
            }}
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
            icon={<Power size={15} strokeWidth={1.65} />}
            title="Power Button"
            tooltip={{
              title: 'Power Button Action',
              content:
                'What happens when you press the physical power button. "Screen Off" turns off only the display while programs keep running normally.',
            }}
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
        </SpotlightCard>
      </motion.section>

      {/* Timeouts */}
      <motion.section variants={staggerItem}>
        <SectionTitle>Timeouts ({isAc ? 'Plugged In' : 'On Battery'})</SectionTitle>
        <SpotlightCard className="rounded-2xl px-5 py-1.5">
          <SettingRow
            icon={<Monitor size={15} strokeWidth={1.65} />}
            title="Display Off"
            tooltip={{
              title: 'Display Off Timeout',
              content:
                'Turns off ONLY the screen after inactivity to save power — your laptop stays awake and all apps, scripts, and downloads keep running normally.',
            }}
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
            icon={<Moon size={15} strokeWidth={1.65} />}
            title="Idle Sleep"
            tooltip={{
              title: 'Idle Sleep Timeout',
              content:
                'Puts the entire laptop to sleep (pausing all apps) after inactivity. On AC power, PowerGuard\'s Keep Awake temporarily overrides this without changing your Windows setting.',
            }}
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
              icon={<Clock size={15} strokeWidth={1.65} />}
              title="Battery Hibernate"
              hint="Never keeps Sleep wakeable"
              tooltip={{
                title: 'Battery Hibernate Timeout',
                content:
                  'Minutes in Sleep on battery before Windows saves RAM to disk and powers off (S4). Keep on "Never" so AC reconnect can wake the laptop automatically.',
              }}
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
              icon={<Clock size={15} strokeWidth={1.65} />}
              title="Unattended Sleep"
              hint="After automatic wake"
              tooltip={{
                title: 'AC Unattended Sleep Timeout',
                content:
                  'How long Windows waits after an automatic wake (like Wake on AC) before going back to sleep if nobody touches the keyboard or mouse. Set to "Never" so your apps keep running unattended.',
              }}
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
        </SpotlightCard>
      </motion.section>

      {/* Safety & Startup */}
      <motion.section variants={staggerItem}>
        <SectionTitle>Security &amp; Startup</SectionTitle>
        <SpotlightCard className="rounded-2xl px-5 py-1.5">
          <SettingRow
            icon={<ShieldAlert size={15} strokeWidth={1.65} />}
            title="Critical Battery Safety"
            hint="Emergency Hibernate"
            tooltip={{
              title: 'Critical Battery Safety',
              content:
                'Last-resort battery percentage where Windows forces Hibernate (S4) to save your open work to disk before the battery runs completely empty.',
            }}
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
            icon={<Lock size={15} strokeWidth={1.65} />}
            title="Require Password on Wakeup"
            hint="UAC prompt"
            tooltip={{
              title: 'Require Password on Wakeup',
              content:
                'Updates both Windows CONSOLELOCK and Modern Standby lock delay. Turn OFF to resume directly to your desktop when AC power wakes the laptop.',
            }}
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
            icon={<Sparkles size={15} strokeWidth={1.65} />}
            title="Launch Daemon at Login"
            tooltip={{
              title: 'Launch Daemon at Login',
              content:
                'Starts the lightweight headless PowerGuard tray daemon (~5 MB RAM, 0% idle CPU) automatically whenever you sign in to Windows.',
            }}
            right={
              <Toggle
                checked={state.health.StartupTaskEnabled}
                onChange={onSetStartupTask}
              />
            }
          />
        </SpotlightCard>
      </motion.section>
    </motion.div>
  );
}
