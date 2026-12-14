import { useQuery } from '@tanstack/react-query';
import { Building2, Search } from 'lucide-react';
import { FormEvent, KeyboardEvent, useEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router-dom';
import { useLocale } from '../../i18n/useLocale';
import { api } from '../../lib/api';
import { cn } from '../../lib/cn';
import { Badge } from '../ui';

interface QuickSearchTenant {
  id: string;
  name: string;
  slug: string;
  status: 'Active' | 'Suspended' | 'Locked';
  contactEmail?: string | null;
  planName?: string;
}

export function PlatformGlobalSearch() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const navigate = useNavigate();

  const [query, setQuery] = useState('');
  const [open, setOpen] = useState(false);
  const [activeIndex, setActiveIndex] = useState(0);
  const containerRef = useRef<HTMLDivElement>(null);

  const tenantsQuery = useQuery({
    queryKey: ['platform-tenants'],
    queryFn: async () => (await api.get<QuickSearchTenant[]>('/platform/tenants')).data,
    staleTime: 60_000,
  });

  const matches = useMemo(() => {
    const q = query.trim().toLowerCase();
    if (!q) return [];
    const list = tenantsQuery.data ?? [];
    return list
      .filter(
        (tenant) =>
          tenant.name.toLowerCase().includes(q) ||
          tenant.slug.toLowerCase().includes(q) ||
          (tenant.contactEmail ?? '').toLowerCase().includes(q)
      )
      .slice(0, 7);
  }, [query, tenantsQuery.data]);

  useEffect(() => {
    setActiveIndex(0);
  }, [query]);

  useEffect(() => {
    function handleOutsideClick(e: MouseEvent) {
      if (containerRef.current && !containerRef.current.contains(e.target as Node)) {
        setOpen(false);
      }
    }
    document.addEventListener('mousedown', handleOutsideClick);
    return () => document.removeEventListener('mousedown', handleOutsideClick);
  }, []);

  function goToTenant(tenant: QuickSearchTenant) {
    setOpen(false);
    setQuery('');
    navigate(to(`/platform/tenants/${tenant.id}`));
  }

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    const trimmed = query.trim();
    if (!trimmed) return;
    if (matches.length > 0 && activeIndex >= 0 && activeIndex < matches.length) {
      goToTenant(matches[activeIndex]);
      return;
    }
    setOpen(false);
    navigate(`${to('/platform/tenants')}?q=${encodeURIComponent(trimmed)}`);
  }

  function handleKeyDown(e: KeyboardEvent<HTMLInputElement>) {
    if (!open || matches.length === 0) return;
    if (e.key === 'ArrowDown') {
      e.preventDefault();
      setActiveIndex((prev) => (prev + 1) % matches.length);
    } else if (e.key === 'ArrowUp') {
      e.preventDefault();
      setActiveIndex((prev) => (prev - 1 + matches.length) % matches.length);
    } else if (e.key === 'Escape') {
      setOpen(false);
    }
  }

  const showDropdown = open && query.trim().length > 0;

  return (
    <div ref={containerRef} className="hidden md:flex flex-1 max-w-md mx-4 relative">
      <form onSubmit={handleSubmit} className="w-full" role="search">
        <div className="relative w-full">
          <Search
            className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-fg-secondary"
            aria-hidden="true"
          />
          <input
            type="search"
            value={query}
            onFocus={() => setOpen(true)}
            onChange={(e) => {
              setQuery(e.target.value);
              setOpen(true);
            }}
            onKeyDown={handleKeyDown}
            placeholder={t('platform.nav.globalSearchPlaceholder')}
            aria-label={t('platform.nav.globalSearchPlaceholder')}
            aria-expanded={showDropdown}
            aria-autocomplete="list"
            className="h-9 w-full rounded-pill border border-border bg-surface pl-9 pr-4 text-ds-sm text-fg placeholder:text-fg-disabled transition-colors focus:border-accent focus:bg-bg focus:outline-none"
          />
        </div>
      </form>

      {showDropdown && (
        <div
          role="listbox"
          aria-label={t('platform.nav.globalSearchResults')}
          className="absolute left-0 right-0 top-11 z-40 rounded-card border border-border bg-bg p-1.5 shadow-dialog"
        >
          {matches.length === 0 ? (
            <div className="px-3 py-2.5 text-ds-xs text-fg-secondary">
              {t('platform.nav.noTenantMatches')}
            </div>
          ) : (
            <ul className="space-y-0.5">
              {matches.map((tenant, idx) => (
                <li key={tenant.id} role="option" aria-selected={idx === activeIndex}>
                  <button
                    type="button"
                    onMouseEnter={() => setActiveIndex(idx)}
                    onClick={() => goToTenant(tenant)}
                    className={cn(
                      'flex w-full items-center justify-between gap-2 rounded-control px-2.5 py-2 text-left transition-colors',
                      idx === activeIndex ? 'bg-accent-bg text-fg' : 'hover:bg-surface-hover text-fg'
                    )}
                  >
                    <div className="flex items-center gap-2.5 min-w-0">
                      <Building2 className="h-4 w-4 shrink-0 text-fg-secondary" aria-hidden="true" />
                      <div className="min-w-0">
                        <div className="truncate text-ds-sm font-medium text-fg">{tenant.name}</div>
                        <div className="truncate text-ds-xs text-fg-secondary font-mono">
                          /t/{tenant.slug}
                          {tenant.contactEmail ? ` · ${tenant.contactEmail}` : ''}
                        </div>
                      </div>
                    </div>
                    <Badge
                      tone={
                        tenant.status === 'Active'
                          ? 'success'
                          : tenant.status === 'Locked'
                            ? 'warning'
                            : 'danger'
                      }
                    >
                      {tenant.status}
                    </Badge>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </div>
  );
}
