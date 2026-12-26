import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowRight, EyeOff, LayoutGrid, List, MoreVertical, Pin, Search } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Badge, Button, CardSkeleton, Chip, DropdownMenu, EmptyState, ErrorState, IconButton, Input, Progress, Select, useToast } from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import { cn } from '../../lib/cn';
import { CourseCover } from './CourseCover';
import { filterCourses, type CourseFilter, type CourseSort } from './courseList';
import type { CourseCard } from './types';

const VIEW_KEY = 'vinaexam_courses_view';

export function CourseCards({ studentId }: { studentId?: string }) {
  const { t } = useTranslation();
  const { to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const isParent = Boolean(studentId);
  const [search, setSearch] = useState('');
  const [filter, setFilter] = useState<CourseFilter>('active');
  const [sort, setSort] = useState<CourseSort>('recent');
  const [isList, setIsList] = useState(() => localStorage.getItem(VIEW_KEY) === 'list');
  const query = useQuery({
    queryKey: ['my-courses', studentId ?? 'me'],
    queryFn: async () => (await api.get<CourseCard[]>('/my-courses', { params: studentId ? { studentId } : {} })).data,
  });
  const courses = useMemo(() => filterCourses(query.data ?? [], { search, filter, sort }), [query.data, search, filter, sort]);
  const preference = useMutation({
    mutationFn: async (c: { id: string; isPinned: boolean; isHidden: boolean }) =>
      api.put(`/my-courses/${c.id}/preference`, { isPinned: c.isPinned, isHidden: c.isHidden }),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['my-courses'] }),
    onError: (error) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(error) }),
  });

  const linkOf = (c: CourseCard) => to(isParent ? `/parent/courses/${studentId}/${c.classGroupId}` : `/classes/${c.classGroupId}`);
  const switchView = (list: boolean) => {
    setIsList(list);
    localStorage.setItem(VIEW_KEY, list ? 'list' : 'grid');
  };

  return (
    <div className="space-y-5">
      {!isParent && (
        <div>
          <h1 className="text-ds-xl font-semibold text-fg">{t('course.my.title')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('course.my.subtitle')}</p>
        </div>
      )}
      <div className="flex flex-wrap items-end gap-3">
        <div className="w-full sm:w-64">
          <Input aria-label={t('course.my.search')} placeholder={t('course.my.search')} value={search} leftIcon={<Search className="h-4 w-4" />} onChange={(e) => setSearch(e.target.value)} />
        </div>
        <div className="flex flex-wrap gap-1.5 pb-1">
          {(['active', 'finished', ...(isParent ? [] : ['hidden'])] as CourseFilter[]).map((f) => (
            <Chip key={f} label={t(`course.my.filter.${f}`)} selected={filter === f} onClick={() => setFilter(f)} />
          ))}
        </div>
        <div className="flex items-end gap-2 sm:ml-auto">
          <Select
            className="w-44"
            value={sort}
            onValueChange={(v) => setSort(v as CourseSort)}
            options={(['recent', 'name', 'progress'] as const).map((v) => ({ value: v, label: t(`course.my.sort.${v}`) }))}
          />
          <IconButton variant="bordered" aria-label={t('course.my.grid')} aria-pressed={!isList} onClick={() => switchView(false)}><LayoutGrid className="h-4 w-4" aria-hidden="true" /></IconButton>
          <IconButton variant="bordered" aria-label={t('course.my.list')} aria-pressed={isList} onClick={() => switchView(true)}><List className="h-4 w-4" aria-hidden="true" /></IconButton>
        </div>
      </div>

      {query.isLoading ? (
        <CardSkeleton rows={5} />
      ) : query.isError ? (
        <ErrorState title={t('common.somethingWentWrong')} description={extractErrorMessage(query.error)} onRetry={() => void query.refetch()} retryLabel={t('common.retry')} />
      ) : courses.length === 0 ? (
        <EmptyState title={query.data?.length ? t('course.my.noMatch') : t('course.my.empty')} description={query.data?.length ? undefined : t(isParent ? 'course.my.emptyParent' : 'course.my.emptyHint')} />
      ) : (
        <ul className={cn(isList ? 'space-y-2' : 'grid gap-4 sm:grid-cols-2 xl:grid-cols-3')}>
          {courses.map((c) => (
            <li key={c.classGroupId} className={cn('relative overflow-hidden rounded-card border border-border bg-bg transition-colors focus-within:border-accent hover:border-border-strong', isList && 'flex items-stretch')}>
              <CourseCover seed={c.classGroupId} className={isList ? 'w-20 shrink-0 sm:w-32' : 'h-28 w-full'} />
              <div className="min-w-0 flex-1 space-y-2 p-4">
                <div className="flex items-start gap-2">
                  <div className="min-w-0 flex-1">
                    <p className="truncate text-ds-xs text-fg-secondary">{c.courseName}</p>
                    <h2 className="text-ds-base font-semibold text-fg">
                      <Link to={linkOf(c)} className="outline-none after:absolute after:inset-0">{c.className}</Link>
                    </h2>
                    <p className="truncate text-ds-xs text-fg-secondary">{[c.classCode, c.teacherName].filter(Boolean).join(' · ')}</p>
                  </div>
                  {!isParent && (
                    <div className="relative z-10">
                      <DropdownMenu
                        trigger={<IconButton size="sm" aria-label={t('course.my.menu', { name: c.className })}><MoreVertical className="h-4 w-4" aria-hidden="true" /></IconButton>}
                        items={[
                          { label: t(c.isPinned ? 'course.my.unpin' : 'course.my.pin'), icon: <Pin className="h-4 w-4" />, onSelect: () => preference.mutate({ id: c.classGroupId, isPinned: !c.isPinned, isHidden: c.isHidden }) },
                          { label: t(c.isHidden ? 'course.my.unhide' : 'course.my.hide'), icon: <EyeOff className="h-4 w-4" />, onSelect: () => preference.mutate({ id: c.classGroupId, isPinned: c.isPinned, isHidden: !c.isHidden }) },
                        ]}
                      />
                    </div>
                  )}
                </div>
                <div className="flex flex-wrap gap-1.5 empty:hidden">
                  {c.isPinned && <Badge tone="accent" icon={<Pin className="h-3 w-3" />}>{t('course.my.pinned')}</Badge>}
                  {c.isFinished && <Badge tone="success">{t('course.my.finished')}</Badge>}
                </div>
                {c.trackedCount > 0 ? (
                  <div className="space-y-1">
                    <Progress value={c.progressPercent} tone={c.progressPercent === 100 ? 'success' : 'default'} />
                    <p className="text-ds-xs tabular-nums text-fg-secondary">
                      {t('course.progressSummary', { completed: c.completedCount, total: c.trackedCount, percent: c.progressPercent })}
                    </p>
                  </div>
                ) : (
                  <p className="text-ds-xs text-fg-secondary">{t('course.my.noTracked')}</p>
                )}
                {!isParent && c.nextItemId && (
                  <Link to={`${linkOf(c)}?item=${c.nextItemId}`} className="relative z-10 inline-flex max-w-full items-center gap-1.5 text-ds-sm font-medium text-accent hover:underline">
                    <span className="truncate">{t('course.my.next', { title: c.nextItemTitle ?? '' })}</span>
                    <ArrowRight className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                  </Link>
                )}
              </div>
            </li>
          ))}
        </ul>
      )}
      {!isParent && query.data?.length === 0 && (
        <Link to={to('/student/schedule')}><Button variant="secondary">{t('course.my.openSchedule')}</Button></Link>
      )}
    </div>
  );
}
