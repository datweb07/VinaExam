import { useEffect } from 'react';
import { useTranslation } from 'react-i18next';
import { Navigate, Outlet, useLocation, useParams } from 'react-router-dom';
import {
  DEFAULT_LOCALE,
  getStoredLocale,
  isSupportedLocale,
  setStoredLocale,
} from '../i18n';

export function LocaleWrapper() {
  const { lang } = useParams<{ lang: string }>();
  const { i18n } = useTranslation();
  const location = useLocation();

  const valid = isSupportedLocale(lang);

  useEffect(() => {
    if (!valid || !lang) return;
    setStoredLocale(lang);
    document.documentElement.lang = lang;
    if (i18n.language !== lang) {
      void i18n.changeLanguage(lang);
    }
  }, [i18n, lang, valid]);

  if (!valid) {
    const fallback = getStoredLocale() || DEFAULT_LOCALE;
    return <Navigate to={`/${fallback}${location.pathname}${location.search}`} replace />;
  }

  return <Outlet />;
}
