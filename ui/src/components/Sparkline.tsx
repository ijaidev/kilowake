import { useMemo } from 'react';

export function Sparkline({
  data,
  threshold,
}: {
  data: number[];
  threshold: number;
}) {
  const { linePath, areaPath, thresholdY } = useMemo(() => {
    const w = 600;
    const h = 88;
    const padY = 8;

    const pts = data.length >= 2 ? data : [data[0] ?? 50, data[0] ?? 50];
    const minVal = Math.min(threshold, ...pts);
    const maxVal = Math.max(threshold, ...pts);
    const bot = Math.max(0, minVal - 8);
    const top = Math.min(100, Math.max(bot + 16, maxVal + 8));

    const mapY = (v: number) => h - padY - ((v - bot) / (top - bot)) * (h - padY * 2);
    const coords = pts.map((v, i) => ({
      x: (i / Math.max(1, pts.length - 1)) * w,
      y: mapY(v),
    }));

    // Smooth Catmull-Rom / quadratic midpoints bezier curve
    let d = `M ${coords[0].x.toFixed(1)} ${coords[0].y.toFixed(1)}`;
    for (let i = 1; i < coords.length; i++) {
      const prev = coords[i - 1];
      const curr = coords[i];
      const midX = (prev.x + curr.x) / 2;
      d += ` Q ${prev.x.toFixed(1)} ${prev.y.toFixed(1)} ${midX.toFixed(1)} ${((prev.y + curr.y) / 2).toFixed(1)}`;
    }
    const last = coords[coords.length - 1];
    d += ` T ${last.x.toFixed(1)} ${last.y.toFixed(1)}`;

    const area = `${d} L ${w} ${h} L 0 ${h} Z`;
    return { linePath: d, areaPath: area, thresholdY: mapY(threshold) };
  }, [data, threshold]);

  return (
    <svg viewBox="0 0 600 88" preserveAspectRatio="none" className="h-[88px] w-full overflow-visible">
      <defs>
        <linearGradient id="pg-spark-fill" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor="#FFFFFF" stopOpacity="0.18" />
          <stop offset="100%" stopColor="#FFFFFF" stopOpacity="0.0" />
        </linearGradient>
      </defs>
      <path d={areaPath} fill="url(#pg-spark-fill)" />
      <line
        x1={0}
        x2={600}
        y1={thresholdY}
        y2={thresholdY}
        stroke="#FBBF24"
        strokeOpacity="0.45"
        strokeWidth="1"
        strokeDasharray="4 4"
      />
      <path
        d={linePath}
        fill="none"
        stroke="#F4F4F5"
        strokeWidth="2"
        strokeLinecap="round"
        strokeLinejoin="round"
      />
    </svg>
  );
}
