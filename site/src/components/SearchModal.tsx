import { useEffect, useMemo, useRef, useState } from 'react';
import { ArrowRight, BookOpen, CornerDownLeft, FileText, Search, X } from 'lucide-react';

export interface SearchFallbackItem {
  url: string;
  title: string;
  description: string;
  section: string;
}

interface ResultItem {
  url: string;
  title: string;
  excerpt: string;
  section?: string;
}

interface PagefindModule {
  search: (query: string) => Promise<{
    results: Array<{
      data: () => Promise<{
        url: string;
        excerpt: string;
        meta?: { title?: string };
      }>;
    }>;
  }>;
}

export default function SearchModal({ fallbackItems }: { fallbackItems: SearchFallbackItem[] }) {
  const [open, setOpen] = useState(false);
  const [query, setQuery] = useState('');
  const [results, setResults] = useState<ResultItem[]>([]);
  const [selected, setSelected] = useState(0);
  const [loading, setLoading] = useState(false);
  const inputRef = useRef<HTMLInputElement | null>(null);
  const pagefindRef = useRef<PagefindModule | null | 'unavailable'>(null);

  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setOpen((v) => !v);
      } else if (e.key === 'Escape') {
        setOpen(false);
      }
    };
    const onOpenTrigger = () => setOpen(true);

    window.addEventListener('keydown', onKeyDown);
    window.addEventListener('pg:open-search', onOpenTrigger);
    return () => {
      window.removeEventListener('keydown', onKeyDown);
      window.removeEventListener('pg:open-search', onOpenTrigger);
    };
  }, []);

  useEffect(() => {
    if (!open) {
      setQuery('');
      setSelected(0);
      return;
    }
    const id = setTimeout(() => inputRef.current?.focus(), 30);
    return () => clearTimeout(id);
  }, [open]);

  const fallbackMatches = useMemo<ResultItem[]>(() => {
    const q = query.trim().toLowerCase();
    if (!q) {
      return fallbackItems.slice(0, 7).map((item) => ({
        url: item.url,
        title: item.title,
        excerpt: item.description,
        section: item.section,
      }));
    }
    return fallbackItems
      .filter(
        (item) =>
          item.title.toLowerCase().includes(q) ||
          item.description.toLowerCase().includes(q) ||
          item.section.toLowerCase().includes(q),
      )
      .slice(0, 8)
      .map((item) => ({
        url: item.url,
        title: item.title,
        excerpt: item.description,
        section: item.section,
      }));
  }, [fallbackItems, query]);

  useEffect(() => {
    if (!open) return;
    const trimmed = query.trim();
    if (!trimmed) {
      setResults(fallbackMatches);
      setSelected(0);
      return;
    }

    let cancelled = false;
    setLoading(true);

    const run = async () => {
      try {
        if (pagefindRef.current === null) {
          const pfPath = '/pagefind/pagefind.js';
          try {
            const mod = (await import(/* @vite-ignore */ pfPath)) as PagefindModule;
            pagefindRef.current = mod;
          } catch {
            pagefindRef.current = 'unavailable';
          }
        }

        if (pagefindRef.current !== 'unavailable' && pagefindRef.current) {
          const search = await pagefindRef.current.search(trimmed);
          const loaded = await Promise.all(
            search.results.slice(0, 8).map(async (r) => {
              const d = await r.data();
              const cleanExcerpt = d.excerpt.replace(/<[^>]+>/g, '');
              return {
                url: d.url,
                title: d.meta?.title || d.url,
                excerpt: cleanExcerpt,
                section: d.url.startsWith('/docs') ? 'Docs' : 'Page',
              };
            }),
          );
          if (!cancelled) {
            setResults(loaded.length > 0 ? loaded : fallbackMatches);
            setSelected(0);
            setLoading(false);
          }
          return;
        }
      } catch {
        // Fall back to static docs metadata index
      }

      if (!cancelled) {
        setResults(fallbackMatches);
        setSelected(0);
        setLoading(false);
      }
    };

    const t = setTimeout(run, 90);
    return () => {
      cancelled = true;
      clearTimeout(t);
    };
  }, [open, query, fallbackMatches]);

  if (!open) return null;

  return (
    <div
      className="fixed inset-0 z-50 flex items-start justify-center bg-black/70 px-4 pt-[12vh] backdrop-blur-md"
      role="dialog"
      aria-modal="true"
      aria-label="Search PowerGuard documentation"
      onClick={() => setOpen(false)}
    >
      <div
        className="w-full max-w-xl overflow-hidden rounded-2xl border border-white/15 bg-[#0c0e14]/95 shadow-[0_32px_90px_-12px_rgba(0,0,0,0.95)] backdrop-blur-2xl"
        onClick={(e) => e.stopPropagation()}
      >
        <div className="flex items-center gap-3 border-b border-white/[0.08] px-4 py-3.5">
          <Search className="h-4 w-4 shrink-0 text-zinc-400" />
          <input
            ref={inputRef}
            type="text"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'ArrowDown') {
                e.preventDefault();
                setSelected((s) => Math.min(results.length - 1, s + 1));
              } else if (e.key === 'ArrowUp') {
                e.preventDefault();
                setSelected((s) => Math.max(0, s - 1));
              } else if (e.key === 'Enter' && results[selected]) {
                window.location.href = results[selected].url;
              }
            }}
            placeholder="Search PowerGuard docs, features, CLI flags..."
            className="w-full bg-transparent text-sm text-zinc-100 placeholder:text-zinc-500 focus:outline-none"
          />
          {query && (
            <button
              type="button"
              onClick={() => setQuery('')}
              className="rounded-md p-1 text-zinc-400 transition hover:bg-white/10 hover:text-white"
              aria-label="Clear search"
            >
              <X className="h-3.5 w-3.5" />
            </button>
          )}
          <kbd className="hidden rounded-md border border-white/10 bg-white/[0.04] px-1.5 py-0.5 font-mono text-[10px] text-zinc-400 sm:inline-block">
            ESC
          </kbd>
        </div>

        <div className="max-h-[380px] overflow-y-auto p-2">
          {results.length === 0 ? (
            <div className="px-4 py-10 text-center text-sm text-zinc-500">
              {loading ? 'Searching documentation...' : `No results found for "${query}".`}
            </div>
          ) : (
            <ul className="space-y-1">
              {results.map((item, idx) => {
                const active = idx === selected;
                return (
                  <li key={`${item.url}-${idx}`}>
                    <a
                      href={item.url}
                      onMouseEnter={() => setSelected(idx)}
                      className={`group flex items-start gap-3 rounded-xl px-3.5 py-2.5 transition ${
                        active
                          ? 'bg-white/[0.08] text-white'
                          : 'text-zinc-300 hover:bg-white/[0.05]'
                      }`}
                    >
                      <div className="mt-0.5 flex h-7 w-7 shrink-0 items-center justify-center rounded-lg border border-white/10 bg-white/[0.04] text-emerald-300">
                        {item.url.startsWith('/docs') ? (
                          <BookOpen className="h-3.5 w-3.5" />
                        ) : (
                          <FileText className="h-3.5 w-3.5" />
                        )}
                      </div>
                      <div className="min-w-0 flex-1">
                        <div className="flex items-center gap-2">
                          <span className="truncate text-sm font-medium text-white">
                            {item.title}
                          </span>
                          {item.section && (
                            <span className="shrink-0 rounded-full border border-white/10 bg-white/[0.04] px-2 py-0.5 text-[10px] text-zinc-400">
                              {item.section}
                            </span>
                          )}
                        </div>
                        <p className="mt-0.5 line-clamp-2 text-xs leading-relaxed text-zinc-400">
                          {item.excerpt}
                        </p>
                      </div>
                      <ArrowRight
                        className={`mt-1.5 h-3.5 w-3.5 shrink-0 transition ${
                          active ? 'translate-x-0.5 text-emerald-300' : 'text-zinc-600'
                        }`}
                      />
                    </a>
                  </li>
                );
              })}
            </ul>
          )}
        </div>

        <div className="flex items-center justify-between border-t border-white/[0.07] bg-white/[0.015] px-4 py-2 text-[11px] text-zinc-500">
          <div className="flex items-center gap-3">
            <span className="inline-flex items-center gap-1">
              <CornerDownLeft className="h-3 w-3" /> Open
            </span>
            <span>↑↓ Navigate</span>
          </div>
          <span className="font-mono text-[10px] text-zinc-500">Static Pagefind Index</span>
        </div>
      </div>
    </div>
  );
}
