import { ChevronDown, ChevronRight, Lock } from 'lucide-react';
import { useEffect, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { NavLink, useLocation } from 'react-router-dom';
import { cn } from '../../lib/cn';
import { Tooltip } from '../ui';

export interface AdminNavItem {
  id: string;
  label: string;
  to: string;
  icon: ReactNode;
  end?: boolean;
  badgeCount?: number;
  badgeTone?: 'danger' | 'warning' | 'accent';
  badgeTitle?: string;
  locked?: boolean;
  lockedTo?: string;
  lockedTooltip?: string;
}

export interface AdminNavGroup {
  id: string;
  label: string;
  items: AdminNavItem[];
}

const GROUPS_STORAGE_KEY = 'vinaexam_admin_nav_groups';

function loadCollapsedGroups(): Record<string, boolean> {
  try {
    const raw = localStorage.getItem(GROUPS_STORAGE_KEY);
    if (!raw) return {};
    const parsed: unknown = JSON.parse(raw);
    return parsed && typeof parsed === 'object' ? (parsed as Record<string, boolean>) : {};
  } catch {
    return {};
  }
}

interface AdminSidebarNavProps {
  groups: AdminNavGroup[];
  compact: boolean;
  onItemClick?: () => void;
}

export function AdminSidebarNav({ groups, compact, onItemClick }: AdminSidebarNavProps) {
  const { t } = useTranslation();
  const location = useLocation();
  const [collapsedGroups, setCollapsedGroups] = useState<Record<string, boolean>>(loadCollapsedGroups);

  // Automatically expand the group that contains the currently active route.
  useEffect(() => {
    const activeGroup = groups.find((g) =>
      g.items.some((item) => {
        if (item.end) return location.pathname === item.to;
        return location.pathname === item.to || location.pathname.startsWith(`${item.to}/`);
      })
    );
    if (activeGroup && collapsedGroups[activeGroup.id]) {
      setCollapsedGroups((prev) => {
        const next = { ...prev, [activeGroup.id]: false };
        try {
          localStorage.setItem(GROUPS_STORAGE_KEY, JSON.stringify(next));
        } catch {
          // Ignore storage errors.
        }
        return next;
      });
    }
  }, [location.pathname, groups]);

  function toggleGroup(groupId: string) {
    setCollapsedGroups((prev) => {
      const next = { ...prev, [groupId]: !prev[groupId] };
      try {
        localStorage.setItem(GROUPS_STORAGE_KEY, JSON.stringify(next));
      } catch {
        // Ignore storage errors.
      }
      return next;
    });
  }

  function renderBadge(item: AdminNavItem, isCompact: boolean) {
    if (!item.badgeCount || item.badgeCount <= 0) return null;
    const toneClass =
      item.badgeTone === 'danger'
        ? 'bg-danger text-danger-fg'
        : item.badgeTone === 'warning'
          ? 'bg-warning-bg text-warning'
          : 'bg-accent-solid text-accent-solid-fg';

    if (isCompact) {
      return (
        <span
          aria-hidden="true"
          className={cn(
            'absolute right-1 top-1 flex h-4 min-w-[16px] items-center justify-center rounded-full px-1 text-[10px] font-bold',
            toneClass
          )}
        >
          {item.badgeCount > 9 ? '9+' : item.badgeCount}
        </span>
      );
    }

    return (
      <span
        title={item.badgeTitle}
        className={cn(
          'ml-auto inline-flex h-5 min-w-[20px] shrink-0 items-center justify-center rounded-full px-1.5 text-[11px] font-semibold',
          toneClass
        )}
      >
        {item.badgeCount > 99 ? '99+' : item.badgeCount}
      </span>
    );
  }

  function renderItem(item: AdminNavItem) {
    const target = item.locked && item.lockedTo ? item.lockedTo : item.to;
    const tooltipText = item.locked
      ? item.lockedTooltip || `${item.label} (${t('nav.upgradeRequired')})`
      : item.badgeCount && item.badgeCount > 0
        ? `${item.label} (${item.badgeCount})`
        : item.label;

    const link = (
      <NavLink
        key={item.id}
        to={target}
        end={item.locked ? false : item.end}
        onClick={onItemClick}
        aria-label={tooltipText}
        className={({ isActive }) =>
          cn(
            'relative flex items-center gap-2.5 rounded-pill px-3 py-1.5 text-ds-sm font-medium transition-colors',
            compact && 'justify-center px-2 py-2',
            !item.locked && isActive
              ? 'bg-accent-bg text-accent font-semibold'
              : item.locked
                ? 'text-fg-secondary/80 hover:bg-surface-hover hover:text-fg'
                : 'text-fg-secondary hover:bg-surface-hover hover:text-fg'
          )
        }
      >
        <span className="shrink-0" aria-hidden="true">
          {item.icon}
        </span>
        {!compact && <span className="truncate">{item.label}</span>}
        {!compact && item.locked && (
          <Lock className="ml-auto h-3.5 w-3.5 shrink-0 text-fg-secondary" aria-hidden="true" />
        )}
        {!item.locked && renderBadge(item, compact)}
      </NavLink>
    );

    if (compact || item.locked) {
      return (
        <Tooltip key={item.id} content={tooltipText} side="right">
          {link}
        </Tooltip>
      );
    }

    return link;
  }

  return (
    <nav aria-label={t('nav.adminNavigation')} className="flex flex-col gap-3">
      {groups.map((group, idx) => {
        const isGroupCollapsed = Boolean(collapsedGroups[group.id]);
        const groupBadgeTotal = group.items.reduce((sum, i) => sum + (i.badgeCount ?? 0), 0);

        if (compact) {
          return (
            <div
              key={group.id}
              className={cn('flex flex-col gap-1', idx > 0 && 'border-t border-border-subtle pt-2')}
            >
              {group.items.map(renderItem)}
            </div>
          );
        }

        return (
          <div key={group.id} className="flex flex-col gap-0.5">
            <button
              type="button"
              onClick={() => toggleGroup(group.id)}
              aria-expanded={!isGroupCollapsed}
              className="flex items-center justify-between rounded-md px-2.5 py-1 text-[11px] font-semibold uppercase tracking-wider text-fg-secondary hover:bg-surface-hover hover:text-fg transition-colors"
            >
              <span className="flex items-center gap-1.5 truncate">
                {isGroupCollapsed ? (
                  <ChevronRight className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                ) : (
                  <ChevronDown className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                )}
                <span className="truncate">{group.label}</span>
              </span>
              {isGroupCollapsed && groupBadgeTotal > 0 && (
                <span className="inline-flex h-4 min-w-[16px] items-center justify-center rounded-full bg-danger px-1 text-[10px] font-bold text-danger-fg">
                  {groupBadgeTotal > 99 ? '99+' : groupBadgeTotal}
                </span>
              )}
            </button>
            {!isGroupCollapsed && <div className="flex flex-col gap-0.5 pl-1">{group.items.map(renderItem)}</div>}
          </div>
        );
      })}
    </nav>
  );
}
