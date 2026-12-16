import { describe, expect, it } from 'vitest';
import {
  buildStudentOfflineKey,
  clearAllStudentOfflineCaches,
  readStudentOfflineCache,
  saveStudentOfflineCache,
} from './studentOfflineCache';

function createMemoryStorage(): Storage {
  const map = new Map<string, string>();
  return {
    get length() {
      return map.size;
    },
    clear: () => map.clear(),
    getItem: (key: string) => map.get(key) ?? null,
    key: (index: number) => Array.from(map.keys())[index] ?? null,
    removeItem: (key: string) => {
      map.delete(key);
    },
    setItem: (key: string, value: string) => {
      map.set(key, value);
    },
  };
}

describe('studentOfflineCache (ADR-064)', () => {
  it('scopes schedule and materials caches strictly by tenantId and userId', () => {
    const storage = createMemoryStorage();
    saveStudentOfflineCache('tenant-a', 'user-1', 'schedule', [{ id: 's1' }], storage);
    saveStudentOfflineCache('tenant-a', 'user-2', 'schedule', [{ id: 's2' }], storage);
    saveStudentOfflineCache('tenant-b', 'user-1', 'materials', [{ id: 'm1' }], storage);

    const u1 = readStudentOfflineCache<Array<{ id: string }>>('tenant-a', 'user-1', 'schedule', storage);
    const u2 = readStudentOfflineCache<Array<{ id: string }>>('tenant-a', 'user-2', 'schedule', storage);
    const crossTenant = readStudentOfflineCache<Array<{ id: string }>>('tenant-b', 'user-1', 'schedule', storage);

    expect(u1?.data).toEqual([{ id: 's1' }]);
    expect(u2?.data).toEqual([{ id: 's2' }]);
    expect(crossTenant).toBeNull();
    expect(buildStudentOfflineKey('tenant-a', undefined, 'schedule')).toBeNull();
  });

  it('wipes all student offline caches on logout without touching unrelated keys', () => {
    const storage = createMemoryStorage();
    storage.setItem('vinaexam_theme', 'dark');
    saveStudentOfflineCache('tenant-a', 'user-1', 'schedule', [{ id: 's1' }], storage);
    saveStudentOfflineCache('tenant-a', 'user-1', 'materials', [{ id: 'm1' }], storage);

    clearAllStudentOfflineCaches(storage);

    expect(readStudentOfflineCache('tenant-a', 'user-1', 'schedule', storage)).toBeNull();
    expect(readStudentOfflineCache('tenant-a', 'user-1', 'materials', storage)).toBeNull();
    expect(storage.getItem('vinaexam_theme')).toBe('dark');
  });
});
