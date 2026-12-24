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

  const currentIdx = Math.max(0, slides.findIndex((s) => s.id === activeId));
  const current = slides[currentIdx] ?? slides[0];

  useEffect(() => {
    if (!zoomed) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') setZoomed(false);
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [zoomed]);

  const handleDockKeyDown = (e: React.KeyboardEvent) => {
    if (e.key === 'ArrowRight') {
      e.preventDefault();
      setActiveId(slides[(currentIdx + 1) % slides.length].id);
    } else if (e.key === 'ArrowLeft') {
      e.preventDefault();
      setActiveId(slides[(currentIdx - 1 + slides.length) % slides.length].id);
    }
  };

  if (!current) return null;

  return (
    <div className="mx-auto w-full max-w-5xl">
      {/* Frameless Milled-Glass Window Stage */}
      <div className="glass-stage group relative overflow-hidden rounded-[26px] p-2 sm:p-2.5">
        <div
          className={`relative overflow-hidden rounded-[18px] border border-white/[0.065] transition-colors duration-300 ${
            current.isCompact ? 'bg-[#0a0c11]' : 'bg-[#0a0b10]'
          }`}
        >
          <AnimatePresence mode="wait" initial={false}>
            <motion.div
              key={current.id}
              initial={{ opacity: 0, y: 6, scale: 0.992 }}
              animate={{ opacity: 1, y: 0, scale: 1 }}
              exit={{ opacity: 0, y: -4, scale: 0.996 }}
              transition={{ duration: 0.24, ease: [0.22, 1, 0.36, 1] }}
              className={
                current.isCompact
                  ? 'flex min-h-[360px] items-center justify-center bg-[#0a0c11] px-6 py-12 sm:min-h-[580px]'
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
                    ? 'max-h-[430px] w-auto cursor-zoom-in select-none transition duration-300 group-hover:scale-[1.015]'
                    : 'block w-full cursor-zoom-in select-none'
                }
              />
            </motion.div>
          </AnimatePresence>

          <button
            type="button"
            onClick={() => setZoomed(true)}
            className="absolute right-4 bottom-4 inline-flex items-center gap-1.5 rounded-full border border-white/15 bg-black/70 px-3.5 py-1.5 text-xs font-medium text-zinc-200 opacity-0 backdrop-blur-md transition duration-200 group-hover:opacity-100 hover:scale-[1.03] hover:border-white/25 hover:bg-black/85 hover:text-white active:scale-[0.98]"
          >
            <Maximize2 className="h-3.5 w-3.5" />
            Inspect
          </button>
        </div>
      </div>

      {/* Minimal Floating Pill Dock Underneath */}
      <div className="mt-7 flex flex-col items-center gap-4">
        <div
          role="tablist"
          aria-label="KiloWake interface views"
          onKeyDown={handleDockKeyDown}
          className="glass-pill inline-flex flex-wrap items-center justify-center gap-1 rounded-full p-1.5"
        >
          {slides.map((slide) => {
            const active = slide.id === current.id;
            return (
              <button
                key={slide.id}
                role="tab"
                aria-selected={active}
                type="button"
                onClick={() => setActiveId(slide.id)}
                className={`relative cursor-pointer rounded-full px-4 py-1.5 text-xs font-medium transition sm:text-[13px] ${
                  active ? 'text-white' : 'text-zinc-400 hover:text-zinc-200'
                }`}
              >
                {active && (
                  <motion.span
                    layoutId="kw-dock-pill"
                    transition={{ type: 'spring', stiffness: 440, damping: 34 }}
                    className="absolute inset-0 rounded-full border border-white/14 bg-white/[0.11] shadow-[inset_0_1px_0_rgba(255,255,255,0.18)]"
                  />
                )}
                <span className="relative z-10">{slide.label}</span>
              </button>
            );
          })}
        </div>

        <div className="min-h-[22px]">
          <AnimatePresence mode="wait" initial={false}>
            <motion.p
              key={current.id}
              initial={{ opacity: 0, y: 4 }}
              animate={{ opacity: 1, y: 0 }}
              exit={{ opacity: 0, y: -4 }}
              transition={{ duration: 0.18 }}
              className="text-center text-sm text-zinc-500"
            >
              {current.caption}
            </motion.p>
          </AnimatePresence>
        </div>
      </div>

      {/* Fullscreen Retina Lightbox */}
      <AnimatePresence>
        {zoomed && (
          <motion.div
            initial={{ opacity: 0 }}
            animate={{ opacity: 1 }}
            exit={{ opacity: 0 }}
            transition={{ duration: 0.2 }}
            className="fixed inset-0 z-50 flex items-center justify-center bg-black/90 p-6 backdrop-blur-xl"
            onClick={() => setZoomed(false)}
          >
            <button
              type="button"
              onClick={() => setZoomed(false)}
              className="fixed top-6 right-6 inline-flex h-10 w-10 cursor-pointer items-center justify-center rounded-full border border-white/15 bg-white/10 text-white transition hover:bg-white/20"
              aria-label="Close preview"
            >
              <X className="h-5 w-5" />
            </button>
            <motion.img
              initial={{ scale: 0.95, opacity: 0 }}
              animate={{ scale: 1, opacity: 1 }}
              exit={{ scale: 0.97, opacity: 0 }}
              transition={{ duration: 0.22, ease: [0.22, 1, 0.36, 1] }}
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
