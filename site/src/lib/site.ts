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
 * Automatically stays in sync with CHANGELOG.md (no backend or Worker needed).
 */
export function getDirectInstallerUrl(version: string): string {
  const filename =
    version === '0.1.0'
      ? `PowerGuard-Setup-v${version}.exe`
      : `KiloWake-Setup-v${version}.exe`;
  return `${SITE.releasesUrl}/download/v${version}/${filename}`;
}

export const DOC_SECTIONS = [
  'Getting Started',
  'Core Features',
  'Hardware & Windows',
  'Architecture & Reference',
] as const;

export interface ChangelogRelease {
  version: string;
  date: string;
  isUnreleased: boolean;
  groups: {
    heading: string;
    items: string[];
  }[];
}

/**
 * Reads the root repository CHANGELOG.md at build time so the website's version pill,
 * download links, and /changelog page never drift from releases.
 */
export function loadChangelog(): { latestVersion: string; releases: ChangelogRelease[] } {
  const candidates = [
    path.resolve(process.cwd(), '../CHANGELOG.md'),
    path.resolve(process.cwd(), 'CHANGELOG.md'),
  ];
  const filePath = candidates.find((p) => fs.existsSync(p));
  if (!filePath) {
    return { latestVersion: '0.1.0', releases: [] };
  }

  const raw = fs.readFileSync(filePath, 'utf8').replace(/\r\n/g, '\n');
  const lines = raw.split('\n');
  const releases: ChangelogRelease[] = [];
  let current: ChangelogRelease | null = null;
  let currentGroup: { heading: string; items: string[] } | null = null;

  for (const line of lines) {
    const verMatch = line.match(/^##\s+\[([^\]]+)\](?:\s*-\s*(\S+))?/);
    if (verMatch) {
      current = {
        version: verMatch[1].trim(),
        date: verMatch[2]?.trim() || '',
        isUnreleased: verMatch[1].trim().toLowerCase() === 'unreleased',
        groups: [],
      };
      releases.push(current);
      currentGroup = null;
      continue;
    }

    const grpMatch = line.match(/^###\s+(.+)$/);
    if (grpMatch && current) {
      currentGroup = { heading: grpMatch[1].trim(), items: [] };
      current.groups.push(currentGroup);
      continue;
    }

    const itemMatch = line.match(/^-\s+(.+)$/);
    if (itemMatch && currentGroup) {
      currentGroup.items.push(itemMatch[1].trim());
      continue;
    }

    const subItemMatch = line.match(/^\s{2,}-\s+(.+)$/);
    if (subItemMatch && currentGroup && currentGroup.items.length > 0) {
      const idx = currentGroup.items.length - 1;
      currentGroup.items[idx] = `${currentGroup.items[idx]}\n  • ${subItemMatch[1].trim()}`;
    }
  }

  const firstReleased = releases.find((r) => !r.isUnreleased);
  return {
    latestVersion: firstReleased?.version || '0.1.0',
    releases,
  };
}
