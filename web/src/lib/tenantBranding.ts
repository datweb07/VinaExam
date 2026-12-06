/**
 * White-label accent color utilities with automatic WCAG 2.1 AA contrast validation.
 * Keeps the Google-minimalist white/dark background untouched and only overrides the accent token (--info).
 */

function hexToRgb(hex: string): [number, number, number] | null {
  const cleaned = hex.trim().replace(/^#/, '');
  if (!/^[0-9a-f]{6}$/i.test(cleaned)) return null;
  const num = parseInt(cleaned, 16);
  return [(num >> 16) & 255, (num >> 8) & 255, num & 255];
}

function relativeLuminance([r, g, b]: [number, number, number]): number {
  const toLinear = (c: number) => {
    const s = c / 255;
    return s <= 0.03928 ? s / 12.92 : Math.pow((s + 0.055) / 1.055, 2.4);
  };
  return 0.2126 * toLinear(r) + 0.7152 * toLinear(g) + 0.0722 * toLinear(b);
}

export function getContrastRatio(hexA: string, hexB: string): number {
  const rgbA = hexToRgb(hexA);
  const rgbB = hexToRgb(hexB);
  if (!rgbA || !rgbB) return 0;
  const lumA = relativeLuminance(rgbA);
  const lumB = relativeLuminance(rgbB);
  const lighter = Math.max(lumA, lumB);
  const darker = Math.min(lumA, lumB);
  return (lighter + 0.05) / (darker + 0.05);
}

export interface AccentContrastCheck {
  validHex: boolean;
  onLightBg: number;
  onDarkBg: number;
  passesLightAA: boolean;
  passesDarkAA: boolean;
}

export function evaluateAccentContrast(hex: string): AccentContrastCheck {
  if (!hexToRgb(hex)) {
    return { validHex: false, onLightBg: 0, onDarkBg: 0, passesLightAA: false, passesDarkAA: false };
  }
  const onLightBg = getContrastRatio(hex, '#ffffff');
  const onDarkBg = getContrastRatio(hex, '#202124');
  return {
    validHex: true,
    onLightBg: Math.round(onLightBg * 100) / 100,
    onDarkBg: Math.round(onDarkBg * 100) / 100,
    passesLightAA: onLightBg >= 4.5,
    passesDarkAA: onDarkBg >= 4.5,
  };
}

export function applyTenantAccentColor(hex: string | null | undefined): void {
  const root = document.documentElement;
  if (!hex || !hexToRgb(hex)) {
    root.style.removeProperty('--info');
    return;
  }
  root.style.setProperty('--info', hex.trim());
}
