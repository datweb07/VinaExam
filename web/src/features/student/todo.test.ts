import { describe, expect, it } from 'vitest';
import { bucketOf } from './todo';

const now = new Date(2026, 0, 11, 20, 0); // a Sunday evening
const due = (day: number, hour = 9) => ({ dueAt: new Date(2026, 0, day, hour).toISOString(), isOverdue: false });

describe('bucketOf', () => {
  it('sorts work by how soon it is due', () => {
    expect(bucketOf({ ...due(10), isOverdue: true }, now)).toBe('overdue');
    expect(bucketOf(due(11, 23), now)).toBe('today');
    expect(bucketOf(due(12), now)).toBe('week');
    expect(bucketOf(due(18, 23), now)).toBe('week');
    expect(bucketOf(due(19), now)).toBe('later');
    expect(bucketOf({ dueAt: null, isOverdue: false }, now)).toBe('later');
  });
});
