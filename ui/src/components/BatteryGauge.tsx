import { motion } from 'motion/react';

export function BatteryGauge({
  percent,
  threshold,
  tone,
  caption,
}: {
  percent: number;
  threshold: number;
  tone: 'emerald' | 'amber' | 'rose' | 'white';
  caption: string;
}) {
  const size = 114;
  const stroke = 7;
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

  // Threshold pip coordinates on circumference (starting at 12 o'clock)
  const rad = (-90 + threshold * 3.6) * (Math.PI / 180);
  const px = cx + r * Math.cos(rad);
  const py = cy + r * Math.sin(rad);

  return (
    <div className="relative flex items-center justify-center shrink-0" style={{ width: size, height: size }}>
      {/* Subtle ambient glow behind active ring */}
      <div
        className="pointer-events-none absolute inset-3 rounded-full blur-xl opacity-20 transition-colors duration-500"
        style={{ background: strokeColor }}
      />
      <svg width={size} height={size} viewBox={`0 0 ${size} ${size}`} className="-rotate-90">
        <circle
          cx={cx}
          cy={cy}
          r={r}
          fill="none"
          stroke="rgba(255,255,255,0.08)"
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
          transition={{ type: 'spring', stiffness: 120, damping: 22 }}
        />
      </svg>

      {/* Threshold marker pip (in unrotated coordinate space) */}
      <svg
        width={size}
        height={size}
        viewBox={`0 0 ${size} ${size}`}
        className="pointer-events-none absolute inset-0"
      >
        <circle cx={px} cy={py} r={3.4} fill="#FAFAFA" stroke="#090A0E" strokeWidth={1.6} />
      </svg>

      <div className="absolute inset-0 flex flex-col items-center justify-center">
        <span className="tabular text-[26px] font-semibold tracking-tight text-white leading-none">
          {Math.round(clamped)}
          <span className="text-[13px] font-normal text-zinc-400 ml-0.5">%</span>
        </span>
        <span className="mt-1 text-[9.5px] font-medium uppercase tracking-[0.12em] text-zinc-400">
          {caption}
        </span>
      </div>
    </div>
  );
}
