import { ChevronDown, ChevronRight } from 'lucide-react';
import { useEffect, useState, type ReactNode } from 'react';
import { NavLink, useLocation } from 'react-router-dom';
import { cn } from '../../lib/cn';
import { Tooltip } from '../ui';

export interface ParentNavItem {
  id: string;
  label: string;
  to: string;
  icon: ReactNode;
  end?: boolean;
  badgeCount?: number;
  badgeTone?: 'danger' | 'warning' | 'accent';
  badgeTitle?: string;
}

export interface ParentNavGroup {
  id: string;
  label: string;
  items: ParentNavItem[];
}

const GROUPS_STORAGE_KEY = 'vinaexam_parent_nav_groups';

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

interface ParentSidebarNavProps {
  groups: ParentNavGroup[];
  compact: boolean;
  onItemClick?: () => void;
}

export function ParentSidebarNav({ groups, compact, onItemClick }: ParentSidebarNavProps) {
  const location = useLocation();
  const [collapsedGroups, setCollapsedGroups] = useState<Record<string, boolean>>(loadCollapsedGroups);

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
          // ignore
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
        // ignore
      }
      return next;
    });
  }

  function renderBadge(item: ParentNavItem, isCompact: boolean) {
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
          'ml-auto inline-flex h-5 min-w-[20px] shrink-0 items-center justify-center rounded-full px-1.5 text-[11px] font-semibold tabular-nums',
          toneClass
        )}
      >
        {item.badgeCount > 99 ? '99+' : item.badgeCount}
      </span>
    );
  }

  function renderItem(item: ParentNavItem) {
    const link = (
      <NavLink
        key={item.id}
        to={item.to}
        end={item.end}
        onClick={onItemClick}
        className={({ isActive }) =>
          cn(
            'group relative flex items-center gap-2.5 rounded-lg px-3 py-2 text-sm font-medium transition-colors',
            compact && 'justify-center px-2',
            isActive
              ? 'bg-accent-soft text-accent'
              : 'text-ink-secondary hover:bg-surface-sunken hover:text-ink'
          )
        }
      >
        <span className="shrink-0">{item.icon}</span>
        {!compact && <span className="truncate">{item.label}</span>}
        {renderBadge(item, compact)}
      </NavLink>
    );

    if (compact) {
      return (
        <Tooltip key={item.id} content={item.label} side="right">
          {link}
        </Tooltip>
      );
    }

    return link;
  }

  return (
    <div className="flex flex-col gap-3">
      {groups.map((group) => {
        const isCollapsed = !compact && !!collapsedGroups[group.id];
        return (
          <div key={group.id} className="flex flex-col gap-0.5">
            {!compact && (
              <button
                type="button"
                onClick={() => toggleGroup(group.id)}
                className="flex items-center justify-between rounded-md px-2.5 py-1 text-[11px] font-semibold uppercase tracking-wider text-ink-muted hover:text-ink"
              >
                <span>{group.label}</span>
                {isCollapsed ? <ChevronRight className="h-3.5 w-3.5" /> : <ChevronDown className="h-3.5 w-3.5" />}
              </button>
            )}
            {!isCollapsed && <div className="flex flex-col gap-0.5">{group.items.map(renderItem)}</div>}
          </div>
        );
      })}
    </div>
  );
}
