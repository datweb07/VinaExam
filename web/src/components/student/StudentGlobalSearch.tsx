import { useQuery } from '@tanstack/react-query';
import {
  Bell,
  BookOpen,
  ClipboardCheck,
  ClipboardList,
  CreditCard,
  FileText,
  Search,
} from 'lucide-react';
import { KeyboardEvent as ReactKeyboardEvent, useEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router-dom';
import { useLocale } from '../../i18n/useLocale';
import { api } from '../../lib/api';
import type { StudentGlobalSearchResultDto, StudentSearchHitDto } from '../../lib/types';
import { Dialog, IconButton } from '../ui';

interface GroupDef {
  key: keyof Pick<
    StudentGlobalSearchResultDto,
    'classes' | 'assignments' | 'materials' | 'exams' | 'notifications' | 'invoices'
  >;
  labelKey: string;
  icon: JSX.Element;
}

const GROUPS: GroupDef[] = [
  { key: 'classes', labelKey: 'studentSearch.groups.classes', icon: <BookOpen className="h-3.5 w-3.5" aria-hidden="true" /> },
  { key: 'assignments', labelKey: 'studentSearch.groups.assignments', icon: <ClipboardList className="h-3.5 w-3.5" aria-hidden="true" /> },
  { key: 'materials', labelKey: 'studentSearch.groups.materials', icon: <FileText className="h-3.5 w-3.5" aria-hidden="true" /> },
  { key: 'exams', labelKey: 'studentSearch.groups.exams', icon: <ClipboardCheck className="h-3.5 w-3.5" aria-hidden="true" /> },
  { key: 'notifications', labelKey: 'studentSearch.groups.notifications', icon: <Bell className="h-3.5 w-3.5" aria-hidden="true" /> },
  { key: 'invoices', labelKey: 'studentSearch.groups.invoices', icon: <CreditCard className="h-3.5 w-3.5" aria-hidden="true" /> },
];

export function StudentGlobalSearch() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const navigate = useNavigate();

  const [open, setOpen] = useState(false);
  const [rawQuery, setRawQuery] = useState('');
  const [debouncedQuery, setDebouncedQuery] = useState('');
  const [activeIndex, setActiveIndex] = useState(0);
  const inputRef = useRef<HTMLInputElement>(null);

  // Global Ctrl/Cmd+K shortcut
  useEffect(() => {
    function onKeyDown(e: KeyboardEvent) {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setOpen((prev) => !prev);
      }
    }
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, []);

  // Focus input when opened
  useEffect(() => {
    if (!open) return;
    setActiveIndex(0);
    const id = window.setTimeout(() => inputRef.current?.focus(), 30);
    return () => window.clearTimeout(id);
  }, [open]);

  // 250ms debounce
  useEffect(() => {
    const timer = window.setTimeout(() => {
      setDebouncedQuery(rawQuery.trim());
    }, 250);
    return () => window.clearTimeout(timer);
  }, [rawQuery]);

  const searchQuery = useQuery({
    queryKey: ['student-global-search', debouncedQuery],
    enabled: open && debouncedQuery.length >= 2,
    queryFn: async () =>
      (
        await api.get<StudentGlobalSearchResultDto>(
          `/students/me/search?q=${encodeURIComponent(debouncedQuery)}&limitPerGroup=5`
        )
      ).data,
    staleTime: 15_000,
  });

  const flatHits = useMemo<StudentSearchHitDto[]>(() => {
    const data = searchQuery.data;
    if (!data) return [];
    return [
      ...data.classes,
      ...data.assignments,
      ...data.materials,
      ...data.exams,
      ...data.notifications,
      ...data.invoices,
    ];
  }, [searchQuery.data]);

  useEffect(() => {
    setActiveIndex(0);
  }, [debouncedQuery, flatHits.length]);

  function selectHit(hit: StudentSearchHitDto) {
    setOpen(false);
    setRawQuery('');
    const target = hit.linkUrl.startsWith('/') ? to(hit.linkUrl) : hit.linkUrl;
    navigate(target);
  }

  function handleInputKeyDown(e: ReactKeyboardEvent<HTMLInputElement>) {
    if (e.key === 'Escape') {
      setOpen(false);
      return;
    }
    if (flatHits.length === 0) return;

    if (e.key === 'ArrowDown') {
      e.preventDefault();
      setActiveIndex((prev) => (prev + 1) % flatHits.length);
    } else if (e.key === 'ArrowUp') {
      e.preventDefault();
      setActiveIndex((prev) => (prev - 1 + flatHits.length) % flatHits.length);
    } else if (e.key === 'Enter') {
      e.preventDefault();
      const target = flatHits[activeIndex];
      if (target) selectHit(target);
    }
  }

  return (
    <>
      {/* Desktop Trigger Pill */}
      <button
        type="button"
        onClick={() => setOpen(true)}
        aria-label={t('studentSearch.triggerLabel')}
        className="hidden md:flex flex-1 max-w-md mx-4 h-9 items-center justify-between gap-2 rounded-pill border border-border bg-surface px-3.5 text-ds-sm text-fg-secondary transition-colors hover:border-accent hover:text-fg"
      >
        <span className="inline-flex items-center gap-2 truncate">
          <Search className="h-4 w-4 shrink-0" aria-hidden="true" />
          <span className="truncate">{t('studentSearch.placeholder')}</span>
        </span>
        <kbd className="shrink-0 rounded border border-border-subtle bg-bg px-1.5 py-0.5 font-mono text-[10px] text-fg-secondary">
          Ctrl K
        </kbd>
      </button>

      {/* Mobile Trigger Icon (375px safe) */}
      <div className="md:hidden">
        <IconButton
          aria-label={t('studentSearch.triggerLabel')}
          onClick={() => setOpen(true)}
        >
          <Search className="h-5 w-5" aria-hidden="true" />
        </IconButton>
      </div>

      {/* Global Search Modal */}
      <Dialog
        open={open}
        onOpenChange={setOpen}
        title={t('studentSearch.modalTitle')}
        size="lg"
      >
        <div className="space-y-4">
          <div className="relative">
            <Search
              className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-fg-secondary"
              aria-hidden="true"
            />
            <input
              ref={inputRef}
              type="search"
              value={rawQuery}
              onChange={(e) => setRawQuery(e.target.value)}
              onKeyDown={handleInputKeyDown}
              placeholder={t('studentSearch.inputPlaceholder')}
              aria-label={t('studentSearch.inputPlaceholder')}
              className="h-10 w-full rounded-control border border-border bg-bg pl-9 pr-3 text-ds-sm text-fg placeholder:text-fg-disabled focus:border-accent focus:outline-none"
            />
          </div>

          <div className="max-h-[60vh] overflow-y-auto space-y-4">
            {debouncedQuery.length < 2 ? (
              <p className="py-6 text-center text-ds-xs text-fg-secondary">
                {t('studentSearch.minCharsHint')}
              </p>
            ) : searchQuery.isLoading ? (
              <p className="py-6 text-center text-ds-xs text-fg-secondary">
                {t('studentSearch.searching')}
              </p>
            ) : !searchQuery.data || searchQuery.data.totalHits === 0 ? (
              <p className="py-6 text-center text-ds-xs text-fg-secondary">
                {t('studentSearch.noResults', { query: debouncedQuery })}
              </p>
            ) : (
              (() => {
                let runningIdx = 0;
                return GROUPS.map((group) => {
                  const hits = searchQuery.data![group.key];
                  if (!hits || hits.length === 0) return null;
                  return (
                    <div key={group.key} className="space-y-1">
                      <div className="flex items-center gap-1.5 px-2 text-[11px] font-semibold uppercase tracking-wide text-fg-secondary">
                        {group.icon}
                        <span>{t(group.labelKey)}</span>
                      </div>
                      <ul className="space-y-1" role="listbox">
                        {hits.map((hit) => {
                          const itemIdx = runningIdx++;
                          const isActive = itemIdx === activeIndex;
                          return (
                            <li key={`${hit.category}_${hit.id}`} role="option" aria-selected={isActive}>
                              <button
                                type="button"
                                onMouseEnter={() => setActiveIndex(itemIdx)}
                                onClick={() => selectHit(hit)}
                                className={[
                                  'flex w-full flex-col items-start rounded-control px-3 py-2 text-left transition-colors',
                                  isActive
                                    ? 'bg-accent/10 text-accent'
                                    : 'hover:bg-surface/70 text-fg',
                                ].join(' ')}
                              >
                                <span className="text-ds-sm font-medium line-clamp-1">{hit.title}</span>
                                {hit.subtitle && (
                                  <span className="text-ds-xs text-fg-secondary line-clamp-1">
                                    {hit.subtitle}
                                  </span>
                                )}
                              </button>
                            </li>
                          );
                        })}
                      </ul>
                    </div>
                  );
                });
              })()
            )}
          </div>

          <div className="flex flex-wrap items-center justify-between gap-2 border-t border-border-subtle pt-2.5 text-[11px] text-fg-secondary">
            <span>{t('studentSearch.keyboardHint')}</span>
          </div>
        </div>
      </Dialog>
    </>
  );
}
