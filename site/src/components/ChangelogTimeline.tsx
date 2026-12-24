import { useMemo, useState } from 'react';
import { AnimatePresence, motion } from 'motion/react';
import {
  ArrowUpRight,
  Check,
  Download,
  Hash,
  Package,
  Plus,
  RefreshCw,
  Sparkles,
  Wrench,
} from 'lucide-react';
import type { ChangelogRelease } from '../lib/site';

interface Props {
  releases: ChangelogRelease[];
  releasesUrl: string;
}

/**
 * Safe inline markdown renderer for bold (**text**) and inline code (`code`) — zero innerHTML.
 */
function InlineRichText({ text }: { text: string }) {
  const parts = text.split(/(\*\*[^*]+\*\*|`[^`]+`)/g);
  return (
    <>
      {parts.map((part, i) => {
        if (part.startsWith('**') && part.endsWith('**')) {
          return (
            <strong key={i} className="font-medium text-zinc-100">
              {part.slice(2, -2)}
            </strong>
          );
        }
        if (part.startsWith('`') && part.endsWith('`')) {
          return (
            <code
              key={i}
              className="rounded-md border border-white/[0.08] bg-white/[0.05] px-1.5 py-0.5 font-mono text-[11.5px] text-zinc-200"
            >
              {part.slice(1, -1)}
            </code>
          );
        }
        return <span key={i}>{part}</span>;
      })}
    </>
  );
}

function CategoryBadge({ category }: { category: string }) {
  const key = category.toLowerCase();
  if (key === 'added') {
    return (
      <span className="inline-flex items-center gap-1.5 rounded-full border border-emerald-400/25 bg-emerald-400/[0.09] px-2.5 py-0.5 font-mono text-[10.5px] font-medium text-emerald-300">
        <Plus className="h-3 w-3" />
        Added
      </span>
    );
  }
  if (key === 'changed') {
    return (
      <span className="inline-flex items-center gap-1.5 rounded-full border border-sky-400/25 bg-sky-400/[0.09] px-2.5 py-0.5 font-mono text-[10.5px] font-medium text-sky-300">
        <RefreshCw className="h-3 w-3" />
        Changed
      </span>
    );
  }
  if (key === 'fixed') {
    return (
      <span className="inline-flex items-center gap-1.5 rounded-full border border-amber-400/25 bg-amber-400/[0.09] px-2.5 py-0.5 font-mono text-[10.5px] font-medium text-amber-300">
        <Wrench className="h-3 w-3" />
        Fixed
      </span>
    );
  }
  return (
    <span className="inline-flex items-center gap-1.5 rounded-full border border-white/15 bg-white/[0.05] px-2.5 py-0.5 font-mono text-[10.5px] font-medium text-zinc-300">
      <Sparkles className="h-3 w-3" />
      {category}
    </span>
  );
}

export default function ChangelogTimeline({ releases, releasesUrl }: Props) {
  const [activeFilter, setActiveFilter] = useState<string>('All');
  const [copiedSlug, setCopiedSlug] = useState<string | null>(null);

  const categories = useMemo(() => {
    const counts: Record<string, number> = { All: 0 };
    for (const rel of releases) {
      for (const e of rel.entries) {
        counts.All += 1;
        counts[e.category] = (counts[e.category] || 0) + 1;
      }
    }
    const order = ['All', 'Added', 'Changed', 'Fixed', 'Removed'];
    const present = Object.keys(counts).filter((k) => counts[k] > 0);
    present.sort((a, b) => {
      const ia = order.indexOf(a);
      const ib = order.indexOf(b);
      return (ia === -1 ? 99 : ia) - (ib === -1 ? 99 : ib);
    });
    return present.map((name) => ({ name, count: counts[name] }));
  }, [releases]);

  const filteredReleases = useMemo(() => {
    return releases
      .map((rel) => ({
        ...rel,
        entries:
          activeFilter === 'All'
            ? rel.entries
            : rel.entries.filter((e) => e.category === activeFilter),
      }))
      .filter((rel) => rel.entries.length > 0);
  }, [releases, activeFilter]);

  const copyAnchor = async (slug: string) => {
    const url = `${window.location.origin}${window.location.pathname}#${slug}`;
    try {
      await navigator.clipboard.writeText(url);
      setCopiedSlug(slug);
      setTimeout(() => setCopiedSlug(null), 1500);
    } catch {
      window.location.hash = slug;
    }
  };

  return (
    <div>
      {/* Sticky-Friendly Filter Bar & Quick Jump Strip */}
      <div className="mb-14 flex flex-col items-start justify-between gap-4 border-b border-white/[0.07] pb-7 sm:flex-row sm:items-center">
        <div
          role="tablist"
          aria-label="Filter changelog entries"
          className="glass-pill inline-flex flex-wrap items-center gap-1 rounded-full p-1.5"
        >
          {categories.map((cat) => {
            const active = activeFilter === cat.name;
            return (
              <button
                key={cat.name}
                role="tab"
                aria-selected={active}
                type="button"
                onClick={() => setActiveFilter(cat.name)}
                className={`relative inline-flex cursor-pointer items-center gap-2 rounded-full px-3.5 py-1.5 text-xs font-medium transition ${
                  active ? 'text-white' : 'text-zinc-400 hover:text-zinc-200'
                }`}
              >
                {active && (
                  <motion.span
                    layoutId="changelog-filter-pill"
                    transition={{ type: 'spring', stiffness: 460, damping: 35 }}
                    className="absolute inset-0 rounded-full border border-white/14 bg-white/[0.11] shadow-[inset_0_1px_0_rgba(255,255,255,0.16)]"
                  />
                )}
                <span className="relative z-10">{cat.name}</span>
                <span
                  className={`relative z-10 font-mono text-[10.5px] ${
                    active ? 'text-zinc-300' : 'text-zinc-500'
                  }`}
                >
                  {cat.count}
                </span>
              </button>
            );
          })}
        </div>

        {/* Version Quick Jump Pills */}
        <div className="flex flex-wrap items-center gap-2">
          {releases.map((rel) => (
            <a
              key={rel.slug}
              href={`#${rel.slug}`}
              className="inline-flex items-center gap-1.5 rounded-full border border-white/[0.08] bg-white/[0.025] px-3 py-1 font-mono text-[11px] text-zinc-400 transition hover:border-white/20 hover:text-white"
            >
              <span
                className={`h-1.5 w-1.5 rounded-full ${
                  rel.isUnreleased ? 'bg-amber-400' : 'bg-emerald-400'
                }`}
              />
              {rel.isUnreleased ? 'Next' : `v${rel.version}`}
            </a>
          ))}
        </div>
      </div>

      {/* Editorial 2-Column Sticky Timeline */}
      <div className="relative space-y-20 sm:space-y-24">
        {/* Continuous delicate rail on desktop */}
        <div
          className="pointer-events-none absolute top-3 bottom-0 left-[236px] hidden w-px bg-gradient-to-b from-white/15 via-white/[0.07] to-transparent lg:block"
          aria-hidden="true"
        />

        <AnimatePresence mode="popLayout" initial={false}>
          {filteredReleases.map((rel, relIdx) => {
            const isLatestReleased =
              !rel.isUnreleased &&
              releases.find((r) => !r.isUnreleased)?.version === rel.version;
            const setupUrl = `${releasesUrl}/download/v${rel.version}/KiloWake-Setup-v${rel.version}.exe`;
            const portableUrl = `${releasesUrl}/download/v${rel.version}/KiloWake-Portable-v${rel.version}.zip`;

            return (
              <motion.section
                key={rel.slug}
                id={rel.slug}
                layout
                initial={{ opacity: 0, y: 12 }}
                animate={{ opacity: 1, y: 0 }}
                exit={{ opacity: 0, y: -8 }}
                transition={{ duration: 0.25, delay: relIdx * 0.04 }}
                className="relative grid scroll-mt-28 grid-cols-1 gap-8 lg:grid-cols-[212px_minmax(0,1fr)] lg:gap-14"
              >
                {/* Left Sticky Version Rail */}
                <div className="lg:sticky lg:top-28 lg:self-start lg:pr-4">
                  {/* Glowing Timeline Node Dot on Desktop Rail */}
                  <span
                    className={`pointer-events-none absolute top-2.5 left-[231.5px] hidden h-2.5 w-2.5 rounded-full ring-4 ring-[#07080b] lg:block ${
                      rel.isUnreleased
                        ? 'bg-amber-400 shadow-[0_0_12px_rgba(251,191,36,0.75)]'
                        : isLatestReleased
                          ? 'bg-emerald-400 shadow-[0_0_12px_rgba(52,211,153,0.8)]'
                          : 'bg-zinc-500'
                    }`}
                    aria-hidden="true"
                  />

                  <div className="flex items-center gap-2.5">
                    <button
                      type="button"
                      onClick={() => copyAnchor(rel.slug)}
                      title="Copy link to this release"
                      className="group inline-flex cursor-pointer items-center gap-1.5 text-left focus:outline-none"
                    >
                      <h2 className="text-2xl font-semibold tracking-[-0.03em] text-zinc-100 transition group-hover:text-white sm:text-[28px]">
                        {rel.isUnreleased ? 'Next' : `v${rel.version}`}
                      </h2>
                      <span className="text-zinc-600 transition group-hover:text-zinc-300">
                        {copiedSlug === rel.slug ? (
                          <Check className="h-3.5 w-3.5 text-emerald-400" />
                        ) : (
                          <Hash className="h-3.5 w-3.5" />
                        )}
                      </span>
                    </button>
                  </div>

                  <div className="mt-2.5 flex flex-wrap items-center gap-2">
                    <span
                      className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 font-mono text-[10.5px] font-medium ${
                        rel.isUnreleased
                          ? 'border-amber-400/25 bg-amber-400/[0.08] text-amber-300'
                          : 'border-emerald-400/25 bg-emerald-400/[0.08] text-emerald-300'
                      }`}
                    >
                      {rel.isUnreleased ? 'In Progress' : isLatestReleased ? 'Latest' : 'Released'}
                    </span>
                    <span className="font-mono text-xs text-zinc-500">
                      {rel.formattedDate || 'main branch'}
                    </span>
                  </div>

                  {/* Summary Count */}
                  <p className="mt-4 text-xs text-zinc-500">
                    {Object.entries(rel.counts)
                      .map(([k, v]) => `${v} ${k.toLowerCase()}`)
                      .join(' · ')}
                  </p>

                  {/* Direct Downloads on Released Nodes */}
                  {!rel.isUnreleased && (
                    <div className="mt-5 flex flex-wrap gap-2 lg:flex-col">
                      <a
                        href={setupUrl}
                        className="inline-flex items-center justify-center gap-2 rounded-full bg-zinc-100 px-4 py-2 text-xs font-semibold text-zinc-950 transition hover:bg-white active:scale-[0.98]"
                      >
                        <Download className="h-3.5 w-3.5" />
                        Download Setup
                      </a>
                      <div className="flex items-center gap-2">
                        <a
                          href={portableUrl}
                          className="glass-pill inline-flex flex-1 items-center justify-center gap-1.5 rounded-full px-3 py-1.5 text-[11.5px] font-medium text-zinc-300 transition hover:border-white/20 hover:text-white"
                        >
                          <Package className="h-3 w-3" />
                          Portable
                        </a>
                        <a
                          href={`${releasesUrl}/tag/v${rel.version}`}
                          target="_blank"
                          rel="noreferrer"
                          className="glass-pill inline-flex items-center justify-center gap-1 rounded-full px-3 py-1.5 text-[11.5px] font-medium text-zinc-400 transition hover:border-white/20 hover:text-white"
                          title="View on GitHub Releases"
                        >
                          GitHub
                          <ArrowUpRight className="h-3 w-3" />
                        </a>
                      </div>
                    </div>
                  )}
                </div>

                {/* Right: Structured Editorial Feature Cards */}
                <div className="space-y-4">
                  {rel.entries.map((entry, idx) => (
                    <article
                      key={`${rel.slug}-${idx}`}
                      className="glass-surface group rounded-[22px] p-6 transition duration-200 hover:border-white/[0.14] sm:p-7"
                    >
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <CategoryBadge category={entry.category} />
                      </div>

                      {entry.title && (
                        <h3 className="mt-4 text-[16px] font-semibold tracking-[-0.015em] text-zinc-100">
                          <InlineRichText text={entry.title} />
                        </h3>
                      )}

                      {entry.body && (
                        <p className="mt-2 text-sm leading-[1.75] text-zinc-400">
                          <InlineRichText text={entry.body} />
                        </p>
                      )}

                      {entry.subItems.length > 0 && (
                        <div className="mt-5 grid gap-3 sm:grid-cols-2">
                          {entry.subItems.map((sub, sIdx) => {
                            const spanFull =
                              entry.subItems.length % 2 === 1 &&
                              sIdx === entry.subItems.length - 1;
                            return (
                              <div
                                key={sIdx}
                                className={`rounded-2xl border border-white/[0.065] bg-black/30 p-4 ${
                                  spanFull ? 'sm:col-span-2' : ''
                                }`}
                              >
                                {sub.title && (
                                  <p className="text-xs font-semibold text-zinc-100">
                                    <InlineRichText text={sub.title} />
                                  </p>
                                )}
                                {sub.body && (
                                  <p className="mt-1.5 text-xs leading-relaxed text-zinc-400">
                                    <InlineRichText text={sub.body} />
                                  </p>
                                )}
                              </div>
                            );
                          })}
                        </div>
                      )}
                    </article>
                  ))}
                </div>
              </motion.section>
            );
          })}
        </AnimatePresence>
      </div>
    </div>
  );
}
