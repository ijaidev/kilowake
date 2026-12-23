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
    <aside className="glass-sidebar flex w-[212px] shrink-0 flex-col justify-between p-3.5">
      <div>
        {/* Brand */}
        <div
          className="flex items-center gap-2.5 px-1.5 pt-1 pb-5 cursor-default"
          onMouseDown={(e) => {
            if (e.button === 0) window.chrome?.webview?.postMessage({ type: 'drag' });
          }}
        >
          <BrandLogo size={30} />
          <div className="leading-tight">
            <div className="flex items-center gap-1.5">
              <span className="text-[14.5px] font-semibold tracking-tight text-white">PowerGuard</span>
            </div>
            <div className="text-[10.5px] text-zinc-500">Power Command</div>
          </div>
        </div>

        {/* Navigation Rail */}
        <nav className="flex flex-col gap-0.5">
          {NAV_ITEMS.map((item) => {
            const Icon = item.icon;
            const active = activePage === item.id;
            return (
              <button
                key={item.id}
                type="button"
                onClick={() => onNavigate(item.id)}
                className={`relative flex items-center gap-2.5 rounded-lg px-2.5 py-2 text-[12.5px] transition-colors cursor-pointer ${
                  active ? 'text-white font-medium' : 'text-zinc-400 hover:text-zinc-200'
                }`}
              >
                {active && (
                  <motion.span
                    layoutId="sidebar-active"
                    transition={{ type: 'spring', stiffness: 460, damping: 34 }}
                    className="absolute inset-0 rounded-lg bg-white/[0.085] border border-white/[0.1] shadow-sm"
                  />
                )}
                <Icon size={15} strokeWidth={1.7} className="relative z-10 shrink-0" />
                <span className="relative z-10">{item.label}</span>
              </button>
            );
          })}
        </nav>
      </div>

      {/* Bottom Status + Glass Theme Switcher */}
      <div className="flex flex-col gap-2.5">
        <div className="glass-inset rounded-lg px-2.5 py-2">
          <div className="flex items-center gap-2">
            <span className="relative flex h-2 w-2 shrink-0">
              <span
                className={`absolute inline-flex h-full w-full animate-ping rounded-full opacity-50 ${dotColor}`}
              />
              <span className={`relative inline-flex h-2 w-2 rounded-full ${dotColor}`} />
            </span>
            <span className="truncate text-[11.5px] font-medium text-zinc-200">{statusText}</span>
          </div>
          <div className="mt-1 flex items-center gap-1.5 text-[10px] text-zinc-500 tabular">
            <Activity size={10} strokeWidth={1.8} />
            <span>Daemon {daemonRamMb.toFixed(1)} MB · 0% idle</span>
          </div>
        </div>

        <div>
          <div className="mb-1.5 px-0.5 text-[9.5px] font-medium uppercase tracking-[0.12em] text-zinc-500">
            Material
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
      </div>
    </aside>
  );
}
