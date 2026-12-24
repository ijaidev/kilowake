import { useMemo, useState } from 'react';
import {
  BatteryCharging,
  BatteryLow,
  Keyboard,
  Monitor,
  MonitorOff,
  Moon,
  Plug,
  ShieldAlert,
  ShieldCheck,
  SunDim,
  Zap,
} from 'lucide-react';

interface PriorityResult {
  tier: string;
  tierLabel: string;
  tone: 'rose' | 'amber' | 'emerald' | 'sky' | 'zinc';
  powerRequest: string;
  screenState: string;
  keyboardState: string;
  explanation: string;
}

const LADDER = [
  { id: 'P0', name: 'Critical Floor', desc: 'Hardware safety floor overrides all holds' },
  { id: 'P1', name: 'Manual Sleep', desc: 'Stays asleep on AC when manually put to sleep' },
  { id: 'P2', name: 'Auto-Sleep ≤30%', desc: 'Modern Standby (S0) at ≤ 30% overrides Keep Awake' },
  { id: 'P4', name: 'AC Power Rules', desc: 'Execution (screen-off) or Display hold on charger' },
  { id: 'P5', name: 'Battery Awake', desc: 'Display (Dim 0%) respects DC Display Off timeout' },
  { id: 'P6', name: 'Windows Policy', desc: 'All kernel PowerRequests cleanly released' },
];

