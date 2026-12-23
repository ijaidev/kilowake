import { useEffect, useRef, useState, type ReactNode } from 'react';
import { motion, useSpring } from 'motion/react';
import { Info } from 'lucide-react';
import { Tooltip } from './Tooltip';

/**
 * Interactive Frosted Glass Card with smooth cursor-following specular spotlight.
 */
export function SpotlightCard({
  children,
  className = '',
  innerClassName = '',
  hoverable = false,
}: {
  children: ReactNode;
  className?: string;
  innerClassName?: string;
  hoverable?: boolean;
}) {
  const ref = useRef<HTMLDivElement>(null);

  const handleMove = (e: React.MouseEvent<HTMLDivElement>) => {
    const el = ref.current;
    if (!el) return;
    const r = el.getBoundingClientRect();
    el.style.setProperty('--mx', `${e.clientX - r.left}px`);
    el.style.setProperty('--my', `${e.clientY - r.top}px`);
  };

  return (
    <div
      ref={ref}
      onMouseMove={handleMove}
      className={`glass-card overflow-hidden ${hoverable ? 'glass-card-hover' : ''} ${className}`}
    >
      <div className="glass-spotlight" />
      <div className={`relative z-10 ${innerClassName}`}>{children}</div>
    </div>
  );
}

/**
 * Spring-interpolated rolling number display (zero jitter, tabular-nums).
 */
export function AnimatedNumber({
  value,
  decimals = 0,
  className = '',
}: {
  value: number;
  decimals?: number;
  className?: string;
}) {
  const spring = useSpring(value, { stiffness: 180, damping: 24, mass: 0.6 });
  const [display, setDisplay] = useState(value);

  useEffect(() => {
    spring.set(value);
  }, [spring, value]);

  useEffect(() => {
    return spring.on('change', (latest) => setDisplay(latest));
  }, [spring]);

  return <span className={`tabular ${className}`}>{display.toFixed(decimals)}</span>;
}

/**
 * Apple iOS 18 / macOS Sequoia-grade squishy spring Toggle Switch.
 * Thumb stretches horizontally while pressed and snaps across with lively spring physics.
 */
export function Toggle({
  checked,
  onChange,
  disabled = false,
  tone = 'emerald',
}: {
  checked: boolean;
  onChange: (next: boolean) => void;
  disabled?: boolean;
  tone?: 'emerald' | 'white';
}) {
  const [pressed, setPressed] = useState(false);

  const onTrack = tone === 'white' ? 'bg-zinc-100 border-white/40' : 'bg-emerald-400/90 border-emerald-300/30';
  const knobColor = checked && tone === 'white' ? 'bg-zinc-950' : 'bg-white';

  const thumbW = pressed ? 21 : 17;
  const thumbX = checked ? (pressed ? 17 : 21) : 2;

  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      disabled={disabled}
      onPointerDown={() => !disabled && setPressed(true)}
      onPointerUp={() => setPressed(false)}
      onPointerLeave={() => setPressed(false)}
      onClick={() => !disabled && onChange(!checked)}
      className={`relative inline-flex h-[24px] w-[42px] shrink-0 cursor-pointer items-center rounded-full border transition-colors duration-200 focus:outline-none ${
        checked ? onTrack : 'bg-white/[0.09] border-white/[0.1]'
      } ${disabled ? 'opacity-35 cursor-not-allowed' : ''}`}
    >
      <motion.span
        animate={{ x: thumbX, width: thumbW }}
        transition={{ type: 'spring', stiffness: 620, damping: 30, mass: 0.65 }}
        className={`block h-[17px] rounded-full shadow-md ${knobColor}`}
      />
    </button>
  );
}

/**
 * macOS Control Center-inspired Thick Liquid Glass Drag Slider.
 * Silky 120fps pointer-capture dragging with live filled track and embedded value readout.
 */
