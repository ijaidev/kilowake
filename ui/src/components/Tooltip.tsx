import {
  useCallback,
  useEffect,
  useLayoutEffect,
  useRef,
  useState,
  type ReactNode,
} from 'react';
import { createPortal } from 'react-dom';
import { AnimatePresence, motion } from 'motion/react';
import { Info } from 'lucide-react';

export interface TooltipProps {
  title?: string;
  content: ReactNode;
  placement?: 'top' | 'bottom';
  delay?: number;
  maxWidth?: number;
  className?: string;
  children: ReactNode;
}

interface Coords {
  top: number;
  left: number;
  actualPlacement: 'top' | 'bottom';
  arrowLeft: number;
}

/**
 * Portal-rendered Liquid Glass Tooltip.
 * Never clipped by overflow-hidden cards, never triggers page overflow,
 * auto-flips near viewport edges, and tracks the exact trigger center with its caret.
 */
export function Tooltip({
  title,
  content,
  placement = 'top',
  delay = 160,
  maxWidth = 264,
  className = '',
  children,
}: TooltipProps) {
  const triggerRef = useRef<HTMLSpanElement>(null);
  const tipRef = useRef<HTMLDivElement>(null);
  const timerRef = useRef<number | null>(null);
  const [open, setOpen] = useState(false);
  const [coords, setCoords] = useState<Coords | null>(null);

  const clearTimer = useCallback(() => {
    if (timerRef.current !== null) {
      window.clearTimeout(timerRef.current);
      timerRef.current = null;
    }
  }, []);

  const hide = useCallback(() => {
    clearTimer();
    setOpen(false);
  }, [clearTimer]);

  const show = useCallback(() => {
    clearTimer();
    timerRef.current = window.setTimeout(() => {
      setOpen(true);
    }, delay);
  }, [clearTimer, delay]);

  useEffect(() => () => clearTimer(), [clearTimer]);

  // Dismiss cleanly on scroll or window blur so the tooltip never floats detached
  useEffect(() => {
    if (!open) return;
    const onScroll = () => setOpen(false);
    window.addEventListener('scroll', onScroll, true);
    window.addEventListener('blur', onScroll);
    return () => {
      window.removeEventListener('scroll', onScroll, true);
      window.removeEventListener('blur', onScroll);
    };
  }, [open]);

  const updatePosition = useCallback(() => {
    const trigger = triggerRef.current;
    const tip = tipRef.current;
    if (!trigger || !tip) return;

    const tr = trigger.getBoundingClientRect();
    const tipW = tip.offsetWidth || maxWidth;
    const tipH = tip.offsetHeight || 60;
    const gap = 9;
    const pad = 12;

    const triggerCenterX = tr.left + tr.width / 2;
    let actualPlacement: 'top' | 'bottom' = placement;

    if (placement === 'top' && tr.top - tipH - gap < 48) {
      actualPlacement = 'bottom';
    } else if (placement === 'bottom' && tr.bottom + tipH + gap > window.innerHeight - pad) {
      actualPlacement = 'top';
    }

    const top =
      actualPlacement === 'top'
        ? Math.max(pad, tr.top - tipH - gap)
        : Math.min(window.innerHeight - tipH - pad, tr.bottom + gap);

    const rawLeft = triggerCenterX - tipW / 2;
    const left = Math.max(pad, Math.min(window.innerWidth - tipW - pad, rawLeft));
    const arrowLeft = Math.max(14, Math.min(tipW - 14, triggerCenterX - left));

    setCoords({ top, left, actualPlacement, arrowLeft });
  }, [placement, maxWidth]);

  useLayoutEffect(() => {
    if (!open) {
      setCoords(null);
      return;
    }
    updatePosition();
  }, [open, updatePosition, title, content]);

  const originY = coords?.actualPlacement === 'bottom' ? -5 : 5;

  return (
    <>
      <span
        ref={triggerRef}
        onMouseEnter={show}
        onMouseLeave={hide}
        onFocus={show}
        onBlur={hide}
        onPointerDown={hide}
        className={`inline-flex items-center ${className}`}
      >
        {children}
      </span>

      {typeof document !== 'undefined' &&
        createPortal(
          <AnimatePresence>
            {open && (
              <motion.div
                ref={tipRef}
                role="tooltip"
                initial={{ opacity: 0, y: originY, scale: 0.96 }}
                animate={{ opacity: coords ? 1 : 0, y: 0, scale: 1 }}
                exit={{ opacity: 0, y: originY * 0.7, scale: 0.97 }}
                transition={{ type: 'spring', stiffness: 560, damping: 34, mass: 0.65 }}
                style={{
                  position: 'fixed',
                  top: coords ? coords.top : -9999,
                  left: coords ? coords.left : -9999,
                  maxWidth,
                  zIndex: 9999,
                }}
                className="glass-tooltip pointer-events-none select-none rounded-xl px-3.5 py-2.5 text-left"
              >
                {title && (
                  <div className="mb-1 text-[11.5px] font-semibold tracking-tight text-white">
                    {title}
                  </div>
                )}
                <div className="text-[11.5px] leading-[1.48] text-zinc-300">{content}</div>

                {/* Subtle directional glass caret */}
                {coords && (
                  <span
                    style={{ left: coords.arrowLeft }}
                    className={`absolute h-2 w-2 -translate-x-1/2 rotate-45 bg-[#151720] ${
                      coords.actualPlacement === 'top'
                        ? '-bottom-[4.5px] border-r border-b border-white/[0.13]'
                        : '-top-[4.5px] border-l border-t border-white/[0.13]'
                    }`}
                  />
                )}
              </motion.div>
            )}
          </AnimatePresence>,
          document.body,
        )}
    </>
  );
}

/**
 * Ultra-subtle inline info icon that reveals a Liquid Glass Tooltip on hover
 * without adding visible explanatory copy to the minimalist UI.
 */
export function InfoTip({
  title,
  content,
  placement = 'top',
}: {
  title?: string;
  content: ReactNode;
  placement?: 'top' | 'bottom';
}) {
  return (
    <Tooltip title={title} content={content} placement={placement}>
      <span
        tabIndex={0}
        aria-label={title ?? 'Info'}
        className="inline-flex h-4 w-4 items-center justify-center rounded-full text-zinc-500/75 hover:text-zinc-200 focus:text-zinc-200 focus:outline-none transition-colors cursor-help"
      >
        <Info size={12} strokeWidth={1.8} />
      </span>
    </Tooltip>
  );
}
