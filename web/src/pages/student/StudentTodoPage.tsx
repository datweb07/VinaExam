import { useQuery } from '@tanstack/react-query';
import { BookOpen, ClipboardCheck, ClipboardList, Receipt, type LucideIcon } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Badge, Card, Chip } from '../../components/ui';
import { PageHeader, QueryView, useFormat } from '../../features/center/shared';
import { bucketOf, type TodoBucket, type TodoItem, type TodoKind } from '../../features/student/todo';
import { useLocale } from '../../i18n/useLocale';
import { api } from '../../lib/api';

const ICONS: Record<TodoKind, LucideIcon> = { Assignment: ClipboardList, Exam: ClipboardCheck, Content: BookOpen, Tuition: Receipt };
const BUCKETS: TodoBucket[] = ['overdue', 'today', 'week', 'later'];

export function StudentTodoPage() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const { money, dateTime } = useFormat();
  const [filter, setFilter] = useState<TodoBucket | 'all'>('all');
  const query = useQuery({ queryKey: ['student-todo'], queryFn: async () => (await api.get<TodoItem[]>('/students/me/todo')).data });
  const groups = useMemo(() => {
    const now = new Date();
    return Object.fromEntries(BUCKETS.map((b) => [b, (query.data ?? []).filter((i) => bucketOf(i, now) === b)])) as Record<TodoBucket, TodoItem[]>;
  }, [query.data]);

  const linkOf = (item: TodoItem) =>
    to(
      item.kind === 'Assignment' ? `/student/assignments?assignmentId=${item.itemId}`
        : item.kind === 'Exam' ? `/student/exams/${item.itemId}/prepare`
        : item.kind === 'Tuition' ? '/student/invoices'
        : `/classes/${item.classGroupId}?item=${item.itemId}`
    );

  return (
    <div className="space-y-6">
      <PageHeader home="/student" title={t('todo.title')} subtitle={t('todo.subtitle')} />
      <QueryView query={query} isEmpty={(d) => d.length === 0} emptyTitle={t('todo.empty')} emptyDescription={t('todo.emptyHint')}>
        {(items) => (
          <>
            <div className="flex flex-wrap gap-1.5" role="group" aria-label={t('todo.filter')}>
              <Chip label={`${t('todo.all')} (${items.length})`} selected={filter === 'all'} onClick={() => setFilter('all')} />
              {BUCKETS.map((b) => (
                <Chip key={b} label={`${t(`todo.buckets.${b}`)} (${groups[b].length})`} selected={filter === b} onClick={() => setFilter(b)} />
              ))}
            </div>
            {filter !== 'all' && groups[filter].length === 0 && <p className="text-ds-sm text-fg-secondary">{t('todo.noneHere')}</p>}
            {BUCKETS.filter((b) => (filter === 'all' || filter === b) && groups[b].length > 0).map((b) => (
              <section key={b} className="space-y-2">
                <h2 className="text-ds-base font-semibold text-fg">{t(`todo.buckets.${b}`)}</h2>
                <Card padding="none">
                  <ul className="divide-y divide-border-subtle">
                    {groups[b].map((item) => {
                      const Icon = ICONS[item.kind];
                      return (
                        <li key={`${item.kind}-${item.itemId}`}>
                          <Link to={linkOf(item)} className="flex items-center gap-3 px-4 py-3 hover:bg-surface-hover">
                            <Icon className="h-5 w-5 shrink-0 text-fg-secondary" aria-hidden="true" />
                            <span className="min-w-0 flex-1">
                              <span className="block break-words text-ds-sm font-medium text-fg">{item.title}</span>
                              <span className="text-ds-xs text-fg-secondary">
                                {[t(`todo.kinds.${item.kind}`), item.className, item.amount != null ? money(item.amount) : null].filter(Boolean).join(', ')}
                              </span>
                            </span>
                            <span className="shrink-0 text-right text-ds-xs text-fg-secondary">
                              {item.isOverdue ? <Badge tone="danger">{t('todo.buckets.overdue')}</Badge> : null}
                              <span className="block tabular-nums">
                                {item.opensAt ? t('todo.opens', { time: dateTime(item.opensAt) }) : item.dueAt ? dateTime(item.dueAt) : t('todo.noDeadline')}
                              </span>
                            </span>
                          </Link>
                        </li>
                      );
                    })}
                  </ul>
                </Card>
              </section>
            ))}
          </>
        )}
      </QueryView>
    </div>
  );
}
