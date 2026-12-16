import { describe, expect, it } from 'vitest';
import {
  applyAccessibilityPrefsToDocument,
  DEFAULT_ACCESSIBILITY_PREFS,
  normalizeAccessibilityPrefs,
} from './accessibility';

describe('accessibility preferences helpers', () => {
  it('normalizes invalid or missing values back to safe defaults', () => {
    expect(normalizeAccessibilityPrefs(null)).toEqual(DEFAULT_ACCESSIBILITY_PREFS);
    expect(
      normalizeAccessibilityPrefs({
        fontScale: 'xl' as never,
        lineHeight: 'giant' as never,
        highContrast: true,
        reducedMotion: true,
        keyboardShortcutsEnabled: false,
      })
    ).toEqual({
      fontScale: 'md',
      lineHeight: 'normal',
      highContrast: true,
      reducedMotion: true,
      keyboardShortcutsEnabled: false,
    });
  });

  it('applies attributes and classes to documentElement cleanly', () => {
    const attrs: Record<string, string> = {};
    const classes = new Set<string>();
    const fakeRoot = {
      setAttribute: (k: string, v: string) => {
        attrs[k] = v;
      },
      classList: {
        toggle: (cls: string, force?: boolean) => {
          if (force) classes.add(cls);
          else classes.delete(cls);
          return Boolean(force);
        },
      },
    } as unknown as HTMLElement;

    applyAccessibilityPrefsToDocument(
      {
        fontScale: 'lg',
        highContrast: true,
        reducedMotion: true,
        lineHeight: 'loose',
        keyboardShortcutsEnabled: false,
      },
      fakeRoot
    );

    expect(attrs['data-font-scale']).toBe('lg');
    expect(attrs['data-line-height']).toBe('loose');
    expect(classes.has('high-contrast')).toBe(true);
    expect(classes.has('reduced-motion')).toBe(true);

    applyAccessibilityPrefsToDocument(DEFAULT_ACCESSIBILITY_PREFS, fakeRoot);
    expect(attrs['data-font-scale']).toBe('md');
    expect(attrs['data-line-height']).toBe('normal');
    expect(classes.has('high-contrast')).toBe(false);
    expect(classes.has('reduced-motion')).toBe(false);
  });
});
