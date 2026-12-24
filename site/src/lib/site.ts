import fs from 'node:fs';
import path from 'node:path';

export const SITE = {
  name: 'KiloWake',
  siteUrl: 'https://kilowake.jaidev.me',
  tagline: 'Native Windows Power & Standby Automation',
  description:
    'Lightweight native Windows power automation: low-battery Modern Standby auto-sleep, instant AC wake, zero-flash AC/DC Keep Awake with 0% battery dim, HID LampArray keyboard backlight sync, and full Windows power controls.',
  repoUrl: 'https://github.com/ijaidev/kilowake',
  releasesUrl: 'https://github.com/ijaidev/kilowake/releases',
  latestReleaseUrl: 'https://github.com/ijaidev/kilowake/releases/latest',
  author: 'ijaidev',
} as const;

/**
 * Direct GitHub Releases CDN link for the Windows Setup .exe installer.
 * Stays automatically synchronized with CHANGELOG.md at build time.
 */
export function getDirectInstallerUrl(version: string): string {
  return `${SITE.releasesUrl}/download/v${version}/KiloWake-Setup-v${version}.exe`;
}

export function getDirectPortableUrl(version: string): string {
  return `${SITE.releasesUrl}/download/v${version}/KiloWake-Portable-v${version}.zip`;
}

export const DOC_SECTIONS = [
  'Getting Started',
  'Core Features',
  'Hardware & Windows',
  'Architecture & Reference',
] as const;

export interface ChangelogEntry {
  category: string;
  title: string;
  body: string;
  subItems: { title: string; body: string }[];
}

export interface ChangelogRelease {
  version: string;
  slug: string;
  date: string;
  formattedDate: string;
  isUnreleased: boolean;
  entries: ChangelogEntry[];
  counts: Record<string, number>;
}

function splitTitleAndBody(raw: string): { title: string; body: string } {
  const m = raw.match(/^\*\*([^*]+?)(?::)?\*\*(?::)?\s*(.*)$/);
  if (m) {
    return {
      title: m[1].replace(/:$/, '').trim(),
      body: m[2].trim(),
    };
  }
  return { title: '', body: raw.trim() };
}

function formatDate(isoDate: string): string {
  if (!isoDate) return '';
  const m = isoDate.match(/^(\d{4})-(\d{2})-(\d{2})$/);
  if (!m) return isoDate;
  const months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
  const monthIdx = Math.max(0, Math.min(11, Number(m[2]) - 1));
  return `${months[monthIdx]} ${Number(m[3])}, ${m[1]}`;
}

/**
 * Reads the root repository CHANGELOG.md at build time so the website's version pill,
 * direct download links, and /changelog timeline never drift from releases.
 */
export function loadChangelog(): { latestVersion: string; releases: ChangelogRelease[] } {
  const candidates = [
    path.resolve(process.cwd(), '../CHANGELOG.md'),
    path.resolve(process.cwd(), 'CHANGELOG.md'),
  ];
  const filePath = candidates.find((p) => fs.existsSync(p));
  if (!filePath) {
    throw new Error('CHANGELOG.md not found — cannot determine KiloWake release metadata.');
  }

  const raw = fs.readFileSync(filePath, 'utf8').replace(/\r\n/g, '\n');
  const lines = raw.split('\n');
  const releases: ChangelogRelease[] = [];
  let current: ChangelogRelease | null = null;
  let currentCategory = 'Added';

  for (const line of lines) {
    const verMatch = line.match(/^##\s+\[([^\]]+)\](?:\s*-\s*(\S+))?/);
    if (verMatch) {
      const ver = verMatch[1].trim();
      const date = verMatch[2]?.trim() || '';
      const isUnreleased = ver.toLowerCase() === 'unreleased';
      current = {
        version: ver,
        slug: isUnreleased ? 'upcoming' : `v${ver}`,
        date,
        formattedDate: formatDate(date),
        isUnreleased,
        entries: [],
        counts: {},
      };
      releases.push(current);
      currentCategory = 'Added';
      continue;
    }

    const grpMatch = line.match(/^###\s+(.+)$/);
    if (grpMatch && current) {
      currentCategory = grpMatch[1].trim();
      continue;
    }

    const itemMatch = line.match(/^-\s+(.+)$/);
    if (itemMatch && current) {
      const parsed = splitTitleAndBody(itemMatch[1].trim());
      current.entries.push({
        category: currentCategory,
        title: parsed.title,
        body: parsed.body,
        subItems: [],
      });
      current.counts[currentCategory] = (current.counts[currentCategory] || 0) + 1;
      continue;
    }

    const subItemMatch = line.match(/^\s{2,}-\s+(.+)$/);
    if (subItemMatch && current && current.entries.length > 0) {
      const last = current.entries[current.entries.length - 1];
      last.subItems.push(splitTitleAndBody(subItemMatch[1].trim()));
    }
  }

  const nonEmptyReleases = releases.filter((r) => r.entries.length > 0);
  const firstReleased = nonEmptyReleases.find((r) => !r.isUnreleased);
  if (!firstReleased) {
    throw new Error('CHANGELOG.md has no released SemVer heading (e.g. ## [0.1.0]).');
  }

  return {
    latestVersion: firstReleased.version,
    releases: nonEmptyReleases,
  };
}
