import { motion } from 'motion/react';
import {
  Activity,
  History,
  LayoutGrid,
  ShieldCheck,
  SlidersHorizontal,
  Zap,
} from 'lucide-react';
import type { BackdropStyle, PageId } from '../types';
import { BrandLogo } from './BrandLogo';
import { SegmentedControl } from './Controls';

const NAV_ITEMS: { id: PageId; label: string; icon: typeof LayoutGrid }[] = [
  { id: 'overview', label: 'Overview', icon: LayoutGrid },
  { id: 'automation', label: 'Automation', icon: Zap },
  { id: 'power', label: 'Power Controls', icon: SlidersHorizontal },
  { id: 'health', label: 'Battery & Health', icon: ShieldCheck },
  { id: 'history', label: 'History', icon: History },
];

export function Sidebar({
  activePage,
  onNavigate,
  statusText,
  statusTone,
  backdrop,
  onBackdropChange,
  daemonRamMb,
}: {
  activePage: PageId;
  onNavigate: (page: PageId) => void;
  statusText: string;
  statusTone: 'green' | 'cyan' | 'amber' | 'rose' | 'neutral';
  backdrop: BackdropStyle;
  onBackdropChange: (style: BackdropStyle) => void;
  daemonRamMb: number;
}) {
  const dotColor =
    statusTone === 'green'
      ? 'bg-emerald-400'
      : statusTone === 'amber'
        ? 'bg-amber-400'
        : statusTone === 'rose'
          ? 'bg-rose-400'
          : statusTone === 'cyan'
            ? 'bg-zinc-200'
            : 'bg-zinc-500';

  return (
    <aside className="glass-sidebar flex w-[224px] shrink-0 flex-col justify-between p-4">
      <div>
        {/* Brand */}
        <div
          className="flex items-center gap-3 px-2 pt-1.5 pb-7 cursor-default"
          onMouseDown={(e) => {
            if (e.button === 0) window.chrome?.webview?.postMessage({ type: 'drag' });
          }}
        >
          <BrandLogo size={30} />
          <span className="text-[15.5px] font-semibold tracking-tight text-white">PowerGuard</span>
        </div>

        {/* Navigation Rail */}
        <nav className="flex flex-col gap-1">
          {NAV_ITEMS.map((item) => {
            const Icon = item.icon;
            const active = activePage === item.id;
            return (
              <motion.button
                key={item.id}
                type="button"
                whileTap={{ scale: 0.98 }}
                onClick={() => onNavigate(item.id)}
                className={`relative flex items-center gap-3 rounded-[10px] px-3 py-2.5 text-[13px] transition-colors cursor-pointer ${
                  active ? 'text-white font-medium' : 'text-zinc-400 hover:text-zinc-200'
                }`}
              >
                {active && (
                  <motion.span
                    layoutId="sidebar-active"
                    transition={{ type: 'spring', stiffness: 480, damping: 34 }}
                    className="absolute inset-0 rounded-[10px] bg-white/[0.085] border border-white/[0.1] shadow-sm"
                  />
                )}
                <Icon size={15.5} strokeWidth={1.65} className="relative z-10 shrink-0" />
                <span className="relative z-10">{item.label}</span>
              </motion.button>
            );
          })}
        </nav>
      </div>

      {/* Bottom Compact Status & Material Picker */}
      <div className="flex flex-col gap-3">
        <div className="glass-inset rounded-xl px-3 py-2.5">
          <div className="flex items-center gap-2">
            <span className="relative flex h-2 w-2 shrink-0">
              <span
                className={`absolute inline-flex h-full w-full animate-ping rounded-full opacity-45 ${dotColor}`}
              />
              <span className={`relative inline-flex h-2 w-2 rounded-full ${dotColor}`} />
            </span>
            <span className="truncate text-[12px] font-medium text-zinc-200">{statusText}</span>
          </div>
          <div className="mt-1.5 flex items-center gap-1.5 text-[10.5px] text-zinc-500 tabular">
            <Activity size={11} strokeWidth={1.7} />
            <span>{daemonRamMb.toFixed(1)} MB · 0% idle</span>
          </div>
        </div>

        <SegmentedControl
          id="backdrop"
          compact
          fullWidth
          value={backdrop}
          onChange={onBackdropChange}
          options={[
            { value: 'Acrylic', label: 'Glass' },
            { value: 'Mica', label: 'Mica' },
            { value: 'Solid', label: 'Solid' },
          ]}
        />
      </div>
    </aside>
  );
}