export default function PrioritySimulator() {
  const [onAc, setOnAc] = useState(false);
  const [battery, setBattery] = useState(64);
  const [manualSleep, setManualSleep] = useState(false);
  const [keepAwakeAc, setKeepAwakeAc] = useState(true);
  const [keepAwakeBattery, setKeepAwakeBattery] = useState(true);
  const [mode, setMode] = useState<'Execution' | 'Display'>('Execution');
  const [idleReached, setIdleReached] = useState(true);

  const result = useMemo<PriorityResult>(() => {
    if (!onAc && battery <= 13) {
      return {
        tier: 'P0',
        tierLabel: 'Critical Battery Safety Floor',
        tone: 'rose',
        powerRequest: 'Released (None)',
        screenState: 'Restored → Windows Critical Action',
        keyboardState: 'Restored before critical action',
        explanation:
          'At ≤ 13% on battery, PowerGuard yields every PowerRequest and lets Windows execute emergency hibernation so you never lose unsaved work.',
      };
    }

    if (manualSleep) {
      return {
        tier: 'P1',
        tierLabel: 'Manual Sleep Protection',
        tone: 'sky',
        powerRequest: 'Suppressed (None)',
        screenState: 'Asleep (Respects Manual Sleep)',
        keyboardState: 'Off while asleep',
        explanation: onAc
          ? 'You put the laptop to sleep manually. Even though AC reconnected, Only Wake After Auto-Sleep keeps it asleep while charging.'
          : 'Manual sleep clears the auto-sleep marker and releases Keep Awake so your laptop stays asleep until you wake it.',
      };
    }

    if (!onAc && battery <= 30) {
      return {
        tier: 'P2',
        tierLabel: 'Low-Battery Auto-Sleep',
        tone: 'rose',
        powerRequest: 'Released → Modern Standby (S0)',
        screenState: 'Modern Standby · Wake Event 105 Armed',
        keyboardState: 'Restored pre-sleep, off in S0',
        explanation:
          'Auto-Sleep at ≤ 30% outranks Keep Awake on Battery. PowerGuard restores brightness, releases PowerRequest, enters Modern Standby, and arms Kernel-Power Event 105 to auto-wake on AC.',
      };
    }

    if (onAc && keepAwakeAc) {
      const isBg = mode === 'Execution';
      return {
        tier: 'P4',
        tierLabel: isBg ? 'AC Background Active' : 'AC Screen + CPU Active',
        tone: 'emerald',
        powerRequest: isBg ? 'PowerRequestExecutionRequired' : 'PowerRequestDisplayRequired',
        screenState: isBg
          ? idleReached
            ? 'Hardware Screen Off (Apps Running)'
            : 'Awake (Screen turns off after AC timeout)'
          : 'Screen & CPU Kept Awake',
        keyboardState: isBg && idleReached ? 'Auto-Off (HID LampArray / ACPI)' : 'Normal user level',
        explanation: isBg
          ? 'On AC in Background mode, Windows turns off the physical panel after your AC Display Off timeout while apps and servers keep running uninterrupted.'
          : 'On AC in Screen + CPU mode, both the display and background processes remain awake continuously without touching your saved Windows power plan.',
      };
    }

    if (!onAc && keepAwakeAc && keepAwakeBattery) {
      const isBg = mode === 'Execution';
      return {
        tier: 'P5',
        tierLabel: isBg ? 'DC Background (0% Dim Safe)' : 'DC Screen + CPU Active',
        tone: 'amber',
        powerRequest: isBg ? 'PowerRequestDisplayRequired (Dim)' : 'PowerRequestDisplayRequired',
        screenState: isBg
          ? idleReached
            ? 'Dimmed to 0% Backlight (Blocks S0 Sleep)'
            : 'Awake (Dims to 0% after DC Display Off)'
          : 'Screen & CPU Awake until ≤ 30%',
        keyboardState: isBg && idleReached ? 'Auto-Off (Restores on input)' : 'Normal user level',
        explanation: isBg
          ? 'Windows 11 Modern Standby forces sleep if the screen turns off on battery. PowerGuard holds DisplayRequired and dims WMI brightness to 0% + turns off keyboard backlight until input or AC handoff.'
          : 'Keeps both display and apps awake on battery while continuously watching the 30% Auto-Sleep floor.',
      };
    }

    return {
      tier: 'P6',
      tierLabel: 'Windows Default Policy',
      tone: 'zinc',
      powerRequest: 'None',
      screenState: 'Controlled by Windows Power Plan',
      keyboardState: 'Follows Windows display off',
      explanation:
        'No Keep Awake hold is active. PowerGuard passively listens for kernel WM_POWERBROADCAST events at 0% idle CPU.',
    };
  }, [onAc, battery, manualSleep, keepAwakeAc, keepAwakeBattery, mode, idleReached]);

  const toneBadge = {
    rose: 'border-rose-400/35 bg-rose-400/12 text-rose-300',
    amber: 'border-amber-400/35 bg-amber-400/12 text-amber-300',
    emerald: 'border-emerald-400/35 bg-emerald-400/12 text-emerald-300',
    sky: 'border-sky-400/35 bg-sky-400/12 text-sky-300',
    zinc: 'border-white/15 bg-white/[0.06] text-zinc-300',
  }[result.tone];

  return (
    <div className="glass-panel overflow-hidden rounded-3xl p-5 sm:p-7">
      <div className="grid gap-7 lg:grid-cols-[1.05fr_1fr]">
        {/* Interactive Controls */}
        <div className="space-y-4">
          <div className="flex items-center justify-between">
            <div>
              <p className="font-mono text-[11px] font-medium tracking-wider text-emerald-300 uppercase">
                Interactive Arbitrator Demo
              </p>
              <h3 className="mt-1 text-lg font-semibold tracking-tight text-white">
                Test the P0–P6 Priority Engine
              </h3>
            </div>
            <span className={`rounded-full border px-2.5 py-0.5 font-mono text-[11px] font-semibold ${toneBadge}`}>
              {result.tier} Wins
            </span>
          </div>

          {/* Power Source Switch */}
          <div className="grid grid-cols-2 gap-2 rounded-2xl border border-white/[0.07] bg-black/30 p-1.5">
            <button
              type="button"
              onClick={() => setOnAc(true)}
              className={`inline-flex items-center justify-center gap-2 rounded-xl py-2 text-xs font-medium transition ${
                onAc
                  ? 'border border-emerald-400/30 bg-emerald-400/15 text-emerald-200'
                  : 'text-zinc-400 hover:text-white'
              }`}
            >
              <Plug className="h-3.5 w-3.5" />
              Plugged In (AC)
            </button>
            <button
              type="button"
              onClick={() => setOnAc(false)}
              className={`inline-flex items-center justify-center gap-2 rounded-xl py-2 text-xs font-medium transition ${
                !onAc
                  ? 'border border-amber-400/30 bg-amber-400/15 text-amber-200'
                  : 'text-zinc-400 hover:text-white'
              }`}
            >
              <BatteryLow className="h-3.5 w-3.5" />
              On Battery (DC)
            </button>
          </div>

          {/* Battery Slider */}
          <div className="rounded-2xl border border-white/[0.07] bg-black/25 p-3.5">
            <div className="mb-2 flex items-center justify-between text-xs">
              <span className="text-zinc-300">Battery Charge</span>
              <span className="tabular font-mono font-semibold text-white">
                {battery}%{' '}
                {battery <= 13 ? (
                  <span className="text-rose-400">(Critical)</span>
                ) : battery <= 30 ? (
                  <span className="text-rose-300">(≤ 30% Sleep Threshold)</span>
                ) : (
                  <span className="text-zinc-500">(Threshold: 30%)</span>
                )}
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

          {/* Toggle Pills */}
          <div className="grid grid-cols-2 gap-2.5 text-xs">
            <button
              type="button"
              onClick={() => setKeepAwakeAc((v) => !v)}
              className={`flex items-center justify-between rounded-xl border px-3 py-2.5 transition ${
                keepAwakeAc
                  ? 'border-white/15 bg-white/[0.07] text-white'
                  : 'border-white/[0.06] bg-black/20 text-zinc-400'
              }`}
            >
              <span>Keep Awake AC</span>
              <span className={`font-mono text-[10px] ${keepAwakeAc ? 'text-emerald-300' : 'text-zinc-500'}`}>
                {keepAwakeAc ? 'ON' : 'OFF'}
              </span>
            </button>

            <button
              type="button"
              onClick={() => setKeepAwakeBattery((v) => !v)}
              className={`flex items-center justify-between rounded-xl border px-3 py-2.5 transition ${
                keepAwakeBattery && keepAwakeAc
                  ? 'border-white/15 bg-white/[0.07] text-white'
                  : 'border-white/[0.06] bg-black/20 text-zinc-400'
              }`}
            >
              <span>Keep Awake DC</span>
              <span
                className={`font-mono text-[10px] ${
                  keepAwakeBattery && keepAwakeAc ? 'text-emerald-300' : 'text-zinc-500'
                }`}
              >
                {keepAwakeBattery && keepAwakeAc ? 'ON' : 'OFF'}
              </span>
            </button>

            <button
              type="button"
              onClick={() => setMode((m) => (m === 'Execution' ? 'Display' : 'Execution'))}
              className="flex items-center justify-between rounded-xl border border-white/15 bg-white/[0.07] px-3 py-2.5 text-white transition hover:border-white/25"
            >
              <span>Mode</span>
              <span className="font-mono text-[10px] text-emerald-300">
                {mode === 'Execution' ? 'Background' : 'Screen + CPU'}
              </span>
            </button>

            <button
              type="button"
              onClick={() => setManualSleep((v) => !v)}
              className={`flex items-center justify-between rounded-xl border px-3 py-2.5 transition ${
                manualSleep
                  ? 'border-sky-400/35 bg-sky-400/12 text-sky-200'
                  : 'border-white/[0.06] bg-black/20 text-zinc-400 hover:text-zinc-200'
              }`}
            >
              <span>Manual Sleep</span>
              <span className="font-mono text-[10px]">{manualSleep ? 'ACTIVE' : 'NO'}</span>
            </button>
          </div>

          <button
            type="button"
            onClick={() => setIdleReached((v) => !v)}
            className="flex w-full items-center justify-between rounded-xl border border-white/[0.07] bg-black/25 px-3.5 py-2 text-xs text-zinc-300 transition hover:border-white/15"
          >
            <span>Windows Display-Off Idle Timeout Reached</span>
            <span className={`font-mono text-[11px] ${idleReached ? 'text-emerald-300' : 'text-zinc-500'}`}>
              {idleReached ? 'YES (Idle)' : 'NO (Active User)'}
            </span>
          </button>
        </div>

        {/* Live Outcome + Ladder */}
        <div className="flex flex-col justify-between gap-4 rounded-2xl border border-white/[0.08] bg-[#080a0f]/90 p-4 sm:p-5">
          <div>
            <div className="flex items-center gap-2">
              {result.tier === 'P0' || result.tier === 'P2' ? (
                <ShieldAlert className="h-4 w-4 text-rose-400" />
              ) : result.tier === 'P1' ? (
                <Moon className="h-4 w-4 text-sky-300" />
              ) : result.tier === 'P4' ? (
                <BatteryCharging className="h-4 w-4 text-emerald-400" />
              ) : result.tier === 'P5' ? (
                <SunDim className="h-4 w-4 text-amber-300" />
              ) : (
                <ShieldCheck className="h-4 w-4 text-zinc-400" />
              )}
              <span className="text-sm font-semibold text-white">{result.tierLabel}</span>
            </div>

            <p className="mt-2 text-xs leading-relaxed text-zinc-400">{result.explanation}</p>

            <div className="mt-4 space-y-2 text-xs">
              <div className="flex items-center justify-between gap-3 rounded-xl border border-white/[0.06] bg-white/[0.025] px-3 py-2">
                <span className="inline-flex items-center gap-1.5 text-zinc-400">
                  <Zap className="h-3.5 w-3.5 text-zinc-500" /> Kernel Request
                </span>
                <span className="font-mono text-[11px] text-zinc-100">{result.powerRequest}</span>
              </div>
              <div className="flex items-center justify-between gap-3 rounded-xl border border-white/[0.06] bg-white/[0.025] px-3 py-2">
                <span className="inline-flex items-center gap-1.5 text-zinc-400">
                  {result.screenState.includes('Off') || result.screenState.includes('Asleep') ? (
                    <MonitorOff className="h-3.5 w-3.5 text-zinc-500" />
                  ) : (
                    <Monitor className="h-3.5 w-3.5 text-zinc-500" />
                  )}
                  Display
                </span>
                <span className="text-right font-medium text-zinc-100">{result.screenState}</span>
              </div>
              <div className="flex items-center justify-between gap-3 rounded-xl border border-white/[0.06] bg-white/[0.025] px-3 py-2">
                <span className="inline-flex items-center gap-1.5 text-zinc-400">
                  <Keyboard className="h-3.5 w-3.5 text-zinc-500" /> Keyboard Backlight
                </span>
                <span className="text-right font-medium text-zinc-100">{result.keyboardState}</span>
              </div>
            </div>
          </div>

          {/* Priority Ladder Indicator */}
          <div className="border-t border-white/[0.07] pt-3.5">
            <p className="mb-2 font-mono text-[10px] tracking-wider text-zinc-500 uppercase">
              Active Priority Tier
            </p>
            <div className="grid grid-cols-2 gap-1.5 sm:grid-cols-3">
              {LADDER.map((tier) => {
                const isWinner = tier.id === result.tier;
                return (
                  <div
                    key={tier.id}
                    className={`rounded-lg border px-2.5 py-1.5 transition ${
                      isWinner
                        ? 'border-emerald-400/40 bg-emerald-400/12 text-white'
                        : 'border-white/[0.05] bg-white/[0.015] text-zinc-500'
                    }`}
                  >
                    <div className="flex items-center gap-1.5">
                      <span
                        className={`font-mono text-[10px] font-semibold ${
                          isWinner ? 'text-emerald-300' : 'text-zinc-500'
                        }`}
                      >
                        {tier.id}
                      </span>
                      <span className="truncate text-[11px] font-medium">{tier.name}</span>
                    </div>
                  </div>
                );
              })}
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
