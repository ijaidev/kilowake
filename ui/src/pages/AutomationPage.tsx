import { useEffect, useState } from 'react';
import { motion } from 'motion/react';
import { Bell, Moon, Play, Sun, Terminal, Zap } from 'lucide-react';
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
            right={
              <Toggle
                checked={cfg.AutoWakeEnabled && state.health.WakeTaskEnabled}
                onChange={onSetWakeTask}
              />
            }
          />
          <Divider />
          <SettingRow
            title="Only Wake After Auto-Sleep"
            dimmed={!cfg.AutoWakeEnabled}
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
            right={
              <Toggle
                checked={cfg.KeepAwakeOnAC}
                onChange={(v) => onSaveConfig({ KeepAwakeOnAC: v })}
              />
            }
          />
          <Divider />
          <SettingRow
            title="Keep-Awake Mode"
            dimmed={!cfg.KeepAwakeOnAC}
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
        <SectionTitle>Post-Wake Command</SectionTitle>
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
