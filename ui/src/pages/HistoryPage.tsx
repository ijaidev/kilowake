import { useEffect, useMemo, useRef, useState } from 'react';
import { motion } from 'motion/react';
import { Clock, FolderOpen, ShieldCheck, Trash2, Zap } from 'lucide-react';
import type { DaemonState, LogFilter } from '../types';
import { api, formatDuration } from '../api';
import {
  GlassButton,
  SectionTitle,
  SegmentedControl,
  SpotlightCard,
  staggerContainer,
  staggerItem,
} from '../components/Controls';
import { Sparkline } from '../components/Sparkline';
import { InfoTip } from '../components/Tooltip';

interface ParsedLogEntry {
  time: string;
  tag: string;
  message: string;
}

function parseLogLine(raw: string): ParsedLogEntry {
  const m = raw.match(/^\[(\d{4}-\d{2}-\d{2}\s+)?(\d{2}:\d{2}:\d{2})\]\s+\[([^\]]+)\]\s*(.*)$/);
  if (m) {
    return { time: m[2], tag: m[3], message: m[4] };
  }
  return { time: '', tag: 'Log', message: raw };
}

function tagBadgeStyle(tag: string): string {
  const t = tag.toLowerCase();
  if (t.includes('outage') || t.includes('wake')) return 'bg-emerald-500/12 text-emerald-300 border-emerald-400/20';
  if (t.includes('power') || t.includes('monitor')) return 'bg-amber-500/12 text-amber-300 border-amber-400/20';
  if (t.includes('windows') || t.includes('health')) return 'bg-white/[0.09] text-zinc-200 border-white/[0.12]';
  return 'bg-white/[0.05] text-zinc-400 border-white/[0.07]';
}

export function HistoryPage({
  state,
  onAction,
}: {
  state: DaemonState;
  onAction: (action: string) => void;
}) {
  const [filter, setFilter] = useState<LogFilter>('All');
  const [lines, setLines] = useState<string[]>([]);
  const listRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (listRef.current) listRef.current.scrollTop = 0;
  }, [filter]);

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

  const parsedEntries = useMemo(() => lines.map(parseLogLine).reverse(), [lines]);
  const sessions = state.sessions ?? [];
  const last = sessions.length > 0 ? sessions[sessions.length - 1] : null;
  const lastDelta = last ? last.WakeBatteryPercent - last.SleepBatteryPercent : null;

  return (
    <motion.div
      variants={staggerContainer}
      initial="hidden"
      animate="show"
      exit="exit"
      className="flex h-full min-h-0 flex-col gap-4 overflow-hidden"
    >
      {/* Outage KPI Cards */}
      <motion.div variants={staggerItem} className="grid grid-cols-3 gap-3.5 shrink-0">
        <SpotlightCard hoverable className="rounded-2xl px-4 py-3.5">
          <div className="flex items-center justify-between gap-1.5 text-[10px] font-semibold uppercase tracking-[0.11em] text-zinc-500">
            <span className="flex items-center gap-1.5">
              <Zap size={12.5} strokeWidth={1.7} />
              Outages
            </span>
            <InfoTip
              title="Recorded Power Outages"
              content="Total completed Auto-Sleep → AC-Wake cycles tracked by PowerGuard."
              placement="bottom"
            />
          </div>
          <div className="tabular mt-1.5 text-[22px] font-semibold text-white">
            {sessions.length}
          </div>
        </SpotlightCard>

        <SpotlightCard hoverable className="rounded-2xl px-4 py-3.5">
          <div className="flex items-center justify-between gap-1.5 text-[10px] font-semibold uppercase tracking-[0.11em] text-zinc-500">
            <span className="flex items-center gap-1.5">
              <Clock size={12.5} strokeWidth={1.7} />
              Last Outage
            </span>
            <InfoTip
              title="Last Outage Duration"
              content="How long your laptop stayed in Modern Standby waiting for AC power to return."
              placement="bottom"
            />
          </div>
          <div className="tabular mt-1.5 text-[22px] font-semibold text-white">
            {last ? formatDuration(last.DurationSeconds) : 'None'}
          </div>
        </SpotlightCard>

        <SpotlightCard hoverable className="rounded-2xl px-4 py-3.5">
          <div className="flex items-center justify-between gap-1.5 text-[10px] font-semibold uppercase tracking-[0.11em] text-zinc-500">
            <span className="flex items-center gap-1.5">
              <ShieldCheck size={12.5} strokeWidth={1.7} />
              Last Delta
            </span>
            <InfoTip
              title="Battery Standby Delta"
              content="Battery percentage when Auto-Sleep triggered vs when AC power woke the laptop back up."
              placement="bottom"
            />
          </div>
          <div className="tabular mt-1.5 text-[22px] font-semibold text-white">
            {last && lastDelta !== null
              ? `${last.SleepBatteryPercent}% → ${last.WakeBatteryPercent}%`
              : '—'}
          </div>
        </SpotlightCard>
      </motion.div>

      {/* Interactive Battery Trend Sparkline */}
      <motion.div variants={staggerItem} className="shrink-0">
        <SectionTitle
          right={
            <span className="tabular text-[11px] text-zinc-500">
              Threshold {state.config.BatteryThresholdPercent}% · Hover to inspect
            </span>
          }
        >
          Battery Trend
        </SectionTitle>
        <SpotlightCard className="rounded-2xl p-4">
          <Sparkline
            data={state.batteryHistory}
            threshold={state.config.BatteryThresholdPercent}
          />
        </SpotlightCard>
      </motion.div>

      {/* Clean Structured Activity Timeline */}
      <motion.div variants={staggerItem} className="flex min-h-0 flex-1 flex-col overflow-hidden">
        <SpotlightCard
          className="flex min-h-0 flex-1 flex-col rounded-2xl p-4"
          innerClassName="flex min-h-0 flex-1 flex-col"
        >
          <div className="mb-3 flex items-center justify-between gap-3 shrink-0">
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
            <div className="flex items-center gap-2">
              <GlassButton onClick={() => onAction('open-folder')}>
                <FolderOpen size={13} strokeWidth={1.7} />
                Folder
              </GlassButton>
              <GlassButton
                onClick={() => {
                  onAction('clear-log');
                  setLines([]);
                }}
              >
                <Trash2 size={13} strokeWidth={1.7} />
                Clear
              </GlassButton>
            </div>
          </div>

          <div
            ref={listRef}
            className="min-h-0 flex-1 overflow-y-auto overflow-x-hidden overscroll-x-none touch-pan-y pr-1 divide-y divide-white/[0.045]"
          >
            {parsedEntries.length === 0 ? (
              <div className="flex h-full items-center justify-center text-[12.5px] text-zinc-500">
                No events recorded yet
              </div>
            ) : (
              parsedEntries.map((entry, idx) => (
                <div
                  key={`${entry.time}-${idx}`}
                  className="flex min-w-0 items-center justify-between gap-3 py-2 text-[12px]"
                >
                  <div className="flex min-w-0 flex-1 items-center gap-2.5">
                    <span
                      className={`shrink-0 rounded-md border px-2 py-0.5 text-[10px] font-medium ${tagBadgeStyle(
                        entry.tag,
                      )}`}
                    >
                      {entry.tag}
                    </span>
                    <span className="truncate text-zinc-300 select-text">{entry.message}</span>
                  </div>
                  <span className="tabular shrink-0 font-mono text-[11px] text-zinc-500">
                    {entry.time}
                  </span>
                </div>
              ))
            )}
          </div>
        </SpotlightCard>
      </motion.div>
    </motion.div>
  );
}
