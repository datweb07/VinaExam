import { describe, expect, it, vi } from 'vitest';
import { ExamAutosaveController, type AutosaveSyncState } from './useExamAutosave';
import type { OfflineQueueStore, QueuedAttemptSnapshot } from '../lib/offlineAnswerQueue';

function createInMemoryQueue(): OfflineQueueStore {
  const store = new Map<string, QueuedAttemptSnapshot>();
  return {
    async enqueue(snapshot) {
      store.set(snapshot.attemptId, snapshot);
    },
    async peek(attemptId) {
      return store.get(attemptId) ?? null;
    },
    async clear(attemptId) {
      store.delete(attemptId);
    },
  };
}

describe('ExamAutosaveController (Offline IndexedDB Queue + Server Time Sync)', () => {
  it('queues answers locally when offline and flushes automatically when back online', async () => {
    let online = false;
    const queue = createInMemoryQueue();
    const states: AutosaveSyncState[] = [];
    const syncedSeconds: number[] = [];

    const saveAnswers = vi.fn(async () => ({ remainingSeconds: 842 }));
    const controller = new ExamAutosaveController({
      attemptId: 'att-1',
      transport: { saveAnswers },
      queue,
      isOnline: () => online,
      onServerTimeSync: (sec) => syncedSeconds.push(sec),
      onStateChange: (st) => states.push(st),
    });

    const payload = [{ questionId: 'q-1', selectedOptionIds: ['opt-a'], textAnswer: null }];
    const savedWhileOffline = await controller.enqueueAndSync(payload);

    expect(savedWhileOffline).toBe(false);
    expect(saveAnswers).not.toHaveBeenCalled();
    expect(states).toContain('offline');
    expect(await controller.getPendingSnapshot()).toEqual(payload);

    // Network comes back online -> flush sends queued answers and clears queue.
    online = true;
    const flushed = await controller.flush();

    expect(flushed).toBe(true);
    expect(saveAnswers).toHaveBeenCalledTimes(1);
    expect(saveAnswers).toHaveBeenCalledWith('att-1', payload);
    expect(syncedSeconds).toEqual([842]);
    expect(states.at(-1)).toBe('saved');
    expect(await controller.getPendingSnapshot()).toBeNull();
  });

  it('retains queued answers when network request fails and succeeds on subsequent retry', async () => {
    const queue = createInMemoryQueue();
    const saveAnswers = vi
      .fn()
      .mockRejectedValueOnce(new Error('Network timeout'))
      .mockResolvedValueOnce({ remainingSeconds: 510 });

    const synced: number[] = [];
    const controller = new ExamAutosaveController({
      attemptId: 'att-2',
      transport: { saveAnswers },
      queue,
      isOnline: () => true,
      onServerTimeSync: (sec) => synced.push(sec),
    });

    const payload = [{ questionId: 'q-9', selectedOptionIds: [], textAnswer: 'My essay' }];
    expect(await controller.enqueueAndSync(payload)).toBe(false);
    // Queue must still hold the unsynced snapshot after transport failure.
    expect(await controller.getPendingSnapshot()).toEqual(payload);

    // Retry flush succeeds and clears queue + updates server clock.
    expect(await controller.flush()).toBe(true);
    expect(synced).toEqual([510]);
    expect(await controller.getPendingSnapshot()).toBeNull();
  });
});
