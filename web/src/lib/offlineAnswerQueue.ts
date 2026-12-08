export interface QueuedAnswerItem {
  questionId: string;
  selectedOptionIds: string[];
  textAnswer: string | null;
}

export interface QueuedAttemptSnapshot {
  attemptId: string;
  answers: QueuedAnswerItem[];
  queuedAt: number;
}

const DB_NAME = 'vinaexam-offline-queue';
const STORE_NAME = 'attempt_answers';
const DB_VERSION = 1;

// In-memory fallback for non-browser environments (Node/Vitest) or restricted private browsing.
const memoryFallback = new Map<string, QueuedAttemptSnapshot>();

function hasIndexedDb(): boolean {
  return typeof indexedDB !== 'undefined' && indexedDB !== null;
}

function openDb(): Promise<IDBDatabase> {
  return new Promise((resolve, reject) => {
    const req = indexedDB.open(DB_NAME, DB_VERSION);
    req.onupgradeneeded = () => {
      const db = req.result;
      if (!db.objectStoreNames.contains(STORE_NAME)) {
        db.createObjectStore(STORE_NAME, { keyPath: 'attemptId' });
      }
    };
    req.onsuccess = () => resolve(req.result);
    req.onerror = () => reject(req.error ?? new Error('Failed to open IndexedDB'));
  });
}

export interface OfflineQueueStore {
  enqueue(snapshot: QueuedAttemptSnapshot): Promise<void>;
  peek(attemptId: string): Promise<QueuedAttemptSnapshot | null>;
  clear(attemptId: string): Promise<void>;
}

export const offlineAnswerQueue: OfflineQueueStore = {
  async enqueue(snapshot: QueuedAttemptSnapshot): Promise<void> {
    if (!hasIndexedDb()) {
      memoryFallback.set(snapshot.attemptId, snapshot);
      return;
    }
    try {
      const db = await openDb();
      await new Promise<void>((resolve, reject) => {
        const tx = db.transaction(STORE_NAME, 'readwrite');
        tx.objectStore(STORE_NAME).put(snapshot);
        tx.oncomplete = () => resolve();
        tx.onerror = () => reject(tx.error);
      });
      db.close();
    } catch {
      memoryFallback.set(snapshot.attemptId, snapshot);
    }
  },

  async peek(attemptId: string): Promise<QueuedAttemptSnapshot | null> {
    if (!hasIndexedDb()) {
      return memoryFallback.get(attemptId) ?? null;
    }
    try {
      const db = await openDb();
      const result = await new Promise<QueuedAttemptSnapshot | null>((resolve, reject) => {
        const tx = db.transaction(STORE_NAME, 'readonly');
        const req = tx.objectStore(STORE_NAME).get(attemptId);
        req.onsuccess = () => resolve((req.result as QueuedAttemptSnapshot | undefined) ?? null);
        req.onerror = () => reject(req.error);
      });
      db.close();
      return result;
    } catch {
      return memoryFallback.get(attemptId) ?? null;
    }
  },

  async clear(attemptId: string): Promise<void> {
    memoryFallback.delete(attemptId);
    if (!hasIndexedDb()) {
      return;
    }
    try {
      const db = await openDb();
      await new Promise<void>((resolve, reject) => {
        const tx = db.transaction(STORE_NAME, 'readwrite');
        tx.objectStore(STORE_NAME).delete(attemptId);
        tx.oncomplete = () => resolve();
        tx.onerror = () => reject(tx.error);
      });
      db.close();
    } catch {
      // Ignore IndexedDB cleanup errors in fallback mode.
    }
  },
};
