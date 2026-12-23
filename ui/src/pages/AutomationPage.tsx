import { useEffect, useState } from 'react';
import { Bell, Moon, Sun, Terminal, Zap } from 'lucide-react';
import type { AppConfig, DaemonState } from '../types';
import {
  Divider,
  GlassButton,
  SegmentedControl,
  SettingRow,
  Toggle,
} from '../components/Controls';

export function AutomationPage({
  state,
  onSaveConfig,
  onSetWakeTask,
}: {
  state: DaemonState;
  onSaveConfig: (patch: Partial<AppConfig>) => void;
  onSetWakeTask: (enabled: boolean) => void;
}) {
  const cfg = state.config;
  const [threshold, setThreshold] = useState(cfg.BatteryThresholdPercent);
  const [hookCmd, setHookCmd] = useState(cfg.PostWakeCommand ?? '');

  useEffect(() => {
    setThreshold(cfg.BatteryThresholdPercent);
  }, [cfg.BatteryThresholdPercent]);

  useEffect(() => {
    setHookCmd(cfg.PostWakeCommand ?? '');
  }, [cfg.PostWakeCommand]);

  const sliderPercent = ((threshold - 5) / 90) * 100;

  return (
    <div className="flex flex-col gap-3 pb-2">
      {/* Auto-Sleep Rules */}
      <div className="glass-card rounded-xl px-4 py-2">
        <SettingRow
          icon={<Moon size={15} strokeWidth={1.7} />}
          title="Auto-Sleep on Low Battery"
          description="Enter true Modern Standby (S0) when unplugged at or below threshold"
          right={
            <Toggle
              checked={cfg.AutoSleepEnabled}
              onChange={(v) => onSaveConfig({ AutoSleepEnabled: v })}
            />
          }
        />

        <div className={`transition-opacity ${cfg.AutoSleepEnabled ? '' : 'opacity-40 pointer-events-none'}`}>
          <Divider />
          <div className="py-2.5">
            <div className="flex items-center justify-between mb-1.5">
              <span className="text-[12.5px] font-medium text-zinc-200">
                Battery Sleep Threshold
              </span>
              <span className="tabular rounded-md bg-white/[0.1] border border-white/[0.12] px-2 py-0.5 text-[12px] font-semibold text-white">
                {threshold}%
              </span>
            </div>
            <input
              type="range"
              min={5}
              max={95}
              step={1}
              value={threshold}
              onChange={(e) => setThreshold(Number(e.target.value))}
              onMouseUp={() => onSaveConfig({ BatteryThresholdPercent: threshold })}
              onKeyUp={() => onSaveConfig({ BatteryThresholdPercent: threshold })}
              className="pg-slider"
              style={{
                background: `linear-gradient(to right, rgba(255,255,255,0.85) 0%, rgba(255,255,255,0.85) ${sliderPercent}%, rgba(255,255,255,0.12) ${sliderPercent}%, rgba(255,255,255,0.12) 100%)`,
                backgroundSize: '100% 4px',
                backgroundRepeat: 'no-repeat',
                backgroundPosition: 'center',
              }}
            />
          </div>

          <SettingRow
            title="Flicker Grace Delay"
            description="Wait before sleeping so brief charger flickers are ignored"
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
            description="Pause auto-sleep briefly after waking to give you time to plug in"
            right={
              <SegmentedControl
                id="cooldown"
                value={cfg.PostWakeCooldownSeconds}
                onChange={(v) => onSaveConfig({ PostWakeCooldownSeconds: v })}
                options={[
                  { value: 30, label: '30s' },
                  { value: 60, label: '60s' },
                  { value: 120, label: '2m' },
                  { value: 300, label: '5m' },
                ]}
              />
            }
          />
          <Divider />
          <SettingRow
            icon={<Bell size={15} strokeWidth={1.7} />}
            title="Pre-Sleep Tray Warning"
            description="Show a cancelable notification before sleeping while hidden"
            right={
              <Toggle
                checked={cfg.NotifyBeforeSleep}
                onChange={(v) => onSaveConfig({ NotifyBeforeSleep: v })}
              />
            }
          />
        </div>
      </div>

      {/* Wake-on-AC & Keep-Awake */}
      <div className="glass-card rounded-xl px-4 py-2">
        <SettingRow
          icon={<Sun size={15} strokeWidth={1.7} />}
          title="Auto-Wake When Charger Reconnects"
          description="Triggers headless daemon on Kernel-Power Event 105 (AcOnline = true)"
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
          description="Skip automatic wake if you manually put the laptop to sleep"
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
          icon={<Zap size={15} strokeWidth={1.7} />}
          title="Keep Awake While Plugged In"
          description="Holds named kernel PowerRequest so apps never pause on AC"
          right={
            <Toggle
              checked={cfg.KeepAwakeOnAC}
              onChange={(v) => onSaveConfig({ KeepAwakeOnAC: v })}
            />
          }
        />
        <SettingRow
          title="Keep-Awake Mode"
          description="Screen + CPU blocks Modern Standby; Background lets display dim"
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
      </div>

      {/* Post-Wake Automation Hook */}
      <div className="glass-card rounded-xl px-4 py-3">
        <div className="flex items-center gap-2 mb-2">
          <Terminal size={14} strokeWidth={1.7} className="text-zinc-300" />
          <span className="text-[12.5px] font-medium text-zinc-100">
            Post-Wake Command Hook
          </span>
          <span className="text-[11px] text-zinc-500">Optional</span>
        </div>
        <div className="flex items-center gap-2">
          <input
            type="text"
            value={hookCmd}
            onChange={(e) => setHookCmd(e.target.value)}
            placeholder="e.g. powershell -File C:\scripts\on-power-restored.ps1"
            className="glass-inset flex-1 rounded-lg px-3 py-1.5 font-mono text-[11.5px] text-zinc-200 placeholder:text-zinc-600 focus:border-white/25 focus:outline-none"
          />
          <GlassButton
            variant="primary"
            onClick={() => onSaveConfig({ PostWakeCommand: hookCmd.trim() })}
          >
            Save
          </GlassButton>
        </div>
      </div>
    </div>
  );
}
