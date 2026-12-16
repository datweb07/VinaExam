import { describe, expect, it } from 'vitest';
import en from '../messages/en.json';
import vi from '../messages/vi.json';

function flattenKeys(obj: Record<string, unknown>, prefix = ''): string[] {
  const keys: string[] = [];
  for (const [key, value] of Object.entries(obj)) {
    const fullKey = prefix ? `${prefix}.${key}` : key;
    if (value && typeof value === 'object' && !Array.isArray(value)) {
      keys.push(...flattenKeys(value as Record<string, unknown>, fullKey));
    } else {
      keys.push(fullKey);
    }
  }
  return keys.sort();
}

describe('i18n locale parity (vi.json <-> en.json)', () => {
  it('has identical translation key sets in vi.json and en.json', () => {
    const viKeys = flattenKeys(vi as Record<string, unknown>);
    const enKeys = flattenKeys(en as Record<string, unknown>);

    const viSet = new Set(viKeys);
    const enSet = new Set(enKeys);

    const missingInEn = viKeys.filter((k) => !enSet.has(k));
    const missingInVi = enKeys.filter((k) => !viSet.has(k));

    expect(missingInEn, `Missing keys in en.json: ${missingInEn.join(', ')}`).toEqual([]);
    expect(missingInVi, `Missing keys in vi.json: ${missingInVi.join(', ')}`).toEqual([]);
  });
});