export function GlassSlider({
  value,
  min = 5,
  max = 95,
  onChange,
  onCommit,
  label,
  icon,
  disabled = false,
}: {
  value: number;
  min?: number;
  max?: number;
  onChange: (v: number) => void;
  onCommit: (v: number) => void;
  label: string;
  icon?: ReactNode;
  disabled?: boolean;
}) {
  const trackRef = useRef<HTMLDivElement>(null);
  const [dragging, setDragging] = useState(false);
  const latestRef = useRef(value);
  latestRef.current = value;

  const pct = Math.max(0, Math.min(100, ((value - min) / (max - min)) * 100));

  const calcFromClientX = (clientX: number) => {
    const el = trackRef.current;
    if (!el) return latestRef.current;
    const r = el.getBoundingClientRect();
    const ratio = Math.max(0, Math.min(1, (clientX - r.left) / r.width));
    return Math.round(min + ratio * (max - min));
  };

  return (
    <div
      ref={trackRef}
      onPointerDown={(e) => {
        if (disabled) return;
        e.currentTarget.setPointerCapture(e.pointerId);
        setDragging(true);
        const next = calcFromClientX(e.clientX);
        onChange(next);
      }}
      onPointerMove={(e) => {
        if (!dragging || disabled) return;
        const next = calcFromClientX(e.clientX);
        if (next !== latestRef.current) onChange(next);
      }}
      onPointerUp={(e) => {
        if (!dragging) return;
        setDragging(false);
        e.currentTarget.releasePointerCapture(e.pointerId);
        onCommit(latestRef.current);
      }}
      className={`glass-inset relative h-[42px] w-full overflow-hidden rounded-xl select-none touch-none ${
        disabled ? 'opacity-35 pointer-events-none' : 'cursor-ew-resize'
      }`}
    >
      {/* Smooth spring filled bar */}
      <motion.div
        className="absolute inset-y-0 left-0 rounded-xl bg-gradient-to-r from-white/[0.16] to-white/[0.28]"
        animate={{ width: `${Math.max(6, pct)}%` }}
        transition={
          dragging
            ? { duration: 0.04, ease: 'linear' }
            : { type: 'spring', stiffness: 360, damping: 32 }
        }
      >
        <div className="absolute right-1.5 top-1/2 h-5 w-[3px] -translate-y-1/2 rounded-full bg-white/80 shadow-sm" />
      </motion.div>

      {/* Embedded label & crisp tabular percentage */}
      <div className="pointer-events-none relative z-10 flex h-full items-center justify-between px-3.5">
        <span className="flex items-center gap-2 text-[12.5px] font-medium text-zinc-100">
          {icon}
          {label}
        </span>
        <motion.span
          animate={{ scale: dragging ? 1.1 : 1 }}
          transition={{ type: 'spring', stiffness: 500, damping: 28 }}
          className="tabular text-[13.5px] font-semibold text-white"
        >
          {value}%
        </motion.span>
      </div>
    </div>
  );
}

export interface SegmentOption<T extends string | number> {
  value: T;
  label: string;
  icon?: ReactNode;
}

export function SegmentedControl<T extends string | number>({
  id,
  options,
  value,
  onChange,
  disabled = false,
  fullWidth = false,
  compact = false,
}: {
  id: string;
  options: SegmentOption<T>[];
  value: T;
  onChange: (val: T) => void;
  disabled?: boolean;
  fullWidth?: boolean;
  compact?: boolean;
}) {
  return (
    <div
      className={`glass-inset relative inline-flex items-center overflow-hidden rounded-[10px] p-[3px] gap-0.5 ${
        fullWidth ? 'w-full' : ''
      } ${disabled ? 'opacity-35 pointer-events-none' : ''}`}
    >
      {options.map((opt) => {
        const active = opt.value === value;
        return (
          <motion.button
            key={String(opt.value)}
            type="button"
            whileTap={{ scale: 0.96 }}
            onClick={() => onChange(opt.value)}
            className={`relative flex items-center justify-center gap-1.5 rounded-[7px] transition-colors cursor-pointer ${
              fullWidth ? 'flex-1' : ''
            } ${compact ? 'px-2.5 py-1.5 text-[11.5px]' : 'px-3 py-1.5 text-[12px]'} ${
              active ? 'text-white font-medium' : 'text-zinc-400 hover:text-zinc-200'
            }`}
          >
            {active && (
              <motion.span
                layoutId={`seg-${id}`}
                transition={{ type: 'spring', stiffness: 500, damping: 34 }}
                className="absolute inset-0 rounded-[7px] bg-white/[0.13] border border-white/[0.15] shadow-sm"
              />
            )}
            <span className="relative z-10 flex items-center gap-1.5 whitespace-nowrap">
              {opt.icon}
              {opt.label}
            </span>
          </motion.button>
        );
      })}
    </div>
  );
}

