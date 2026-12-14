import { describe, expect, it } from 'vitest';
import { computeScheduledPurgeDate, formatJsonPretty, formatStorageBytes } from './types';

describe('platform shared helpers', () => {
  it('formats storage bytes cleanly in MB and GB', () => {
    expect(formatStorageBytes(512 * 1024 * 1024)).toBe('512.0 MB');
    expect(formatStorageBytes(2 * 1024 * 1024 * 1024)).toBe('2.00 GB');
  });

  it('computes scheduled purge date 30 days after lockedAt', () => {
    const lockedAt = '2026-12-01T00:00:00.000Z';
    const purge = computeScheduledPurgeDate(lockedAt, 30);
    expect(purge?.toISOString()).toBe('2026-12-31T00:00:00.000Z');
    expect(computeScheduledPurgeDate(null)).toBeNull();
  });

  it('pretty-prints valid JSON and falls back cleanly for plain text', () => {
    expect(formatJsonPretty('{"Status":"Suspended"}')).toBe('{\n  "Status": "Suspended"\n}');
    expect(formatJsonPretty('not-json')).toBe('not-json');
    expect(formatJsonPretty(null)).toBe('-');
  });
});
