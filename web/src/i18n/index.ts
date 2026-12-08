import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';
import en from '../messages/en.json';
import vi from '../messages/vi.json';

export const SUPPORTED_LOCALES = ['vi', 'en'] as const;
export type AppLocale = (typeof SUPPORTED_LOCALES)[number];
export const DEFAULT_LOCALE: AppLocale = 'vi';
const LOCALE_STORAGE_KEY = 'vinaexam_locale';

export function isSupportedLocale(value: string | undefined): value is AppLocale {
  return value === 'vi' || value === 'en';
}

export function getStoredLocale(): AppLocale {
  try {
    const raw = localStorage.getItem(LOCALE_STORAGE_KEY);
    if (isSupportedLocale(raw ?? undefined)) {
      return raw as AppLocale;
    }
  } catch {
    // Ignore storage read errors.
  }
  if (typeof navigator !== 'undefined' && navigator.language?.toLowerCase().startsWith('en')) {
    return 'en';
  }
  return DEFAULT_LOCALE;
}

export function setStoredLocale(locale: AppLocale): void {
  try {
    localStorage.setItem(LOCALE_STORAGE_KEY, locale);
  } catch {
    // Ignore storage write errors.
  }
}

export function getLocaleFromPathname(pathname: string): AppLocale {
  const segments = pathname.split('/').filter(Boolean);
  if (segments[0] === 't' && segments.length >= 3 && isSupportedLocale(segments[2])) {
    return segments[2];
  }
  const seg = segments[0];
  return isSupportedLocale(seg) ? seg : getStoredLocale();
}

export function buildLocalePath(locale: AppLocale, path: string): string {
  const clean = path.startsWith('/') ? path : `/${path}`;
  if (clean === '/') return `/${locale}`;
  return `/${locale}${clean}`;
}

export function replaceLocaleInPath(pathname: string, nextLocale: AppLocale): string {
  const segments = pathname.split('/').filter(Boolean);
  if (segments[0] === 't' && segments.length >= 3 && isSupportedLocale(segments[2])) {
    segments[2] = nextLocale;
    return `/${segments.join('/')}`;
  }
  if (segments.length > 0 && isSupportedLocale(segments[0])) {
    segments[0] = nextLocale;
    return `/${segments.join('/')}`;
  }
  return `/${nextLocale}${pathname.startsWith('/') ? pathname : `/${pathname}`}`;
}

void i18n.use(initReactI18next).init({
  resources: {
    vi: { translation: vi },
    en: { translation: en },
  },
  lng: typeof window !== 'undefined' ? getLocaleFromPathname(window.location.pathname) : DEFAULT_LOCALE,
  fallbackLng: DEFAULT_LOCALE,
  interpolation: {
    escapeValue: false,
  },
});

export default i18n;
