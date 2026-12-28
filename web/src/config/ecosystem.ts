/**
 * Configuration for the VinaExam parent-subsidiary education ecosystem.
 *
 * Verified live links from the VinaFlash repository (`D:\VinaFlash`):
 * - Microsoft Store listing: `web/admin/src/lib/platforms.ts` (`MICROSOFT_STORE`)
 * - Official GitHub Releases (Android APK, Windows, macOS, iOS):
 *   `web/admin/src/lib/public-config.ts` (`GITHUB_REPO = "datweb07/VinaFlash"`)
 *
 * Optional Vite environment overrides allow wiring custom websites/domains
 * for each subsidiary without touching component code:
 * - `VITE_VINAFLASH_WEB_URL`
 * - `VITE_VINAFLASH_MICROSOFT_STORE_URL`
 * - `VITE_VINAFLASH_ANDROID_URL`
 * - `VITE_VINAFLASH_DOWNLOAD_URL`
 * - `VITE_VINAMENTOR_WEB_URL`
 * - `VITE_VINACAREER_WEB_URL`
 */

export type EcosystemUnitId = 'vinaflash' | 'vinamentor' | 'vinacareer';

export interface EcosystemQuickLink {
  id: 'microsoft' | 'android';
  label: string;
  href: string;
}

export interface EcosystemSubsidiaryConfig {
  id: EcosystemUnitId;
  name: string;
  aliasVi: string;
  aliasEn: string;
  status: 'live' | 'upcoming';
  logoSrc?: string;
  websiteUrl: string | null;
  quickLinks?: EcosystemQuickLink[];
}

function cleanOptionalUrl(raw: string | undefined): string | null {
  const value = raw?.trim();
  return value && /^https?:\/\//i.test(value) ? value : null;
}

const vinaFlashMicrosoftStoreUrl =
  cleanOptionalUrl(import.meta.env.VITE_VINAFLASH_MICROSOFT_STORE_URL) ||
  'https://apps.microsoft.com/store/detail/9P0M94CDCJ6Q?cid=DevShareMCLPCS';

const vinaFlashAndroidUrl =
  cleanOptionalUrl(import.meta.env.VITE_VINAFLASH_ANDROID_URL) ||
  'https://github.com/datweb07/VinaFlash/releases/latest';

const vinaFlashWebsiteUrl =
  cleanOptionalUrl(import.meta.env.VITE_VINAFLASH_WEB_URL) ||
  cleanOptionalUrl(import.meta.env.VITE_VINAFLASH_DOWNLOAD_URL) ||
  'https://github.com/datweb07/VinaFlash/releases/latest';

export const VINAEXAM_PARENT = {
  id: 'vinaexam',
  name: 'VinaExam',
  logoSrc: '/logo/logo-2-icon.png',
  href: '#top-anchor',
} as const;

export const VINAEXAM_SUBSIDIARIES: EcosystemSubsidiaryConfig[] = [
  {
    id: 'vinaflash',
    name: 'VinaFlash',
    aliasVi: 'Ứng dụng học tiếng Anh',
    aliasEn: 'English Learning App',
    status: 'live',
    logoSrc: '/ecosystem/vinaflash-logo.png',
    websiteUrl: vinaFlashWebsiteUrl,
    quickLinks: [
      { id: 'microsoft', label: 'Microsoft Store', href: vinaFlashMicrosoftStoreUrl },
      { id: 'android', label: 'Android', href: vinaFlashAndroidUrl },
    ],
  },
  {
    id: 'vinamentor',
    name: 'VinaMentor',
    aliasVi: 'VinaTutor · Gia sư 1-1',
    aliasEn: 'VinaTutor · 1-on-1 Tutoring',
    status: 'upcoming',
    websiteUrl: cleanOptionalUrl(import.meta.env.VITE_VINAMENTOR_WEB_URL),
  },
  {
    id: 'vinacareer',
    name: 'VinaCareer',
    aliasVi: 'Tuyển dụng & Du học',
    aliasEn: 'Career & Study Abroad',
    status: 'upcoming',
    websiteUrl: cleanOptionalUrl(import.meta.env.VITE_VINACAREER_WEB_URL),
  },
];
