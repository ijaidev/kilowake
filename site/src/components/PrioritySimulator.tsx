import { useMemo, useState } from 'react';
import { AnimatePresence, motion } from 'motion/react';
import { BatteryLow, Moon, Plug, ShieldAlert, SunDim, Zap } from 'lucide-react';

interface EngineOutcome {
  id: string;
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
        id: 'p0',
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
        id: onAc ? 'p1-ac' : 'p1-dc',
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
        id: 'p2',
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
            id: 'p4-bg',
            tier: 'P4 · AC Background',
            headline: 'Screen Off · Apps Running',
            summary: 'Panel powers off after your AC timeout while tasks keep running.',
            tone: 'emerald',
            request: 'ExecutionRequired',
            display: 'Hardware Off',
            keyboard: 'Auto-Off (HID)',
          }
        : {
            id: 'p4-scr',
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
          id: 'p5-bg',
          tier: 'P5 · Battery Dim',
          headline: '0% Backlight Dim',
          summary: 'Blocks Modern Standby forced-sleep on battery until ≤ 30% or AC.',
          tone: 'amber',
          request: 'DisplayRequired (Dim)',
          display: '0% WMI Brightness',
          keyboard: 'Auto-Off (HID)',
        }
      : {
          id: 'p5-scr',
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
      dot: 'bg-emerald-400 shadow-[0_0_10px_rgba(52,211,153,0.8)]',
      text: 'text-emerald-300',
      bar: 'bg-emerald-400',
      glow: 'from-emerald-400/[0.085] via-transparent to-transparent',
    },
    amber: {
      dot: 'bg-amber-400 shadow-[0_0_10px_rgba(251,191,36,0.75)]',
      text: 'text-amber-300',
      bar: 'bg-amber-400',
      glow: 'from-amber-400/[0.085] via-transparent to-transparent',
    },
    rose: {
      dot: 'bg-rose-400 shadow-[0_0_10px_rgba(251,113,133,0.8)]',
      text: 'text-rose-300',
      bar: 'bg-rose-400',
      glow: 'from-rose-400/[0.095] via-transparent to-transparent',
    },
    sky: {
      dot: 'bg-sky-400 shadow-[0_0_10px_rgba(56,189,248,0.8)]',
      text: 'text-sky-300',
      bar: 'bg-sky-400',
      glow: 'from-sky-400/[0.085] via-transparent to-transparent',
    },
  }[state.tone];

  // Exact percentage positions on the [8..100] range
  const fillPct = ((battery - 8) / (100 - 8)) * 100;
  const thresholdPct = ((30 - 8) / (100 - 8)) * 100;

  return (
    <div className="glass-surface overflow-hidden rounded-[28px] p-6 sm:p-10">
      <div className="grid items-stretch gap-8 lg:grid-cols-2 lg:gap-12">
        {/* Left: Balanced Full-Width Tactile Controls */}
        <div className="flex flex-col justify-between gap-6">
          {/* 1. Power Source */}
          <div>
            <p className="mb-2.5 text-xs font-medium text-zinc-500">Power Source</p>
            <div className="grid grid-cols-2 gap-1 rounded-full border border-white/[0.08] bg-black/40 p-1">
              {[
                { val: true, label: 'Plugged In', Icon: Plug },
                { val: false, label: 'On Battery', Icon: BatteryLow },
              ].map(({ val, label, Icon }) => {
                const active = onAc === val;
                return (
                  <button
                    key={label}
                    type="button"
                    onClick={() => setOnAc(val)}
                    className={`relative inline-flex cursor-pointer items-center justify-center gap-2 rounded-full py-2.5 text-xs font-medium transition ${
                      active ? 'text-white' : 'text-zinc-500 hover:text-zinc-200'
                    }`}
                  >
                    {active && (
                      <motion.span
                        layoutId="sim-power-pill"
                        transition={{ type: 'spring', stiffness: 460, damping: 35 }}
                        className="absolute inset-0 rounded-full border border-white/14 bg-white/[0.1] shadow-[inset_0_1px_0_rgba(255,255,255,0.16)]"
                      />
                    )}
                    <Icon className="relative z-10 h-3.5 w-3.5" />
                    <span className="relative z-10">{label}</span>
                  </button>
                );
              })}
            </div>
          </div>

          {/* 2. Precision Hardware Battery Slider with 30% Notch */}
          <div>
            <div className="mb-3 flex items-baseline justify-between">
              <span className="text-xs font-medium text-zinc-500">Battery Charge</span>
              <div className="flex items-center gap-2">
                <span className="tabular font-mono text-sm font-semibold text-zinc-100">
                  {battery}%
                </span>
                <span
                  className={`rounded-full px-2 py-0.5 font-mono text-[10px] ${
                    !onAc && battery <= 30
                      ? 'bg-rose-400/15 text-rose-300'
                      : 'bg-white/[0.05] text-zinc-500'
                  }`}
                >
                  {!onAc && battery <= 30 ? '≤ 30% Trigger' : 'Floor 30%'}
                </span>
              </div>
            </div>

            <div className="relative flex h-6 items-center">
              {/* Custom Track */}
              <div className="relative h-1.5 w-full overflow-hidden rounded-full bg-white/[0.09]">
                <div
                  className={`h-full rounded-full transition-[background-color] duration-300 ${toneStyles.bar}`}
                  style={{ width: `${fillPct}%` }}
                />
              </div>

              {/* 30% Auto-Sleep Threshold Marker */}
              <div
                className="pointer-events-none absolute top-1/2 h-3.5 w-[1.5px] -translate-y-1/2 rounded-full bg-white/35"
                style={{ left: `${thresholdPct}%` }}
                aria-hidden="true"
              />

              <input
                type="range"
                min={8}
                max={100}
                value={battery}
                onChange={(e) => setBattery(Number(e.target.value))}
                className="kw-slider absolute inset-0 h-full w-full"
                aria-label="Simulated battery percentage"
              />
            </div>
          </div>

          {/* 3. Keep-Awake Mode (Full Width Symmetrical) */}
          <div>
            <p className="mb-2.5 text-xs font-medium text-zinc-500">Keep-Awake Mode</p>
            <div className="grid grid-cols-2 gap-1 rounded-full border border-white/[0.08] bg-black/40 p-1">
              {(
                [
                  { id: 'Background', label: 'Background (0% Dim)' },
                  { id: 'Screen', label: 'Screen + CPU' },
                ] as const
              ).map((item) => {
                const active = mode === item.id;
                return (
                  <button
                    key={item.id}
                    type="button"
                    onClick={() => setMode(item.id)}
                    className={`relative cursor-pointer rounded-full py-2 text-xs font-medium transition ${
                      active ? 'text-white' : 'text-zinc-500 hover:text-zinc-200'
                    }`}
                  >
                    {active && (
                      <motion.span
                        layoutId="sim-mode-pill"
                        transition={{ type: 'spring', stiffness: 460, damping: 35 }}
                        className="absolute inset-0 rounded-full border border-white/14 bg-white/[0.1] shadow-[inset_0_1px_0_rgba(255,255,255,0.16)]"
                      />
                    )}
                    <span className="relative z-10">{item.label}</span>
                  </button>
                );
              })}
            </div>
          </div>

          {/* 4. Manual Sleep Tactile Switch Row (Mirrors Desktop App) */}
          <button
            type="button"
            role="switch"
            aria-checked={manualSleep}
            onClick={() => setManualSleep((v) => !v)}
            className="flex w-full cursor-pointer items-center justify-between rounded-2xl border border-white/[0.08] bg-black/30 px-4 py-3 text-left transition hover:border-white/15 hover:bg-white/[0.03]"
          >
            <div className="flex items-center gap-3">
              <Moon className={`h-4 w-4 transition ${manualSleep ? 'text-sky-300' : 'text-zinc-500'}`} />
              <div>
                <p className="text-xs font-medium text-zinc-200">Manual Sleep Active</p>
                <p className="text-[11px] text-zinc-500">
                  Test how AC reconnect respects manual sleep
                </p>
              </div>
            </div>
            <span
              className={`relative inline-flex h-5 w-9 shrink-0 items-center rounded-full p-0.5 transition-colors duration-200 ${
                manualSleep ? 'bg-sky-400' : 'bg-white/15'
              }`}
            >
              <motion.span
                layout
                transition={{ type: 'spring', stiffness: 520, damping: 34 }}
                className={`block h-4 w-4 rounded-full bg-white shadow-sm ${
                  manualSleep ? 'ml-auto' : 'ml-0'
                }`}
              />
            </span>
          </button>
        </div>

        {/* Right: Animated Outcome Readout Card */}
        <div
          className={`relative flex flex-col justify-between overflow-hidden rounded-[22px] border border-white/[0.08] bg-gradient-to-b ${toneStyles.glow} bg-[#090b10] p-7 transition-colors duration-300 sm:p-8`}
        >
          <AnimatePresence mode="wait" initial={false}>
            <motion.div
              key={state.id}
              initial={{ opacity: 0, y: 6 }}
              animate={{ opacity: 1, y: 0 }}
              exit={{ opacity: 0, y: -5 }}
              transition={{ duration: 0.2, ease: [0.22, 1, 0.36, 1] }}
              className="flex h-full flex-col justify-between"
            >
              <div>
                <div className="flex items-center gap-2.5">
                  <span className={`h-2 w-2 rounded-full ${toneStyles.dot}`} />
                  <span className={`font-mono text-xs font-medium ${toneStyles.text}`}>
                    {state.tier}
                  </span>
                </div>

                <div className="mt-5 flex items-center gap-3">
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

                <p className="mt-3 text-sm leading-relaxed text-zinc-400">{state.summary}</p>
              </div>

              <dl className="mt-8 divide-y divide-white/[0.06] border-t border-white/[0.06] text-xs">
                <div className="flex items-center justify-between py-3.5">
                  <dt className="text-zinc-500">Kernel Request</dt>
                  <dd className="font-mono text-zinc-200">{state.request}</dd>
                </div>
                <div className="flex items-center justify-between py-3.5">
                  <dt className="text-zinc-500">Display</dt>
                  <dd className="font-medium text-zinc-200">{state.display}</dd>
                </div>
                <div className="flex items-center justify-between py-3.5">
                  <dt className="text-zinc-500">Keyboard Backlight</dt>
                  <dd className="font-medium text-zinc-200">{state.keyboard}</dd>
                </div>
              </dl>
            </motion.div>
          </AnimatePresence>
        </div>
      </div>
    </div>
  );
}
