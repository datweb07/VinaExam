// @ts-expect-error -- Vitest runs in Node where node:fs is built-in; avoids adding @types/node to browser bundle.
import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { hexToRgb, relativeLuminance, rgbToHex, type RgbTuple } from './tenantBranding';

function parseCssBlock(css: string, selectorRegex: RegExp): Record<string, string> {
  const match = css.match(selectorRegex);
  if (!match) return {};
  const body = match[1];
  const tokens: Record<string, string> = {};
  const propRegex = /(--[a-z0-9-]+)\s*:\s*([^;]+);/gi;
  let m: RegExpExecArray | null;
  while ((m = propRegex.exec(body)) !== null) {
    tokens[m[1]] = m[2].trim();
  }
  return tokens;
}

function resolveCssValue(raw: string, tokens: Record<string, string>, depth = 0): string {
  if (depth > 5) return raw;
  const trimmed = raw.trim();
  // var(--foo, fallback) -> fallback if --foo is not defined in tokens
  const varWithFallback = trimmed.match(/^var\(\s*(--[a-z0-9-]+)\s*,\s*(.+)\)$/i);
  if (varWithFallback) {
    const [, ref, fallback] = varWithFallback;
    if (tokens[ref]) return resolveCssValue(tokens[ref], tokens, depth + 1);
    return resolveCssValue(fallback, tokens, depth + 1);
  }
  const varOnly = trimmed.match(/^var\(\s*(--[a-z0-9-]+)\s*\)$/i);
  if (varOnly && tokens[varOnly[1]]) {
    return resolveCssValue(tokens[varOnly[1]], tokens, depth + 1);
  }
  return trimmed;
}

function parseColor(value: string, backdropRgb?: RgbTuple): RgbTuple {
  const hex = hexToRgb(value);
  if (hex) return hex;

  const rgbaMatch = value.match(/^rgba?\(\s*([\d.]+)\s*,\s*([\d.]+)\s*,\s*([\d.]+)(?:\s*,\s*([\d.]+))?\s*\)$/i);
  if (!rgbaMatch) {
    throw new Error(`Unsupported CSS color format in contrast audit: "${value}"`);
  }
  const r = Number(rgbaMatch[1]);
  const g = Number(rgbaMatch[2]);
  const b = Number(rgbaMatch[3]);
  const a = rgbaMatch[4] !== undefined ? Number(rgbaMatch[4]) : 1;
  if (a >= 1 || !backdropRgb) {
    return [r, g, b];
  }
  // Standard sRGB alpha compositing: out = fg * alpha + bg * (1 - alpha)
  return [
    r * a + backdropRgb[0] * (1 - a),
    g * a + backdropRgb[1] * (1 - a),
    b * a + backdropRgb[2] * (1 - a),
  ];
}

function contrastFromRgb(a: RgbTuple, b: RgbTuple): number {
  const lumA = relativeLuminance(a);
  const lumB = relativeLuminance(b);
  const lighter = Math.max(lumA, lumB);
  const darker = Math.min(lumA, lumB);
  return Math.round(((lighter + 0.05) / (darker + 0.05)) * 100) / 100;
}

interface ContrastPairSpec {
  name: string;
  fg: string;
  bg: string;
  minRatio: number;
  backdrop?: string;
}

