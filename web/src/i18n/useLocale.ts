import { useCallback } from 'react';
import { useTranslation } from 'react-i18next';
import { useLocation, useNavigate, useParams } from 'react-router-dom';
import {
  buildLocalePath,
  DEFAULT_LOCALE,
  isSupportedLocale,
  replaceLocaleInPath,
  setStoredLocale,
  type AppLocale,
} from './index';

export function useLocale() {
  const { lang } = useParams<{ lang: string }>();
  const { i18n } = useTranslation();
  const navigate = useNavigate();
  const location = useLocation();

  const locale: AppLocale = isSupportedLocale(lang)
    ? lang
    : isSupportedLocale(i18n.language)
      ? i18n.language
      : DEFAULT_LOCALE;

  const to = useCallback(
    (path: string) => buildLocalePath(locale, path),
    [locale]
  );

  const switchLocale = useCallback(
    (next: AppLocale) => {
      if (next === locale) return;
      setStoredLocale(next);
      void i18n.changeLanguage(next);
      document.documentElement.lang = next;
      const nextPath = replaceLocaleInPath(location.pathname, next);
      navigate(`${nextPath}${location.search}${location.hash}`, { replace: true });
    },
    [i18n, locale, location.hash, location.pathname, location.search, navigate]
  );

  return { locale, to, switchLocale };
}
