import { useEffect, useState } from 'react';
import { motion } from 'motion/react';
import { BatteryCharging, Bell, Moon, Play, ShieldCheck, Sun, Terminal, Zap } from 'lucide-react';
import type { AppConfig, DaemonState } from '../types';
import {
  Divider,
  GlassButton,
  GlassSlider,
  SectionTitle,
  SegmentedControl,
  SettingRow,
  SpotlightCard,
  staggerContainer,
  staggerItem,
  Toggle,
} from '../components/Controls';
import { InfoTip } from '../components/Tooltip';

export function AutomationPage({
  state,
  onSaveConfig,
  onSetWakeTask,
  onAction,
}: {
  state: DaemonState;
  onSaveConfig: (patch: Partial<AppConfig>) => void;
  onSetWakeTask: (enabled: boolean) => void;
  onAction: (action: string) => void;
}) {
  const cfg = state.config;
  const [threshold, setThreshold] = useState(cfg.BatteryThresholdPercent);
  const [hookCmd, setHookCmd] = useState(cfg.PostWakeCommand ?? '');

  useEffect(() => setThreshold(cfg.BatteryThresholdPercent), [cfg.BatteryThresholdPercent]);
  useEffect(() => setHookCmd(cfg.PostWakeCommand ?? ''), [cfg.PostWakeCommand]);

  return (
    <motion.div
      variants={staggerContainer}
      initial="hidden"
      animate="show"
      exit="exit"
      className="flex flex-col gap-5 pb-3"
    >
      {/* Low-Battery Sleep Section */}
      <motion.section variants={staggerItem}>
        <SectionTitle
          right={
            <div className="flex items-center gap-1.5">
              {[20, 30, 40, 50].map((p) => (
                <button
                  key={p}
                  type="button"
                  onClick={() => {
                    setThreshold(p);
                    onSaveConfig({ BatteryThresholdPercent: p });
                  }}
                  className={`tabular rounded-md px-2 py-0.5 text-[11px] transition-colors cursor-pointer ${
                    threshold === p
                      ? 'bg-white/[0.14] text-white font-medium'
                      : 'text-zinc-500 hover:text-zinc-300'
                  }`}
                >
                  {p}%
                </button>
              ))}
            </div>
          }
        >
          Auto-Sleep
        </SectionTitle>
        <SpotlightCard className="rounded-2xl px-5 py-2">
          <SettingRow
            icon={<Moon size={15} strokeWidth={1.65} />}
            title="Auto-Sleep on Battery"
            hint="Modern Standby (S0)"
            tooltip={{
              title: 'Auto-Sleep on Battery',
              content:
                'Puts the laptop into Modern Standby (S0) when unplugged at or below your threshold. Never forces Hibernate so AC reconnect can wake it automatically.',
            }}
            right={
              <Toggle
                checked={cfg.AutoSleepEnabled}
                onChange={(v) => onSaveConfig({ AutoSleepEnabled: v })}
              />
            }
          />

          <div className={cfg.AutoSleepEnabled ? '' : 'opacity-35 pointer-events-none'}>
            <div className="py-2.5">
              <GlassSlider
                label="Sleep Threshold"
                icon={<Moon size={14} strokeWidth={1.7} className="text-zinc-300" />}
                value={threshold}
                onChange={setThreshold}
                onCommit={(v) => onSaveConfig({ BatteryThresholdPercent: v })}
                disabled={!cfg.AutoSleepEnabled}
              />
            </div>

            <SettingRow
              title="Flicker Grace Delay"
              tooltip={{
                title: 'Flicker Grace Delay',
                content:
                  'Countdown before sleeping once battery hits the threshold. Prevents accidental sleep from brief power flickers and gives you a window to cancel.',
              }}
              right={
                <SegmentedControl
                  id="grace"
                  value={cfg.GracePeriodSeconds}
                  onChange={(v) => onSaveConfig({ GracePeriodSeconds: v })}
                  options={[
                    { value: 5, label: '5s' },
                    { value: 10, label: '10s' },
                    { value: 15, label: '15s' },
                    { value: 30, label: '30s' },
                  ]}
                />
              }
            />
            <Divider />
            <SettingRow
              title="Post-Wake Cooldown"
              tooltip={{
                title: 'Post-Wake Cooldown',
                content:
                  'Wait period after waking up before Auto-Sleep can trigger again, so you have time to plug in or work without immediately sleeping.',
              }}
              right={
                <SegmentedControl
                  id="cooldown"
                  value={cfg.PostWakeCooldownSeconds}
                  onChange={(v) => onSaveConfig({ PostWakeCooldownSeconds: v })}
                  options={[
                    { value: 30, label: '30s' },
                    { value: 60, label: '1m' },
                    { value: 120, label: '2m' },
                    { value: 300, label: '5m' },
                  ]}
                />
              }
            />
            <Divider />
            <SettingRow
              icon={<Bell size={15} strokeWidth={1.65} />}
              title="Pre-Sleep Tray Alert"
              tooltip={{
                title: 'Pre-Sleep Tray Alert',
                content:
                  'Shows a Windows tray notification during the grace countdown so you can click it to open PowerGuard and cancel sleep.',
              }}
              right={
                <Toggle
                  checked={cfg.NotifyBeforeSleep}
                  onChange={(v) => onSaveConfig({ NotifyBeforeSleep: v })}
                />
              }
            />
          </div>
        </SpotlightCard>
      </motion.section>

      {/* Wake & Keep-Awake Section */}
      <motion.section variants={staggerItem}>
        <SectionTitle>Wake &amp; Continuity</SectionTitle>
        <SpotlightCard className="rounded-2xl px-5 py-2">
          <SettingRow
            icon={<Sun size={15} strokeWidth={1.65} />}
            title="Wake on Charger Reconnect"
            hint="Kernel-Power Event 105"
            tooltip={{
              title: 'Wake on Charger Reconnect',
              content:
                'Arms a Windows Scheduled Task on Kernel-Power Event 105 (AC Online) to wake the laptop from Modern Standby and resume all open apps.',
            }}
            right={
              <Toggle
                checked={cfg.AutoWakeEnabled && state.health.WakeTaskEnabled}
                onChange={onSetWakeTask}
              />
            }
          />
          <Divider />
          <SettingRow
            icon={<ShieldCheck size={15} strokeWidth={1.65} />}
            title="Only Wake After Auto-Sleep"
            hint="Manual sleep stays asleep on AC"
            dimmed={!cfg.AutoWakeEnabled}
            tooltip={{
              title: 'Ignore Manual Sleep on AC (Default ON)',
              content:
                'When ON, plugging in AC only wakes the laptop if PowerGuard\'s low-battery Auto-Sleep put it to sleep. Manual sleep (Start Menu, lid close, power button, or Sleep Now) stays asleep while charging. Turn OFF to wake on AC from any sleep.',
            }}
            right={
              <Toggle
                checked={cfg.OnlyWakeIfSleptByScript}
                onChange={(v) => onSaveConfig({ OnlyWakeIfSleptByScript: v })}
              />
            }
          />
          <Divider />
          <SettingRow
            icon={<Zap size={15} strokeWidth={1.65} />}
            title="Keep Awake on AC"
            tooltip={{
              title: 'Keep Awake vs Power Controls',
              content:
                'Holds a temporary Windows kernel PowerRequest while plugged in, overriding Idle Sleep without changing your saved Windows Power Controls.',
            }}
            right={
              <Toggle
                checked={cfg.KeepAwakeOnAC}
                onChange={(v) => onSaveConfig({ KeepAwakeOnAC: v })}
              />
            }
          />
          <Divider />
          <SettingRow
            icon={<BatteryCharging size={15} strokeWidth={1.65} />}
            title="Also Keep Awake on Battery"
            hint={
              cfg.AutoSleepEnabled
                ? cfg.KeepAwakeMode === 'Execution'
                  ? `Dims to 0% after ${state.windowsSettings.DisplayTimeoutDcMin > 0 ? `${state.windowsSettings.DisplayTimeoutDcMin}m` : 'Never'} · Sleeps ≤ ${cfg.BatteryThresholdPercent}%`
                  : `Auto-releases for sleep at ≤ ${cfg.BatteryThresholdPercent}%`
                : 'Auto-releases above critical battery floor'
            }
            dimmed={!cfg.KeepAwakeOnAC}
            tooltip={{
              title: 'Keep Awake on Battery (Modern Standby Safe)',
              content:
                'Keeps your laptop awake on battery without editing Windows\' sleep timeouts, and automatically releases at your Auto-Sleep threshold so Modern Standby & Wake-on-AC still work. In Background mode on battery, this will NOT turn off the screen (Windows Modern Standby would force sleep) — instead, it dims brightness to minimum (0%) after your Windows "On Battery → Display Off" timeout and restores instantly on input.',
            }}
            right={
              <Toggle
                checked={cfg.KeepAwakeOnBattery}
                onChange={(v) => onSaveConfig({ KeepAwakeOnBattery: v })}
              />
            }
          />
          <Divider />
          <SettingRow
            title="Keep-Awake Mode"
            dimmed={!cfg.KeepAwakeOnAC}
            tooltip={{
              title: 'Screen + CPU vs Background',
              content:
                'Screen + CPU keeps both display and apps awake normally on AC and Battery. Background turns off the screen on AC while apps run; on Battery (when enabled), it will NOT turn off the screen — instead it dims brightness to 0% after your Windows "On Battery → Display Off" duration to prevent Modern Standby sleep while saving maximum power.',
            }}
            right={
              <SegmentedControl
                id="keep-mode"
                value={cfg.KeepAwakeMode}
                onChange={(v) => onSaveConfig({ KeepAwakeMode: v })}
                options={[
                  { value: 'Display', label: 'Screen + CPU' },
                  { value: 'Execution', label: 'Background' },
                ]}
              />
            }
          />
        </SpotlightCard>
      </motion.section>

      {/* Post-Wake Script Hook */}
      <motion.section variants={staggerItem}>
        <SectionTitle
          right={
            <InfoTip
              title="Post-Wake Command"
              content="Optional shell command executed automatically after AC returns and network connectivity is restored (e.g., restart a sync tool or send an alert)."
            />
          }
        >
          Post-Wake Command
        </SectionTitle>
        <SpotlightCard className="rounded-2xl px-5 py-4">
          <div className="flex items-center gap-2.5">
            <Terminal size={15} strokeWidth={1.7} className="text-zinc-400 shrink-0" />
            <input
              type="text"
              value={hookCmd}
              onChange={(e) => setHookCmd(e.target.value)}
              placeholder="Optional command to run after AC reconnects..."
              className="glass-inset min-w-0 flex-1 rounded-xl px-3.5 py-2 font-mono text-[12px] text-zinc-200 placeholder:text-zinc-600 focus:border-white/20 focus:outline-none"
            />
            <GlassButton
              variant="primary"
              onClick={() => onSaveConfig({ PostWakeCommand: hookCmd.trim() })}
            >
              Save
            </GlassButton>
            <GlassButton
              disabled={!cfg.PostWakeCommand}
              onClick={() => onAction('test-hook')}
            >
              <Play size={12.5} strokeWidth={1.9} />
              Test
            </GlassButton>
          </div>
        </SpotlightCard>
      </motion.section>
    </motion.div>
  );
}
