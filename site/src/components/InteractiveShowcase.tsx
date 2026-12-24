import { useEffect, useState } from 'react';
import { AnimatePresence, motion } from 'motion/react';
import { Maximize2, X } from 'lucide-react';

export interface ShowcaseSlide {
  id: string;
  label: string;
  caption: string;
  src: string;
  width: number;
  height: number;
  isCompact?: boolean;
}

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
    <div className="mx-auto w-full max-w-5xl">
      {/* Frameless Milled-Glass Window Stage */}
      <div className="glass-stage group relative overflow-hidden rounded-[26px] p-2 sm:p-3">
        <div className="relative overflow-hidden rounded-[18px] border border-white/[0.065] bg-[#0a0b10]">
          <AnimatePresence mode="wait">
            <motion.div
              key={current.id}
              initial={{ opacity: 0, scale: 0.992 }}
              animate={{ opacity: 1, scale: 1 }}
              exit={{ opacity: 0, scale: 0.996 }}
              transition={{ duration: 0.24, ease: [0.22, 1, 0.36, 1] }}
              className={
                current.isCompact
                  ? 'flex min-h-[340px] items-center justify-center bg-[radial-gradient(55%_65%_at_50%_45%,rgba(52,211,153,0.08),transparent_72%),#0a0b10] px-6 py-12 sm:min-h-[560px]'
                  : 'relative'
              }
            >
              <img
                src={current.src}
                alt={`KiloWake ${current.label} interface`}
                width={current.width}
                height={current.height}
                onClick={() => setZoomed(true)}
                className={
                  current.isCompact
                    ? 'max-h-[430px] w-auto cursor-zoom-in rounded-xl shadow-[0_32px_80px_-16px_rgba(0,0,0,0.92)] transition duration-300 group-hover:scale-[1.01]'
                    : 'block w-full cursor-zoom-in select-none'
                }
              />
            </motion.div>
          </AnimatePresence>

          <button
            type="button"
            onClick={() => setZoomed(true)}
            className="absolute right-4 bottom-4 inline-flex items-center gap-1.5 rounded-full border border-white/15 bg-black/65 px-3.5 py-1.5 text-xs font-medium text-zinc-200 opacity-0 backdrop-blur-md transition group-hover:opacity-100 hover:bg-black/85 hover:text-white"
          >
            <Maximize2 className="h-3.5 w-3.5" />
            Zoom
          </button>
        </div>
      </div>

      {/* Minimal Floating Pill Dock Underneath */}
      <div className="mt-7 flex flex-col items-center gap-4">
        <div className="glass-pill inline-flex flex-wrap items-center justify-center gap-1 rounded-full p-1.5">
          {slides.map((slide) => {
            const active = slide.id === current.id;
            return (
              <button
                key={slide.id}
                type="button"
                onClick={() => setActiveId(slide.id)}
                className={`relative rounded-full px-4 py-1.5 text-xs font-medium transition sm:text-[13px] ${
                  active ? 'text-white' : 'text-zinc-400 hover:text-zinc-200'
                }`}
              >
                {active && (
                  <motion.span
                    layoutId="kw-dock-pill"
                    transition={{ type: 'spring', stiffness: 420, damping: 34 }}
                    className="absolute inset-0 rounded-full border border-white/14 bg-white/[0.11] shadow-[inset_0_1px_0_rgba(255,255,255,0.16)]"
                  />
                )}
                <span className="relative z-10">{slide.label}</span>
              </button>
            );
          })}
        </div>

        <p className="text-center text-sm text-zinc-500">{current.caption}</p>
      </div>

      {/* Fullscreen Retina Lightbox */}
      <AnimatePresence>
        {zoomed && (
          <motion.div
            initial={{ opacity: 0 }}
            animate={{ opacity: 1 }}
            exit={{ opacity: 0 }}
            className="fixed inset-0 z-50 flex items-center justify-center bg-black/90 p-6 backdrop-blur-xl"
            onClick={() => setZoomed(false)}
          >
            <button
              type="button"
              onClick={() => setZoomed(false)}
              className="fixed top-6 right-6 inline-flex h-10 w-10 items-center justify-center rounded-full border border-white/15 bg-white/10 text-white transition hover:bg-white/20"
              aria-label="Close preview"
            >
              <X className="h-5 w-5" />
            </button>
            <motion.img
              initial={{ scale: 0.96, opacity: 0 }}
              animate={{ scale: 1, opacity: 1 }}
              exit={{ scale: 0.97, opacity: 0 }}
              transition={{ duration: 0.2 }}
              src={current.src}
              alt={`KiloWake ${current.label} full-resolution preview`}
              className="max-h-[88vh] max-w-[92vw] rounded-2xl border border-white/12 shadow-[0_32px_100px_rgba(0,0,0,0.95)]"
              onClick={(e) => e.stopPropagation()}
            />
          </motion.div>
        )}
      </AnimatePresence>
    </div>
  );
}
