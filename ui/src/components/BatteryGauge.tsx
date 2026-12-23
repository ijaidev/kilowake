import { motion } from 'motion/react';
import { AnimatedNumber } from './Controls';

export function BatteryGauge({
  percent,
  threshold,
  tone,
  caption,
  charging = false,
}: {
  percent: number;
  threshold: number;
  tone: 'emerald' | 'amber' | 'rose' | 'white';
  caption: string;
  charging?: boolean;
}) {
  const size = 128;
  const stroke = 7.5;
  const r = (size - stroke) / 2;
  const cx = size / 2;
  const cy = size / 2;
  const circumference = 2 * Math.PI * r;
  const clamped = Math.max(0, Math.min(100, percent));
  const offset = circumference * (1 - clamped / 100);

  const colorMap = {
    emerald: '#34D399',
    amber: '#FBBF24',
    rose: '#FB7185',
    white: '#E4E4E7',
  };
  const strokeColor = colorMap[tone];

  const rad = (-90 + threshold * 3.6) * (Math.PI / 180);
  const px = cx + r * Math.cos(rad);
  const py = cy + r * Math.sin(rad);

  return (
    <div
      className="relative flex items-center justify-center shrink-0"
      style={{ width: size, height: size }}
    >
      {/* Living breathing ambient glow behind ring */}
      <div
        className={`pointer-events-none absolute inset-3 rounded-full blur-2xl transition-colors duration-700 ${
          charging ? 'animate-ring-breathe' : 'opacity-20'
        }`}
        style={{ background: strokeColor }}
      />

      <svg width={size} height={size} viewBox={`0 0 ${size} ${size}`} className="-rotate-90">
        <circle
          cx={cx}
          cy={cy}
          r={r}
          fill="none"
          stroke="rgba(255,255,255,0.07)"
          strokeWidth={stroke}
        />
        <motion.circle
          cx={cx}
          cy={cy}
          r={r}
          fill="none"
          stroke={strokeColor}
          strokeWidth={stroke}
          strokeLinecap="round"
          strokeDasharray={circumference}
          initial={{ strokeDashoffset: circumference }}
          animate={{ strokeDashoffset: offset }}
          transition={{ type: 'spring', stiffness: 110, damping: 20 }}
        />
      </svg>

      {/* Sleep threshold pip on ring */}
      <svg
        width={size}
        height={size}
        viewBox={`0 0 ${size} ${size}`}
        className="pointer-events-none absolute inset-0"
      >
        <motion.circle
          animate={{ cx: px, cy: py }}
          transition={{ type: 'spring', stiffness: 300, damping: 28 }}
          r={3.8}
          fill="#FAFAFA"
          stroke="#090A0E"
          strokeWidth={1.8}
        />
      </svg>

      <div className="absolute inset-0 flex flex-col items-center justify-center">
        <div className="flex items-baseline">
          <AnimatedNumber
            value={Math.round(clamped)}
            className="text-[30px] font-semibold tracking-tight text-white leading-none"
          />
          <span className="text-[13px] font-medium text-zinc-400 ml-0.5">%</span>
        </div>
        <span className="mt-1.5 text-[9.5px] font-semibold uppercase tracking-[0.14em] text-zinc-400">
          {caption}
        </span>
      </div>
    </div>
  );
}