const REQUIRED_PAIRS: ContrastPairSpec[] = [
  { name: 'text / bg', fg: '--text', bg: '--bg', minRatio: 4.5 },
  { name: 'text / surface', fg: '--text', bg: '--surface', minRatio: 4.5 },
  { name: 'text-secondary / bg', fg: '--text-secondary', bg: '--bg', minRatio: 4.5 },
  { name: 'text-secondary / surface', fg: '--text-secondary', bg: '--surface', minRatio: 4.5 },
  { name: 'accent / bg', fg: '--accent', bg: '--bg', minRatio: 4.5 },
  { name: 'accent / surface', fg: '--accent', bg: '--surface', minRatio: 4.5 },
  { name: 'accent / accent-bg (on bg)', fg: '--accent', bg: '--accent-bg', backdrop: '--bg', minRatio: 4.5 },
  { name: 'accent / accent-bg (on surface)', fg: '--accent', bg: '--accent-bg', backdrop: '--surface', minRatio: 4.5 },
  { name: 'accent-solid-fg / accent-solid', fg: '--accent-solid-fg', bg: '--accent-solid', minRatio: 4.5 },
  { name: 'accent-solid-fg / accent-solid-hover', fg: '--accent-solid-fg', bg: '--accent-solid-hover', minRatio: 4.5 },
  { name: 'primary-fg / primary', fg: '--primary-fg', bg: '--primary', minRatio: 4.5 },
  { name: 'info / bg (alias of accent)', fg: '--info', bg: '--bg', minRatio: 4.5 },
  { name: 'info / info-bg', fg: '--info', bg: '--info-bg', backdrop: '--bg', minRatio: 4.5 },
  { name: 'success / bg', fg: '--success', bg: '--bg', minRatio: 4.5 },
  { name: 'success / success-bg', fg: '--success', bg: '--success-bg', backdrop: '--bg', minRatio: 4.5 },
  { name: 'warning / bg', fg: '--warning', bg: '--bg', minRatio: 4.5 },
  { name: 'warning / warning-bg', fg: '--warning', bg: '--warning-bg', backdrop: '--bg', minRatio: 4.5 },
  { name: 'danger / bg', fg: '--danger', bg: '--bg', minRatio: 4.5 },
  { name: 'danger / danger-bg', fg: '--danger', bg: '--danger-bg', backdrop: '--bg', minRatio: 4.5 },
  { name: 'danger-fg / danger', fg: '--danger-fg', bg: '--danger', minRatio: 4.5 },
  { name: 'border-strong / bg (UI >= 3:1)', fg: '--border-strong', bg: '--bg', minRatio: 3.0 },
  { name: 'accent focus ring / bg (UI >= 3:1)', fg: '--accent', bg: '--bg', minRatio: 3.0 },
  { name: 'accent focus ring / surface (UI >= 3:1)', fg: '--accent', bg: '--surface', minRatio: 3.0 },
  { name: 'text-disabled / bg (legible >= 2.5:1)', fg: '--text-disabled', bg: '--bg', minRatio: 2.5 },
];

describe('WCAG 2.1 AA contrast gate for index.css design tokens', () => {
  const css = readFileSync(new URL('../index.css', import.meta.url), 'utf8') as string;
  const lightTokens = parseCssBlock(css, /:root\s*\{([\s\S]*?)\}/);
  const darkTokens = parseCssBlock(css, /\.dark\s*\{([\s\S]*?)\}/);

  it('parses both :root (light) and .dark token blocks from index.css', () => {
    expect(Object.keys(lightTokens).length).toBeGreaterThanOrEqual(20);
    expect(Object.keys(darkTokens).length).toBeGreaterThanOrEqual(20);
  });

  for (const [modeName, tokens] of [
    ['Light', lightTokens],
    ['Dark', darkTokens],
  ] as const) {
    it(`meets WCAG contrast thresholds for all ${REQUIRED_PAIRS.length} pairs in ${modeName} mode`, () => {
      const failures: string[] = [];
      for (const pair of REQUIRED_PAIRS) {
        const backdropRgb = pair.backdrop
          ? parseColor(resolveCssValue(tokens[pair.backdrop], tokens))
          : undefined;
        const bgRgb = parseColor(resolveCssValue(tokens[pair.bg], tokens), backdropRgb);
        const fgRgb = parseColor(resolveCssValue(tokens[pair.fg], tokens), bgRgb);
        const ratio = contrastFromRgb(fgRgb, bgRgb);
        if (ratio < pair.minRatio) {
          failures.push(
            `${modeName} | ${pair.name}: ${ratio}:1 < ${pair.minRatio}:1 (fg=${rgbToHex(fgRgb)}, bg=${rgbToHex(bgRgb)})`
          );
        }
      }
      expect(failures, failures.join('\n')).toEqual([]);
    });
  }

  it('keeps dark landing chapters readable in dark mode and distinct from the page behind them', () => {
    const chapter = { ...darkTokens, ...parseCssBlock(css, /html\.dark \.landing-stage-dark\s*\{([\s\S]*?)\}/) };
    const color = (name: string) => parseColor(resolveCssValue(chapter[name], chapter));
    for (const fg of ['--text', '--text-secondary', '--accent', '--neon']) {
      for (const bg of ['--bg', '--surface']) {
        expect(contrastFromRgb(parseColor(resolveCssValue(chapter[fg] ?? lightTokens[fg], chapter)), color(bg)), `${fg} / ${bg}`).toBeGreaterThanOrEqual(4.5);
      }
    }
    expect(rgbToHex(color('--bg'))).not.toBe(rgbToHex(parseColor(darkTokens['--bg'])));
  });
});
