import { describe, expect, it } from 'vitest';
import {
  DARK_BG_HEX,
  DEFAULT_ACCENT_HEX,
  LIGHT_BG_HEX,
  deriveTenantAccentVariants,
  evaluateAccentContrast,
  getContrastRatio,
} from './tenantBranding';

describe('tenantBranding WCAG contrast & dual-mode derivation', () => {
  it('evaluates default royal blue #134BCE against new light/dark backgrounds', () => {
    const check = evaluateAccentContrast(DEFAULT_ACCENT_HEX);
    expect(check.validHex).toBe(true);
    expect(check.passesLightAA).toBe(true);
    expect(check.onLightBg).toBeGreaterThanOrEqual(6.5);
    // Raw #134BCE is too dark on #0A070A so dark mode must derive a lighter variant.
    expect(check.passesDarkAA).toBe(false);
  });

  it('derives WCAG AA (>= 4.5:1) light & dark variants for extreme and saturated brand colors', () => {
    const samples = [
      '#134BCE', // Royal blue
      '#FFE600', // Very bright yellow (fails light bg raw)
      '#101820', // Very dark navy (fails dark bg raw)
      '#E11D48', // Rose red
      '#16A34A', // Vivid green
      '#F5F5F5', // Near-white
    ];

    for (const hex of samples) {
      const variants = deriveTenantAccentVariants(hex);
      expect(variants, `Expected valid variants for ${hex}`).not.toBeNull();
      expect(getContrastRatio(variants!.lightAccent, LIGHT_BG_HEX)).toBeGreaterThanOrEqual(4.5);
      expect(getContrastRatio(variants!.darkAccent, DARK_BG_HEX)).toBeGreaterThanOrEqual(4.5);
      expect(getContrastRatio(variants!.solidFg, variants!.solidBg)).toBeGreaterThanOrEqual(4.5);
    }
  });

  it('chooses dark ink foreground on bright yellow and white foreground on royal blue', () => {
    const yellow = deriveTenantAccentVariants('#FFE600')!;
    expect(yellow.solidFg).toBe('#0A070A');
    expect(yellow.lightAdjusted).toBe(true);

    const royal = deriveTenantAccentVariants('#134BCE')!;
    expect(royal.solidFg).toBe('#FFFFFF');
    expect(royal.lightAdjusted).toBe(false);
    expect(royal.darkAdjusted).toBe(true);
  });

  it('returns null / invalid for malformed hex values', () => {
    expect(deriveTenantAccentVariants('not-a-color')).toBeNull();
    expect(evaluateAccentContrast('#123').validHex).toBe(false);
  });
});
