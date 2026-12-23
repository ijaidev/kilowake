import { useEffect, useState } from 'react';
import { Clock, FolderOpen, ShieldCheck, Trash2, Zap } from 'lucide-react';
import type { DaemonState, LogFilter } from '../types';
import { api, formatDuration } from '../api';
import { GlassButton, SegmentedControl } from '../components/Controls';
import { Sparkline } from '../components/Sparkline';

export function HistoryPage({
  state,
  onAction,
}: {
  state: DaemonState;
  onAction: (action: string) => void;
}) {
  const [filter, setFilter] = useState<LogFilter>('All');
  const [lines, setLines] = useState<string[]>([]);

  useEffect(() => {
    let active = true;
    const load = () => {
      api
        .getLogs(filter)
        .then((r) => {
          if (active && r.lines) setLines(r.lines);
        })
        .catch(() => {});
    };
    load();
    const id = setInterval(load, 3000);
    return () => {
      active = false;
      clearInterval(id);
    };
  }, [filter]);

  const sessions = state.sessions ?? [];
  const last = sessions.length > 0 ? sessions[sessions.length - 1] : null;
  const lastDelta = last ? last.WakeBatteryPercent - last.SleepBatteryPercent : null;

  return (
    <div className="flex h-full flex-col gap-3">
      {/* 3 Outage KPI Cards */}
      <div className="grid grid-cols-3 gap-2.5 shrink-0">
        <div className="glass-card rounded-xl px-3.5 py-2.5">
          <div className="flex items-center gap-1.5 text-[9.5px] font-semibold uppercase tracking-[0.1em] text-zinc-400">
            <Zap size={12} strokeWidth={1.8} />
            Outages Handled
          </div>
          <div className="tabular mt-1 text-[18px] font-semibold text-white">{sessions.length}</div>
          <div className="text-[10.5px] text-zinc-500">Auto-sleep &amp; wake cycles</div>
        </div>
        <div className="glass-card rounded-xl px-3.5 py-2.5">
          <div className="flex items-center gap-1.5 text-[9.5px] font-semibold uppercase tracking-[0.1em] text-zinc-400">
            <Clock size={12} strokeWidth={1.8} />
            Last Outage
          </div>
          <div className="tabular mt-1 text-[18px] font-semibold text-white">
            {last ? formatDuration(last.DurationSeconds) : 'None yet'}
          </div>
          <div className="text-[10.5px] text-zinc-500">
            {last ? (last.AutoWokeOnAC ? 'Auto-woke on AC' : 'Manual resume') : 'Waiting for first outage'}
          </div>
        </div>
        <div className="glass-card rounded-xl px-3.5 py-2.5">
          <div className="flex items-center gap-1.5 text-[9.5px] font-semibold uppercase tracking-[0.1em] text-zinc-400">
            <ShieldCheck size={12} strokeWidth={1.8} />
            Last Battery Delta
          </div>
          <div className="tabular mt-1 text-[18px] font-semibold text-white">
            {last && lastDelta !== null
              ? `${last.SleepBatteryPercent}% → ${last.WakeBatteryPercent}%`
              : '—'}
          </div>
          <div className="tabular text-[10.5px] text-zinc-500">
            {lastDelta !== null ? `${lastDelta > 0 ? '+' : ''}${lastDelta}% during sleep` : 'No data yet'}
          </div>
        </div>
      </div>

      {/* Smooth Bezier Battery Trend Sparkline */}
      <div className="glass-card rounded-xl px-4 py-3 shrink-0">
        <div className="mb-2 flex items-center justify-between">
          <span className="text-[10px] font-semibold uppercase tracking-[0.12em] text-zinc-400">
            Live Battery Trend
          </span>
          <span className="tabular text-[11px] text-zinc-500">
            Dashed line: {state.config.BatteryThresholdPercent}% sleep threshold ·{' '}
            {state.batteryHistory.length} samples
          </span>
        </div>
        <div className="glass-inset rounded-lg px-2 py-1">
          <Sparkline
            data={state.batteryHistory}
            threshold={state.config.BatteryThresholdPercent}
          />
        </div>
      </div>

      {/* Filterable Activity Log */}
      <div className="glass-card flex min-h-0 flex-1 flex-col rounded-xl px-4 py-3">
        <div className="mb-2.5 flex items-center justify-between gap-2 shrink-0">
          <SegmentedControl
            id="log-filter"
            compact
            value={filter}
            onChange={setFilter}
            options={[
              { value: 'All', label: 'All' },
              { value: 'Outages', label: 'Outages' },
              { value: 'Power', label: 'Power' },
              { value: 'Config', label: 'Config' },
            ]}
          />
          <div className="flex items-center gap-1.5">
            <GlassButton onClick={() => onAction('open-folder')}>
              <FolderOpen size={12.5} strokeWidth={1.7} />
              Folder
            </GlassButton>
            <GlassButton
              onClick={() => {
                onAction('clear-log');
                setLines([]);
              }}
            >
              <Trash2 size={12.5} strokeWidth={1.7} />
              Clear
            </GlassButton>
          </div>
        </div>

        <div className="glass-inset min-h-0 flex-1 overflow-y-auto rounded-lg px-3 py-2 font-mono text-[11px] leading-relaxed text-zinc-400 select-text">
          {lines.length === 0 ? (
            <div className="text-zinc-500">No matching events logged yet.</div>
          ) : (
            lines.map((line, i) => (
              <div key={i} className="py-0.5 border-b border-white/[0.03] last:border-b-0 break-all">
                {line}
              </div>
            ))
          )}
        </div>
      </div>
    </div>
  );
}
