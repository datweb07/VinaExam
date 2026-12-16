// ADR-060: IndexedDB offline queue for Teacher Attendance submissions.
// Queues attendance batches when the device is offline or encounters a network error,
// and replays them FIFO via PUT /classes/sessions/{id}/attendance when connectivity returns.

export interface QueuedAttendanceItem {
  id: string;
  sessionId: string;
  sessionLabel: string;
  entries: Array<{ studentId: string; status: string; note?: string | null }>;
  lateEditReason?: string;
  queuedAt: string;
}

const DB_NAME = 'vinaexam_offline_v1';
const STORE_NAME = 'attendance_queue';

function openDb(): Promise<IDBDatabase> {
  return new Promise((resolve, reject) => {
    if (typeof indexedDB === 'undefined') {
      reject(new Error('IndexedDB is not available in this browser.'));
      return;
    }
    const req = indexedDB.open(DB_NAME, 1);
    req.onupgradeneeded = () => {
      const db = req.result;
      if (!db.objectStoreNames.contains(STORE_NAME)) {
        db.createObjectStore(STORE_NAME, { keyPath: 'id' });
      }
    };
    req.onsuccess = () => resolve(req.result);
    req.onerror = () => reject(req.error ?? new Error('Failed to open IndexedDB.'));
  });
}

export async function enqueueOfflineAttendance(item: Omit<QueuedAttendanceItem, 'id' | 'queuedAt'>): Promise<QueuedAttendanceItem> {
  const db = await openDb();
  const full: QueuedAttendanceItem = {
    ...item,
    id: `${item.sessionId}-${Date.now()}`,
    queuedAt: new Date().toISOString(),
  };
  return new Promise((resolve, reject) => {
    const tx = db.transaction(STORE_NAME, 'readwrite');
    tx.objectStore(STORE_NAME).put(full);
    tx.oncomplete = () => resolve(full);
    tx.onerror = () => reject(tx.error ?? new Error('Failed to queue offline attendance.'));
  });
}

export async function listQueuedOfflineAttendance(): Promise<QueuedAttendanceItem[]> {
  try {
    const db = await openDb();
    return await new Promise((resolve, reject) => {
      const tx = db.transaction(STORE_NAME, 'readonly');
      const req = tx.objectStore(STORE_NAME).getAll();
      req.onsuccess = () => {
        const items = (req.result as QueuedAttendanceItem[] | undefined) ?? [];
        items.sort((a, b) => a.queuedAt.localeCompare(b.queuedAt));
        resolve(items);
      };
      req.onerror = () => reject(req.error ?? new Error('Failed to read offline queue.'));
    });
  } catch {
    return [];
  }
}

export async function removeQueuedOfflineAttendance(id: string): Promise<void> {
  const db = await openDb();
  return new Promise((resolve, reject) => {
    const tx = db.transaction(STORE_NAME, 'readwrite');
    tx.objectStore(STORE_NAME).delete(id);
    tx.oncomplete = () => resolve();
    tx.onerror = () => reject(tx.error ?? new Error('Failed to remove queued item.'));
  });
}

export async function syncQueuedOfflineAttendance(
  submitFn: (item: QueuedAttendanceItem) => Promise<void>
): Promise<{ synced: number; failed: number }> {
  const items = await listQueuedOfflineAttendance();
  let synced = 0;
  let failed = 0;

  for (const item of items) {
    try {
      await submitFn(item);
      await removeQueuedOfflineAttendance(item.id);
      synced += 1;
    } catch {
      failed += 1;
    }
  }

  return { synced, failed };
}
