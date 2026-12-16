import type { ClassSessionDto, StudentMaterialItemDto } from './types';

/**
 * ADR-064: Safe offline read-only cache for non-sensitive student views ONLY:
 * - Class schedule (ClassSessionDto[])
 * - Viewed learning materials list (StudentMaterialItemDto[])
 *
 * Hard rule: NEVER store tokens, exam papers, answer keys, or grades here.
 * All entries are scoped by tenantId + userId and wiped automatically on logout.
 */

const KEY_PREFIX = 'vinaexam_student_offline_v1:';

export type StudentOfflineKind = 'schedule' | 'materials';

export interface OfflineCacheEnvelope<T> {
  savedAt: string;
  data: T;
}

export function buildStudentOfflineKey(
  tenantId: string | null | undefined,
  userId: string | null | undefined,
  kind: StudentOfflineKind
): string | null {
  if (!userId) return null;
  const safeTenant = tenantId?.trim() || 'default';
  return `${KEY_PREFIX}${safeTenant}:${userId}:${kind}`;
}

export function saveStudentOfflineCache<T>(
  tenantId: string | null | undefined,
  userId: string | null | undefined,
  kind: StudentOfflineKind,
  data: T,
  storage: Storage | null = typeof localStorage !== 'undefined' ? localStorage : null
): void {
  const key = buildStudentOfflineKey(tenantId, userId, kind);
  if (!key || !storage) return;
  try {
    const envelope: OfflineCacheEnvelope<T> = {
      savedAt: new Date().toISOString(),
      data,
    };
    storage.setItem(key, JSON.stringify(envelope));
  } catch {
    // Ignore storage quota errors
  }
}

export function readStudentOfflineCache<T>(
  tenantId: string | null | undefined,
  userId: string | null | undefined,
  kind: StudentOfflineKind,
  storage: Storage | null = typeof localStorage !== 'undefined' ? localStorage : null
): OfflineCacheEnvelope<T> | null {
  const key = buildStudentOfflineKey(tenantId, userId, kind);
  if (!key || !storage) return null;
  try {
    const raw = storage.getItem(key);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as Partial<OfflineCacheEnvelope<T>>;
    if (!parsed || typeof parsed.savedAt !== 'string' || parsed.data === undefined) {
      return null;
    }
    return { savedAt: parsed.savedAt, data: parsed.data };
  } catch {
    return null;
  }
}

export function clearAllStudentOfflineCaches(
  storage: Storage | null = typeof localStorage !== 'undefined' ? localStorage : null
): void {
  if (!storage) return;
  try {
    const keysToRemove: string[] = [];
    for (let i = 0; i < storage.length; i++) {
      const k = storage.key(i);
      if (k && k.startsWith(KEY_PREFIX)) {
        keysToRemove.push(k);
      }
    }
    for (const k of keysToRemove) {
      storage.removeItem(k);
    }
  } catch {
    // Ignore storage errors
  }
}

export type CachedStudentSchedule = OfflineCacheEnvelope<ClassSessionDto[]>;
export type CachedStudentMaterials = OfflineCacheEnvelope<StudentMaterialItemDto[]>;
