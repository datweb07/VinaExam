export type TodoKind = 'Assignment' | 'Exam' | 'Content' | 'Tuition';
export type TodoBucket = 'overdue' | 'today' | 'week' | 'later';

export interface TodoItem {
  kind: TodoKind;
  itemId: string;
  classGroupId?: string | null;
  className?: string | null;
  title: string;
  dueAt?: string | null;
  opensAt?: string | null;
  amount?: number | null;
  isOverdue: boolean;
}

/** "This week" means the next seven days, so Sunday evening does not hide Monday's work. */
export function bucketOf(item: Pick<TodoItem, 'dueAt' | 'isOverdue'>, now: Date): TodoBucket {
  if (item.isOverdue) return 'overdue';
  if (!item.dueAt) return 'later';
  const due = new Date(item.dueAt);
  const midnight = (days: number) => new Date(now.getFullYear(), now.getMonth(), now.getDate() + days);
  if (due < midnight(1)) return 'today';
  return due < midnight(8) ? 'week' : 'later';
}
