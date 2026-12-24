import { useMemo, useState } from 'react';
import { BatteryLow, Moon, Plug, ShieldAlert, SunDim, Zap } from 'lucide-react';

interface EngineOutcome {
  tier: string;
  headline: string;
  summary: string;
  tone: 'emerald' | 'amber' | 'rose' | 'sky';
  request: string;
  display: string;
  keyboard: string;
}

export default function PrioritySimulator() {
  const [onAc, setOnAc] = useState(false);
  const [battery, setBattery] = useState(64);
  const [mode, setMode] = useState<'Background' | 'Screen'>('Background');
  const [manualSleep, setManualSleep] = useState(false);

  const state = useMemo<EngineOutcome>(() => {
    if (!onAc && battery <= 13) {
      return {
        tier: 'P0 · Safety Floor',
        headline: 'Emergency Hibernate Ready',
        summary: 'All holds released so Windows protects your unsaved work.',
        tone: 'rose',
        request: 'Released',
        display: 'Restored',
        keyboard: 'Restored',
      };
    }

    if (manualSleep) {
      return {
        tier: 'P1 · Manual Sleep',
        headline: 'Stays Asleep on AC',
        summary: onAc
          ? 'Charger reconnected, but manual sleep stays untouched while charging.'
          : 'Auto-sleep marker cleared until you manually wake the laptop.',
        tone: 'sky',
        request: 'Suppressed',
        display: 'Off (Asleep)',
        keyboard: 'Off',
      };
    }

    if (!onAc && battery <= 30) {
      return {
        tier: 'P2 · Auto-Sleep',
        headline: 'Modern Standby · Wake Armed',
        summary: 'Overrides Keep Awake, enters S0 sleep, and wakes instantly on AC.',
        tone: 'rose',
        request: 'Released → S0',
        display: 'Standby (Event 105)',
        keyboard: 'Off in S0',
      };
    }

    if (onAc) {
      return mode === 'Background'
        ? {
            tier: 'P4 · AC Background',
            headline: 'Screen Off · Apps Running',
            summary: 'Panel powers off after your AC timeout while tasks keep running.',
            tone: 'emerald',
            request: 'ExecutionRequired',
            display: 'Hardware Off',
            keyboard: 'Auto-Off (HID)',
          }
        : {
            tier: 'P4 · AC Active',
            headline: 'Screen & CPU Awake',
            summary: 'Continuous awake session without editing your Windows power plan.',
            tone: 'emerald',
            request: 'DisplayRequired',
            display: 'Awake',
            keyboard: 'User Level',
          };
    }

    return mode === 'Background'
      ? {
          tier: 'P5 · Battery Dim',
          headline: '0% Backlight Dim',
          summary: 'Blocks Modern Standby forced-sleep on battery until ≤ 30% or AC.',
          tone: 'amber',
          request: 'DisplayRequired (Dim)',
          display: '0% WMI Brightness',
          keyboard: 'Auto-Off (HID)',
        }
      : {
          tier: 'P5 · Battery Active',
          headline: 'Awake Until ≤ 30%',
          summary: 'Display and apps stay alive on battery while watching the 30% floor.',
          tone: 'amber',
          request: 'DisplayRequired',
          display: 'Awake',
          keyboard: 'User Level',
        };
  }, [onAc, battery, mode, manualSleep]);

  const toneStyles = {
    emerald: {
      dot: 'bg-emerald-400',
      text: 'text-emerald-300',
      glow: 'from-emerald-400/[0.08] via-transparent to-transparent',
    },
    amber: {
      dot: 'bg-amber-400',
      text: 'text-amber-300',
      glow: 'from-amber-400/[0.08] via-transparent to-transparent',
    },
    rose: {
      dot: 'bg-rose-400',
      text: 'text-rose-300',
      glow: 'from-rose-400/[0.09] via-transparent to-transparent',
    },
    sky: {
      dot: 'bg-sky-400',
      text: 'text-sky-300',
      glow: 'from-sky-400/[0.08] via-transparent to-transparent',
    },
  }[state.tone];

  return (
    <div className="glass-surface overflow-hidden rounded-[28px] p-6 sm:p-10">
      <div className="grid items-center gap-10 lg:grid-cols-[1fr_1.05fr] lg:gap-14">
        {/* Minimal Controls (Only 3 Focused Inputs) */}
        <div className="space-y-7">
          {/* 1. Power Source */}
          <div>
            <p className="mb-3 text-xs font-medium text-zinc-500">Power Source</p>
            <div className="grid grid-cols-2 gap-1.5 rounded-full border border-white/[0.08] bg-black/35 p-1.5">
              <button
                type="button"
                onClick={() => setOnAc(true)}
                className={`inline-flex items-center justify-center gap-2 rounded-full py-2.5 text-xs font-medium transition ${
                  onAc
                    ? 'bg-white/[0.11] text-white shadow-[inset_0_1px_0_rgba(255,255,255,0.16)]'
                    : 'text-zinc-500 hover:text-zinc-200'
                }`}
              >
                <Plug className="h-3.5 w-3.5" />
                Plugged In
              </button>
              <button
                type="button"
                onClick={() => setOnAc(false)}
                className={`inline-flex items-center justify-center gap-2 rounded-full py-2.5 text-xs font-medium transition ${
                  !onAc
                    ? 'bg-white/[0.11] text-white shadow-[inset_0_1px_0_rgba(255,255,255,0.16)]'
                    : 'text-zinc-500 hover:text-zinc-200'
                }`}
              >
                <BatteryLow className="h-3.5 w-3.5" />
                On Battery
              </button>
            </div>
          </div>

          {/* 2. Battery Charge Slider */}
          <div>
            <div className="mb-3 flex items-baseline justify-between">
              <span className="text-xs font-medium text-zinc-500">Battery Charge</span>
              <span className="tabular font-mono text-sm font-medium text-zinc-100">
                {battery}%
                <span className="ml-2 text-xs font-normal text-zinc-500">
                  {battery <= 30 ? '≤ 30% floor' : 'floor 30%'}
                </span>
              </span>
            </div>
            <input
              type="range"
              min={8}
              max={100}
              value={battery}
              onChange={(e) => setBattery(Number(e.target.value))}
              className="h-1.5 w-full cursor-pointer appearance-none rounded-full bg-white/10 accent-emerald-400"
              aria-label="Simulated battery percentage"
            />
          </div>

          {/* 3. Keep Awake Mode + Manual Sleep */}
          <div className="flex flex-wrap items-center justify-between gap-3 pt-1">
            <div className="inline-flex rounded-full border border-white/[0.08] bg-black/35 p-1">
              {(['Background', 'Screen'] as const).map((m) => (
                <button
                  key={m}
                  type="button"
                  onClick={() => setMode(m)}
                  className={`rounded-full px-3.5 py-1.5 text-xs font-medium transition ${
                    mode === m
                      ? 'bg-white/[0.11] text-white'
                      : 'text-zinc-500 hover:text-zinc-200'
                  }`}
                >
                  {m === 'Background' ? 'Background' : 'Screen + CPU'}
                </button>
              ))}
            </div>

            <button
              type="button"
              onClick={() => setManualSleep((v) => !v)}
              className={`inline-flex items-center gap-2 rounded-full border px-4 py-1.5 text-xs font-medium transition ${
                manualSleep
                  ? 'border-sky-400/35 bg-sky-400/12 text-sky-200'
                  : 'border-white/[0.08] bg-white/[0.02] text-zinc-400 hover:border-white/15 hover:text-zinc-200'
              }`}
            >
              <Moon className="h-3.5 w-3.5" />
              {manualSleep ? 'Manual Sleep On' : 'Simulate Manual Sleep'}
            </button>
          </div>
        </div>

        {/* Calm Editorial Outcome Readout */}
        <div
          className={`relative overflow-hidden rounded-[22px] border border-white/[0.075] bg-gradient-to-b ${toneStyles.glow} bg-[#090b10] p-7 sm:p-8`}
        >
          <div className="flex items-center gap-2.5">
            <span className={`h-2 w-2 rounded-full ${toneStyles.dot}`} />
            <span className={`font-mono text-xs font-medium ${toneStyles.text}`}>{state.tier}</span>
          </div>

          <div className="mt-4 flex items-center gap-3">
            {state.tone === 'rose' ? (
              <ShieldAlert className="h-5 w-5 shrink-0 text-rose-300" />
            ) : state.tone === 'sky' ? (
              <Moon className="h-5 w-5 shrink-0 text-sky-300" />
            ) : state.tone === 'amber' ? (
              <SunDim className="h-5 w-5 shrink-0 text-amber-300" />
            ) : (
              <Zap className="h-5 w-5 shrink-0 text-emerald-300" />
            )}
            <h3 className="text-xl font-semibold tracking-[-0.02em] text-zinc-100 sm:text-2xl">
              {state.headline}
            </h3>
          </div>

          <p className="mt-2.5 text-sm leading-relaxed text-zinc-400">{state.summary}</p>

          <dl className="mt-7 divide-y divide-white/[0.06] border-t border-white/[0.06] text-xs">
            <div className="flex items-center justify-between py-3">
              <dt className="text-zinc-500">Kernel Request</dt>
              <dd className="font-mono text-zinc-200">{state.request}</dd>
            </div>
            <div className="flex items-center justify-between py-3">
              <dt className="text-zinc-500">Display</dt>
              <dd className="font-medium text-zinc-200">{state.display}</dd>
            </div>
            <div className="flex items-center justify-between py-3">
              <dt className="text-zinc-500">Keyboard Backlight</dt>
              <dd className="font-medium text-zinc-200">{state.keyboard}</dd>
            </div>
          </dl>
        </div>
      </div>
    </div>
  );
}
