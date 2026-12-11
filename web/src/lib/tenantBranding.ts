/**
 * White-label accent color utilities with automatic WCAG 2.1 AA contrast validation
 * and dual-mode (light / dark) variant derivation.
 *
 * Overrides --tenant-accent-* custom properties on :root so toggling .dark seamlessly
 * switches between the light-safe and dark-safe variants without inline styles clobbering .dark.
 */

export const DEFAULT_ACCENT_HEX = '#134BCE';
export const LIGHT_BG_HEX = '#FDFBFD';
export const DARK_BG_HEX = '#0A070A';

export type RgbTuple = [number, number, number];

export function hexToRgb(hex: string): RgbTuple | null {
  const cleaned = hex.trim().replace(/^#/, '');
  if (!/^[0-9a-f]{6}$/i.test(cleaned)) return null;
  const num = parseInt(cleaned, 16);
  return [(num >> 16) & 255, (num >> 8) & 255, num & 255];
}

export function rgbToHex([r, g, b]: RgbTuple): string {
  const toHex = (v: number) => Math.max(0, Math.min(255, Math.round(v))).toString(16).padStart(2, '0');
  return `#${toHex(r)}${toHex(g)}${toHex(b)}`.toUpperCase();
}

function rgbToHsl([r, g, b]: RgbTuple): [number, number, number] {
  const rn = r / 255;
  const gn = g / 255;
  const bn = b / 255;
  const max = Math.max(rn, gn, bn);
  const min = Math.min(rn, gn, bn);
  const l = (max + min) / 2;
  let h = 0;
  let s = 0;

  if (max !== min) {
    const d = max - min;
    s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
    switch (max) {
      case rn:
        h = (gn - bn) / d + (gn < bn ? 6 : 0);
        break;
      case gn:
        h = (bn - rn) / d + 2;
        break;
      default:
        h = (rn - gn) / d + 4;
        break;
    }
    h /= 6;
  }

  return [h * 360, s * 100, l * 100];
}

function hslToRgb([h, s, l]: [number, number, number]): RgbTuple {
  const hn = ((h % 360) + 360) % 360 / 360;
  const sn = Math.max(0, Math.min(100, s)) / 100;
  const ln = Math.max(0, Math.min(100, l)) / 100;

  if (sn === 0) {
    const gray = Math.round(ln * 255);
    return [gray, gray, gray];
  }

  const hue2rgb = (p: number, q: number, t: number) => {
    let tn = t;
    if (tn < 0) tn += 1;
    if (tn > 1) tn -= 1;
    if (tn < 1 / 6) return p + (q - p) * 6 * tn;
    if (tn < 1 / 2) return q;
    if (tn < 2 / 3) return p + (q - p) * (2 / 3 - tn) * 6;
    return p;
  };

  const q = ln < 0.5 ? ln * (1 + sn) : ln + sn - ln * sn;
  const p = 2 * ln - q;
  return [
    Math.round(hue2rgb(p, q, hn + 1 / 3) * 255),
    Math.round(hue2rgb(p, q, hn) * 255),
    Math.round(hue2rgb(p, q, hn - 1 / 3) * 255),
  ];
}

export function relativeLuminance([r, g, b]: RgbTuple): number {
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

function roundRatio(ratio: number): number {
  return Math.round(ratio * 100) / 100;
}

function adjustLightnessForContrast(
  baseHex: string,
  targetBgHex: string,
  direction: 'darken' | 'lighten',
  minRatio = 4.5
): { hex: string; adjusted: boolean } {
  const normalized = rgbToHex(hexToRgb(baseHex)!);
  if (getContrastRatio(normalized, targetBgHex) >= minRatio) {
    return { hex: normalized, adjusted: false };
  }

  const [h, s, l] = rgbToHsl(hexToRgb(normalized)!);
  let lo = direction === 'darken' ? 0 : l;
  let hi = direction === 'darken' ? l : 100;
  let bestHex = direction === 'darken' ? '#0A070A' : '#FDFBFD';

  for (let i = 0; i < 18; i++) {
    const mid = (lo + hi) / 2;
    const candidate = rgbToHex(hslToRgb([h, s, mid]));
    const ratio = getContrastRatio(candidate, targetBgHex);
    if (ratio >= minRatio) {
      bestHex = candidate;
      if (direction === 'darken') {
        lo = mid;
      } else {
        hi = mid;
      }
    } else if (direction === 'darken') {
      hi = mid;
    } else {
      lo = mid;
    }
  }

  return { hex: bestHex, adjusted: true };
}

function shiftLightness(hex: string, deltaL: number): string {
  const rgb = hexToRgb(hex);
  if (!rgb) return hex;
  const [h, s, l] = rgbToHsl(rgb);
  return rgbToHex(hslToRgb([h, s, Math.max(5, Math.min(95, l + deltaL))]));
}

function mixWithBg(fgHex: string, bgHex: string, fgWeight: number): string {
  const fg = hexToRgb(fgHex);
  const bg = hexToRgb(bgHex);
  if (!fg || !bg) return bgHex;
  const mix = (a: number, b: number) => a * fgWeight + b * (1 - fgWeight);
  return rgbToHex([mix(fg[0], bg[0]), mix(fg[1], bg[1]), mix(fg[2], bg[2])]);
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
  const onLightBg = getContrastRatio(hex, LIGHT_BG_HEX);
  const onDarkBg = getContrastRatio(hex, DARK_BG_HEX);
  return {
    validHex: true,
    onLightBg: roundRatio(onLightBg),
    onDarkBg: roundRatio(onDarkBg),
    passesLightAA: onLightBg >= 4.5,
    passesDarkAA: onDarkBg >= 4.5,
  };
}

export interface TenantAccentVariants {
  validHex: boolean;
  inputHex: string;
  lightAccent: string;
  lightHover: string;
  lightBg: string;
  lightAdjusted: boolean;
  lightContrast: number;
  darkAccent: string;
  darkHover: string;
  darkBg: string;
  darkAdjusted: boolean;
  darkContrast: number;
  solidBg: string;
  solidHoverLight: string;
  solidHoverDark: string;
  solidFg: '#FFFFFF' | '#0A070A';
  solidContrast: number;
}

export function deriveTenantAccentVariants(hex: string): TenantAccentVariants | null {
  const rgb = hexToRgb(hex);
  if (!rgb) return null;

  const normalized = rgbToHex(rgb);
  const light = adjustLightnessForContrast(normalized, LIGHT_BG_HEX, 'darken', 4.5);
  const dark = adjustLightnessForContrast(normalized, DARK_BG_HEX, 'lighten', 4.5);

  const darkRgb = hexToRgb(dark.hex)!;
  const lightBg = mixWithBg(light.hex, LIGHT_BG_HEX, 0.1);
  const darkBg = `rgba(${darkRgb[0]}, ${darkRgb[1]}, ${darkRgb[2]}, 0.16)`;

  const whiteRatio = getContrastRatio('#FFFFFF', normalized);
  const darkInkRatio = getContrastRatio('#0A070A', normalized);
  const solidFg: '#FFFFFF' | '#0A070A' = whiteRatio >= darkInkRatio ? '#FFFFFF' : '#0A070A';
  const solidContrast = Math.max(whiteRatio, darkInkRatio);

  return {
    validHex: true,
    inputHex: normalized,
    lightAccent: light.hex,
    lightHover: shiftLightness(light.hex, -6),
    lightBg,
    lightAdjusted: light.adjusted,
    lightContrast: roundRatio(getContrastRatio(light.hex, LIGHT_BG_HEX)),
    darkAccent: dark.hex,
    darkHover: shiftLightness(dark.hex, 6),
    darkBg,
    darkAdjusted: dark.adjusted,
    darkContrast: roundRatio(getContrastRatio(dark.hex, DARK_BG_HEX)),
    solidBg: normalized,
    solidHoverLight: shiftLightness(normalized, -6),
    solidHoverDark: shiftLightness(normalized, 6),
    solidFg,
    solidContrast: roundRatio(solidContrast),
  };
}

const TENANT_CSS_VARS = [
  '--tenant-accent-light',
  '--tenant-accent-light-hover',
  '--tenant-accent-light-bg',
  '--tenant-accent-dark',
  '--tenant-accent-dark-hover',
  '--tenant-accent-dark-bg',
  '--tenant-accent-solid',
  '--tenant-accent-solid-hover',
  '--tenant-accent-solid-dark-hover',
  '--tenant-accent-solid-fg',
] as const;

export function applyTenantAccentColor(hex: string | null | undefined): void {
  if (typeof document === 'undefined') return;
  const root = document.documentElement;
  if (!hex || !hexToRgb(hex) || hex.trim().toUpperCase() === DEFAULT_ACCENT_HEX) {
    for (const prop of TENANT_CSS_VARS) {
      root.style.removeProperty(prop);
    }
    return;
  }

  const variants = deriveTenantAccentVariants(hex);
  if (!variants) {
    for (const prop of TENANT_CSS_VARS) {
      root.style.removeProperty(prop);
    }
    return;
  }

  root.style.setProperty('--tenant-accent-light', variants.lightAccent);
  root.style.setProperty('--tenant-accent-light-hover', variants.lightHover);
  root.style.setProperty('--tenant-accent-light-bg', variants.lightBg);
  root.style.setProperty('--tenant-accent-dark', variants.darkAccent);
  root.style.setProperty('--tenant-accent-dark-hover', variants.darkHover);
  root.style.setProperty('--tenant-accent-dark-bg', variants.darkBg);
  root.style.setProperty('--tenant-accent-solid', variants.solidBg);
  root.style.setProperty('--tenant-accent-solid-hover', variants.solidHoverLight);
  root.style.setProperty('--tenant-accent-solid-dark-hover', variants.solidHoverDark);
  root.style.setProperty('--tenant-accent-solid-fg', variants.solidFg);
}
