import type { ReactNode } from 'react';
import { motion } from 'motion/react';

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
  const onBg = tone === 'white' ? 'bg-zinc-100' : 'bg-emerald-400/90';
  const knobColor = checked && tone === 'white' ? 'bg-zinc-950' : 'bg-white';

  return (
    <motion.button
      type="button"
      role="switch"
      aria-checked={checked}
      disabled={disabled}
      whileTap={disabled ? undefined : { scale: 0.94 }}
      onClick={() => !disabled && onChange(!checked)}
      className={`relative inline-flex h-[22px] w-[40px] shrink-0 cursor-pointer items-center rounded-full border transition-colors duration-200 focus:outline-none ${
        checked ? `${onBg} border-white/25` : 'bg-white/[0.09] border-white/[0.11]'
      } ${disabled ? 'opacity-40 cursor-not-allowed' : ''}`}
    >
      <motion.span
        layout
        transition={{ type: 'spring', stiffness: 560, damping: 34 }}
        className={`block h-[16px] w-[16px] rounded-full shadow-sm ${knobColor}`}
        style={{ marginLeft: checked ? 20 : 2 }}
      />
    </motion.button>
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
      className={`glass-inset inline-flex items-center rounded-lg p-[3px] gap-0.5 ${
        fullWidth ? 'w-full' : ''
      } ${disabled ? 'opacity-40 pointer-events-none' : ''}`}
    >
      {options.map((opt) => {
        const active = opt.value === value;
        return (
          <button
            key={String(opt.value)}
            type="button"
            onClick={() => onChange(opt.value)}
            className={`relative flex items-center justify-center gap-1.5 rounded-md transition-colors cursor-pointer ${
              fullWidth ? 'flex-1' : ''
            } ${compact ? 'px-2 py-1 text-[11px]' : 'px-2.5 py-1 text-[11.5px]'} ${
              active ? 'text-white font-medium' : 'text-zinc-400 hover:text-zinc-200'
            }`}
          >
            {active && (
              <motion.span
                layoutId={`seg-${id}`}
                transition={{ type: 'spring', stiffness: 460, damping: 34 }}
                className="absolute inset-0 rounded-md bg-white/[0.13] border border-white/[0.14] shadow-sm"
              />
            )}
            <span className="relative z-10 flex items-center gap-1.5 whitespace-nowrap">
              {opt.icon}
              {opt.label}
            </span>
          </button>
        );
      })}
    </div>
  );
}

export function SettingRow({
  icon,
  title,
  description,
  right,
  dimmed = false,
}: {
  icon?: ReactNode;
  title: string;
  description?: string;
  right: ReactNode;
  dimmed?: boolean;
}) {
  return (
    <div
      className={`flex items-center justify-between gap-4 py-2.5 transition-opacity ${
        dimmed ? 'opacity-40 pointer-events-none' : ''
      }`}
    >
      <div className="flex items-center gap-3 min-w-0">
        {icon && (
          <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-lg bg-white/[0.05] border border-white/[0.07] text-zinc-300">
            {icon}
          </div>
        )}
        <div className="min-w-0">
          <div className="text-[13px] font-medium text-zinc-100 leading-tight">{title}</div>
          {description && (
            <div className="text-[11.2px] text-zinc-400 mt-0.5 leading-snug">{description}</div>
          )}
        </div>
      </div>
      <div className="shrink-0">{right}</div>
    </div>
  );
}

export function Divider() {
  return <div className="h-px bg-white/[0.06]" />;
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
      ? 'bg-zinc-100 text-zinc-950 hover:bg-white border border-white/40 font-semibold shadow-sm'
      : variant === 'danger'
        ? 'bg-rose-500/90 text-white hover:bg-rose-500 border border-rose-400/30 font-medium'
        : 'bg-white/[0.055] text-zinc-200 hover:bg-white/[0.1] hover:text-white border border-white/[0.085] font-medium';

  return (
    <motion.button
      type="button"
      disabled={disabled}
      whileTap={disabled ? undefined : { scale: 0.97 }}
      onClick={onClick}
      className={`inline-flex items-center justify-center gap-1.5 rounded-lg px-3 py-1.5 text-[12px] transition-colors cursor-pointer disabled:opacity-40 disabled:cursor-not-allowed ${styles} ${className}`}
    >
      {children}
    </motion.button>
  );
}
