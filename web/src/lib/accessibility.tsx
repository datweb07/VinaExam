import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { api } from './api';
import { useAuth } from './auth';

export type FontScale = 'sm' | 'md' | 'lg';
export type LineHeightMode = 'normal' | 'relaxed' | 'loose';

export interface AccessibilityPreferences {
  fontScale: FontScale;
  highContrast: boolean;
  reducedMotion: boolean;
  lineHeight: LineHeightMode;
  keyboardShortcutsEnabled: boolean;
}

export const DEFAULT_ACCESSIBILITY_PREFS: AccessibilityPreferences = {
  fontScale: 'md',
  highContrast: false,
  reducedMotion: false,
  lineHeight: 'normal',
  keyboardShortcutsEnabled: true,
};

const STORAGE_KEY = 'vinaexam_a11y_prefs';

export function normalizeAccessibilityPrefs(
  raw?: Partial<AccessibilityPreferences> | null
): AccessibilityPreferences {
  const fontScale: FontScale =
    raw?.fontScale === 'sm' || raw?.fontScale === 'lg' ? raw.fontScale : 'md';
  const lineHeight: LineHeightMode =
    raw?.lineHeight === 'relaxed' || raw?.lineHeight === 'loose' ? raw.lineHeight : 'normal';
  return {
    fontScale,
    highContrast: Boolean(raw?.highContrast),
    reducedMotion: Boolean(raw?.reducedMotion),
    lineHeight,
    keyboardShortcutsEnabled:
      raw?.keyboardShortcutsEnabled === undefined ? true : Boolean(raw.keyboardShortcutsEnabled),
  };
}

export function applyAccessibilityPrefsToDocument(
  prefs: AccessibilityPreferences,
  root: HTMLElement | null = typeof document !== 'undefined' ? document.documentElement : null
): void {
  if (!root) return;
  root.setAttribute('data-font-scale', prefs.fontScale);
  root.setAttribute('data-line-height', prefs.lineHeight);
  root.classList.toggle('high-contrast', prefs.highContrast);
  root.classList.toggle('reduced-motion', prefs.reducedMotion);
}

function readCachedPrefs(): AccessibilityPreferences {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return DEFAULT_ACCESSIBILITY_PREFS;
    return normalizeAccessibilityPrefs(JSON.parse(raw) as Partial<AccessibilityPreferences>);
  } catch {
    return DEFAULT_ACCESSIBILITY_PREFS;
  }
}

function writeCachedPrefs(prefs: AccessibilityPreferences): void {
  try {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(prefs));
  } catch {
    // Ignore storage quota errors
  }
}

interface AccessibilityContextValue {
  prefs: AccessibilityPreferences;
  isLoading: boolean;
  isSaving: boolean;
  updatePrefs: (next: AccessibilityPreferences) => Promise<AccessibilityPreferences>;
  resetPrefs: () => Promise<AccessibilityPreferences>;
}

const AccessibilityContext = createContext<AccessibilityContextValue>({
  prefs: DEFAULT_ACCESSIBILITY_PREFS,
  isLoading: false,
  isSaving: false,
  updatePrefs: async (next) => next,
  resetPrefs: async () => DEFAULT_ACCESSIBILITY_PREFS,
});

export function AccessibilityProvider({ children }: { children: ReactNode }) {
  const { user } = useAuth();
  const [prefs, setPrefs] = useState<AccessibilityPreferences>(() => readCachedPrefs());
  const [isLoading, setIsLoading] = useState(false);
  const [isSaving, setIsSaving] = useState(false);

  // Apply to <html> immediately on any preference change
  useEffect(() => {
    applyAccessibilityPrefsToDocument(prefs);
  }, [prefs]);

  // Sync from server whenever authenticated user changes
  useEffect(() => {
    if (!user) return;
    let active = true;
    setIsLoading(true);
    void api
      .get<AccessibilityPreferences>('/auth/me/accessibility')
      .then(({ data }) => {
        if (!active) return;
        const normalized = normalizeAccessibilityPrefs(data);
        setPrefs(normalized);
        writeCachedPrefs(normalized);
      })
      .catch(() => {
        // Keep cached/default prefs gracefully on network hiccup
      })
      .finally(() => {
        if (active) setIsLoading(false);
      });
    return () => {
      active = false;
    };
  }, [user?.id]);

  const updatePrefs = useCallback(
    async (next: AccessibilityPreferences): Promise<AccessibilityPreferences> => {
      const normalized = normalizeAccessibilityPrefs(next);
      setPrefs(normalized);
      writeCachedPrefs(normalized);

      if (!user) return normalized;

      setIsSaving(true);
      try {
        const { data } = await api.put<AccessibilityPreferences>('/auth/me/accessibility', normalized);
        const confirmed = normalizeAccessibilityPrefs(data);
        setPrefs(confirmed);
        writeCachedPrefs(confirmed);
        return confirmed;
      } finally {
        setIsSaving(false);
      }
    },
    [user]
  );

  const resetPrefs = useCallback(async () => updatePrefs(DEFAULT_ACCESSIBILITY_PREFS), [updatePrefs]);

  const value = useMemo(
    () => ({ prefs, isLoading, isSaving, updatePrefs, resetPrefs }),
    [prefs, isLoading, isSaving, updatePrefs, resetPrefs]
  );

  return <AccessibilityContext.Provider value={value}>{children}</AccessibilityContext.Provider>;
}

export function useAccessibility(): AccessibilityContextValue {
  return useContext(AccessibilityContext);
}
