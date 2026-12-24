import { useEffect, useState } from 'react';
import { AnimatePresence, motion } from 'motion/react';
import {
  Activity,
  History,
  LayoutGrid,
  Maximize2,
  PanelBottom,
  Sliders,
  X,
  Zap,
} from 'lucide-react';

export interface ShowcaseSlide {
  id: string;
  label: string;
  badge: string;
  headline: string;
  summary: string;
  src: string;
  width: number;
  height: number;
  isCompact?: boolean;
}

const ICONS: Record<string, typeof LayoutGrid> = {
  overview: LayoutGrid,
  automation: Zap,
  power: Sliders,
  health: Activity,
  history: History,
  tray: PanelBottom,
};

export default function InteractiveShowcase({ slides }: { slides: ShowcaseSlide[] }) {
  const [activeId, setActiveId] = useState(slides[0]?.id ?? 'overview');
  const [zoomed, setZoomed] = useState(false);

  const current = slides.find((s) => s.id === activeId) ?? slides[0];

  useEffect(() => {
    if (!zoomed) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') setZoomed(false);
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [zoomed]);

  if (!current) return null;

  return (
    <div className="w-full">
      {/* Segmented Liquid Glass Screen Switcher */}
      <div className="mb-5 flex flex-wrap items-center justify-center gap-1.5">
        <div className="glass-pill inline-flex flex-wrap items-center justify-center gap-1 rounded-2xl p-1.5">
          {slides.map((slide) => {
            const Icon = ICONS[slide.id] ?? LayoutGrid;
            const active = slide.id === current.id;
            return (
              <button
                key={slide.id}
                type="button"
                onClick={() => setActiveId(slide.id)}
                className={`relative inline-flex items-center gap-1.5 rounded-xl px-3 py-1.5 text-xs font-medium transition sm:px-3.5 sm:text-[13px] ${
                  active ? 'text-white' : 'text-zinc-400 hover:text-zinc-200'
                }`}
              >
                {active && (
                  <motion.span
                    layoutId="pg-showcase-pill"
                    transition={{ type: 'spring', stiffness: 420, damping: 32 }}
                    className="absolute inset-0 rounded-xl border border-white/15 bg-white/[0.11] shadow-[inset_0_1px_0_rgba(255,255,255,0.18)]"
                  />
                )}
                <Icon className="relative z-10 h-3.5 w-3.5" />
                <span className="relative z-10">{slide.label}</span>
              </button>
            );
          })}
        </div>
      </div>

      {/* Frameless Glass Display Stage */}
      <div className="glass-window-frame group relative mx-auto max-w-5xl overflow-hidden rounded-[22px] p-2 sm:p-2.5">
        <div className="relative overflow-hidden rounded-[15px] border border-white/[0.07] bg-[#0a0b10]">
          <AnimatePresence mode="wait">
            <motion.div
              key={current.id}
              initial={{ opacity: 0, y: 10, scale: 0.99 }}
              animate={{ opacity: 1, y: 0, scale: 1 }}
              exit={{ opacity: 0, y: -8, scale: 0.995 }}
              transition={{ duration: 0.24, ease: [0.22, 1, 0.36, 1] }}
              className={
                current.isCompact
                  ? 'flex min-h-[340px] items-center justify-center bg-[radial-gradient(60%_70%_at_50%_40%,rgba(52,211,153,0.08),transparent_70%),#0a0b10] px-6 py-10 sm:min-h-[540px]'
                  : 'relative'
              }
            >
              <img
                src={current.src}
                alt={`PowerGuard ${current.label} interface screenshot`}
                width={current.width}
                height={current.height}
                onClick={() => setZoomed(true)}
                className={
                  current.isCompact
                    ? 'max-h-[430px] w-auto cursor-zoom-in rounded-xl shadow-[0_28px_70px_-14px_rgba(0,0,0,0.92)] transition duration-300 group-hover:scale-[1.01]'
                    : 'block w-full cursor-zoom-in select-none'
                }
              />
            </motion.div>
          </AnimatePresence>

          <button
            type="button"
            onClick={() => setZoomed(true)}
            className="absolute right-3.5 bottom-3.5 inline-flex items-center gap-1.5 rounded-xl border border-white/15 bg-black/70 px-3 py-1.5 text-xs font-medium text-zinc-200 opacity-0 backdrop-blur-md transition group-hover:opacity-100 hover:bg-black/85 hover:text-white"
          >
            <Maximize2 className="h-3.5 w-3.5" />
            Inspect 2× Retina
          </button>
        </div>

        {/* Bottom Caption Strip */}
        <div className="flex flex-col items-start justify-between gap-2 px-3 pt-3 pb-1.5 sm:flex-row sm:items-center">
          <div className="flex flex-wrap items-center gap-2.5">
            <span className="rounded-full border border-emerald-400/25 bg-emerald-400/10 px-2.5 py-0.5 font-mono text-[11px] font-medium text-emerald-300">
              {current.badge}
            </span>
            <span className="text-sm font-medium text-white">{current.headline}</span>
          </div>
          <p className="text-xs text-zinc-400">{current.summary}</p>
        </div>
      </div>

      {/* Lightbox Modal */}
      <AnimatePresence>
        {zoomed && (
          <motion.div
            initial={{ opacity: 0 }}
            animate={{ opacity: 1 }}
            exit={{ opacity: 0 }}
            className="fixed inset-0 z-50 flex items-center justify-center bg-black/88 p-4 backdrop-blur-lg sm:p-8"
            onClick={() => setZoomed(false)}
          >
            <button
              type="button"
              onClick={() => setZoomed(false)}
              className="fixed top-5 right-5 inline-flex h-10 w-10 items-center justify-center rounded-full border border-white/15 bg-white/10 text-white transition hover:bg-white/20"
              aria-label="Close zoomed preview"
            >
              <X className="h-5 w-5" />
            </button>
            <motion.img
              initial={{ scale: 0.96, opacity: 0 }}
              animate={{ scale: 1, opacity: 1 }}
              exit={{ scale: 0.97, opacity: 0 }}
              transition={{ duration: 0.2 }}
              src={current.src}
              alt={`PowerGuard ${current.label} full-resolution preview`}
              className="max-h-[90vh] max-w-[94vw] rounded-2xl border border-white/15 shadow-[0_32px_100px_rgba(0,0,0,0.95)]"
              onClick={(e) => e.stopPropagation()}
            />
          </motion.div>
        )}
      </AnimatePresence>
    </div>
  );
}