export function SectionTitle({
  children,
  right,
}: {
  children: ReactNode;
  right?: ReactNode;
}) {
  return (
    <div className="flex items-center justify-between px-1 mb-2.5">
      <h3 className="text-[11px] font-semibold uppercase tracking-[0.12em] text-zinc-500">
        {children}
      </h3>
      {right}
    </div>
  );
}

export function SettingRow({
  icon,
  title,
  hint,
  tooltip,
  right,
  dimmed = false,
}: {
  icon?: ReactNode;
  title: string;
  hint?: string;
  tooltip?: { title?: string; content: ReactNode };
  right: ReactNode;
  dimmed?: boolean;
}) {
  return (
    <div
      className={`flex min-h-[54px] items-center justify-between gap-5 py-2.5 transition-opacity ${
        dimmed ? 'opacity-35 pointer-events-none' : ''
      }`}
    >
      <div className="flex items-center gap-3.5 min-w-0">
        {icon && (
          <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-lg bg-white/[0.045] border border-white/[0.065] text-zinc-300">
            {icon}
          </div>
        )}
        <div className="min-w-0">
          {tooltip ? (
            <Tooltip title={tooltip.title ?? title} content={tooltip.content}>
              <div className="group inline-flex max-w-full items-center gap-1.5 text-[13.5px] font-medium text-zinc-100 leading-snug cursor-help">
                <span className="truncate">{title}</span>
                <Info
                  size={12}
                  strokeWidth={1.8}
                  className="shrink-0 text-zinc-500/70 group-hover:text-zinc-200 transition-colors"
                />
              </div>
            </Tooltip>
          ) : (
            <div className="text-[13.5px] font-medium text-zinc-100 leading-snug truncate">
              {title}
            </div>
          )}
          {hint && <div className="text-[11.5px] text-zinc-500 mt-0.5 leading-snug">{hint}</div>}
        </div>
      </div>
      <div className="shrink-0">{right}</div>
    </div>
  );
}

export function Divider() {
  return <div className="h-px bg-white/[0.055]" />;
}

export function GlassButton({
  children,
  onClick,
  variant = 'ghost',
  disabled = false,
  className = '',
}: {
  children: ReactNode;
  onClick?: () => void;
  variant?: 'ghost' | 'primary' | 'danger';
  disabled?: boolean;
  className?: string;
}) {
  const styles =
    variant === 'primary'
      ? 'bg-zinc-100 text-zinc-950 hover:bg-white border border-white/50 font-semibold shadow-sm'
      : variant === 'danger'
        ? 'bg-rose-500/90 text-white hover:bg-rose-500 border border-rose-400/30 font-medium'
        : 'bg-white/[0.05] text-zinc-200 hover:bg-white/[0.1] hover:text-white border border-white/[0.08] font-medium';

  return (
    <motion.button
      type="button"
      disabled={disabled}
      whileHover={disabled ? undefined : { y: -1 }}
      whileTap={disabled ? undefined : { scale: 0.96 }}
      transition={{ type: 'spring', stiffness: 520, damping: 28 }}
      onClick={onClick}
      className={`inline-flex items-center justify-center gap-2 rounded-xl px-3.5 py-2 text-[12.5px] transition-colors cursor-pointer disabled:opacity-35 disabled:cursor-not-allowed ${styles} ${className}`}
    >
      {children}
    </motion.button>
  );
}

export const staggerContainer = {
  hidden: { opacity: 0 },
  show: {
    opacity: 1,
    transition: { staggerChildren: 0.04, delayChildren: 0.01 },
  },
  exit: { opacity: 0, transition: { duration: 0.1 } },
};

export const staggerItem = {
  hidden: { opacity: 0, y: 10 },
  show: {
    opacity: 1,
    y: 0,
    transition: { type: 'spring' as const, stiffness: 420, damping: 32 },
  },
};
