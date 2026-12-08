import {
  offlineAnswerQueue,
  type OfflineQueueStore,
  type QueuedAnswerItem,
} from '../lib/offlineAnswerQueue';

export type AutosaveSyncState = 'idle' | 'saving' | 'saved' | 'offline';

export interface AutosaveTransport {
  saveAnswers(attemptId: string, answers: QueuedAnswerItem[]): Promise<{ remainingSeconds: number }>;
}

export interface AutosaveControllerOptions {
  attemptId: string;
  transport: AutosaveTransport;
  queue?: OfflineQueueStore;
  isOnline?: () => boolean;
  onServerTimeSync?: (remainingSeconds: number) => void;
  onStateChange?: (state: AutosaveSyncState, pendingCount: number, error?: string | null) => void;
}

/**
 * Framework-agnostic autosave controller backed by an IndexedDB offline queue.
 * Guarantees answers are persisted locally when offline and flushed automatically on reconnect,
 * while always treating server-returned <c>remainingSeconds</c> as the single source of truth.
 */
export class ExamAutosaveController {
  private readonly attemptId: string;
  private readonly transport: AutosaveTransport;
  private readonly queue: OfflineQueueStore;
  private readonly isOnline: () => boolean;
  private readonly onServerTimeSync?: (remainingSeconds: number) => void;
  private readonly onStateChange?: (state: AutosaveSyncState, pendingCount: number, error?: string | null) => void;
  private inFlight = false;
  private dirtyWhileInFlight = false;
  private latestAnswers: QueuedAnswerItem[] = [];

  constructor(opts: AutosaveControllerOptions) {
    this.attemptId = opts.attemptId;
    this.transport = opts.transport;
    this.queue = opts.queue ?? offlineAnswerQueue;
    this.isOnline = opts.isOnline ?? (() => (typeof navigator === 'undefined' ? true : navigator.onLine));
    this.onServerTimeSync = opts.onServerTimeSync;
    this.onStateChange = opts.onStateChange;
  }

  public async enqueueAndSync(answers: QueuedAnswerItem[]): Promise<boolean> {
    this.latestAnswers = answers;
    await this.queue.enqueue({
      attemptId: this.attemptId,
      answers,
      queuedAt: Date.now(),
    });

    if (!this.isOnline()) {
      this.onStateChange?.('offline', answers.length, null);
      return false;
    }

    return this.flush();
  }

  public async flush(): Promise<boolean> {
    if (this.inFlight) {
      this.dirtyWhileInFlight = true;
      return false;
    }

    const pending = await this.queue.peek(this.attemptId);
    const payload = pending?.answers ?? this.latestAnswers;
    if (payload.length === 0) {
      return true;
    }

    if (!this.isOnline()) {
      this.onStateChange?.('offline', payload.length, null);
      return false;
    }

    this.inFlight = true;
    this.dirtyWhileInFlight = false;
    this.onStateChange?.('saving', payload.length, null);

    try {
      const res = await this.transport.saveAnswers(this.attemptId, payload);
      this.onServerTimeSync?.(res.remainingSeconds);

      // Only clear the queue if no newer answers arrived while the request was in flight.
      if (!this.dirtyWhileInFlight) {
        await this.queue.clear(this.attemptId);
        this.onStateChange?.('saved', 0, null);
      }
      return true;
    } catch (err) {
      const message = err instanceof Error ? err.message : 'Network error';
      this.onStateChange?.('offline', payload.length, this.isOnline() ? message : null);
      return false;
    } finally {
      this.inFlight = false;
      if (this.dirtyWhileInFlight && this.isOnline()) {
        this.dirtyWhileInFlight = false;
        void this.flush();
      }
    }
  }

  public async getPendingSnapshot(): Promise<QueuedAnswerItem[] | null> {
    const snap = await this.queue.peek(this.attemptId);
    return snap?.answers ?? null;
  }
}
