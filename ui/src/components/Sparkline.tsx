import { useMemo, useRef, useState } from 'react';
import { motion } from 'motion/react';

export function Sparkline({
  data,
  threshold,
}: {
  data: number[];
  threshold: number;
}) {
  const wrapRef = useRef<HTMLDivElement>(null);
  const [hoverIdx, setHoverIdx] = useState<number | null>(null);

  const { linePath, areaPath, thresholdY, coords, pts } = useMemo(() => {
    const w = 640;
    const h = 104;
    const padY = 10;

    const raw = data.length >= 2 ? data : [data[0] ?? 50, data[0] ?? 50];
    const minVal = Math.min(threshold, ...raw);
    const maxVal = Math.max(threshold, ...raw);
    const bot = Math.max(0, minVal - 8);
    const top = Math.min(100, Math.max(bot + 16, maxVal + 8));

    const mapY = (v: number) => h - padY - ((v - bot) / (top - bot)) * (h - padY * 2);
    const mapped = raw.map((v, i) => ({
      x: (i / Math.max(1, raw.length - 1)) * w,
      y: mapY(v),
      val: v,
    }));

    let d = `M ${mapped[0].x.toFixed(1)} ${mapped[0].y.toFixed(1)}`;
    for (let i = 1; i < mapped.length; i++) {
      const prev = mapped[i - 1];
      const curr = mapped[i];
      const midX = (prev.x + curr.x) / 2;
      d += ` Q ${prev.x.toFixed(1)} ${prev.y.toFixed(1)} ${midX.toFixed(1)} ${((prev.y + curr.y) / 2).toFixed(1)}`;
    }
    const last = mapped[mapped.length - 1];
    d += ` T ${last.x.toFixed(1)} ${last.y.toFixed(1)}`;

    return {
      linePath: d,
      areaPath: `${d} L ${w} ${h} L 0 ${h} Z`,
      thresholdY: mapY(threshold),
      coords: mapped,
      pts: raw,
    };
  }, [data, threshold]);

  const activePt = hoverIdx !== null && coords[hoverIdx] ? coords[hoverIdx] : null;

  return (
    <div
      ref={wrapRef}
      onMouseMove={(e) => {
        const el = wrapRef.current;
        if (!el) return;
        const r = el.getBoundingClientRect();
        const ratio = Math.max(0, Math.min(1, (e.clientX - r.left) / r.width));
        setHoverIdx(Math.round(ratio * (pts.length - 1)));
      }}
      onMouseLeave={() => setHoverIdx(null)}
      className="relative h-[104px] w-full cursor-crosshair"
    >
      <svg viewBox="0 0 640 104" preserveAspectRatio="none" className="h-full w-full overflow-visible">
        <defs>
          <linearGradient id="pg-spark-fill-v5" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor="#FFFFFF" stopOpacity="0.16" />
            <stop offset="100%" stopColor="#FFFFFF" stopOpacity="0.0" />
          </linearGradient>
        </defs>
        <path d={areaPath} fill="url(#pg-spark-fill-v5)" />
        <line
          x1={0}
          x2={640}
          y1={thresholdY}
          y2={thresholdY}
          stroke="#FBBF24"
          strokeOpacity="0.4"
          strokeWidth="1"
          strokeDasharray="4 4"
        />
        <motion.path
          d={linePath}
          fill="none"
          stroke="#FAFAFA"
          strokeWidth="2"
          strokeLinecap="round"
          strokeLinejoin="round"
          initial={{ pathLength: 0.4, opacity: 0.5 }}
          animate={{ pathLength: 1, opacity: 1 }}
          transition={{ duration: 0.45, ease: [0.22, 1, 0.36, 1] }}
        />
        {activePt && (
          <>
            <line
              x1={activePt.x}
              x2={activePt.x}
              y1={4}
              y2={100}
              stroke="rgba(255,255,255,0.2)"
              strokeWidth="1"
            />
            <circle
              cx={activePt.x}
              cy={activePt.y}
              r={4.5}
              fill="#FFFFFF"
              stroke="#090A0E"
              strokeWidth="2"
            />
          </>
        )}
      </svg>

      {activePt && (
        <div
          className="pointer-events-none absolute top-1 -translate-x-1/2 rounded-md bg-zinc-900/95 border border-white/15 px-2 py-0.5 text-[11px] font-semibold text-white tabular shadow-lg"
          style={{ left: `${Math.max(8, Math.min(92, (activePt.x / 640) * 100))}%` }}
        >
          {activePt.val.toFixed(1)}%
        </div>
      )}
    </div>
  );
}
