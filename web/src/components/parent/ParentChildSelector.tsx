import { ShieldAlert, Users } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { cn } from '../../lib/cn';
import { Avatar, Badge } from '../ui';
import { useParentChild } from './ParentChildContext';

interface ParentChildSelectorProps {
  allowAll?: boolean;
  className?: string;
}

export function ParentChildSelector({ allowAll = true, className }: ParentChildSelectorProps) {
  const { t } = useTranslation();
  const { children, selectedChildId, setSelectedChildId } = useParentChild();

  if (children.length === 0) return null;

  return (
    <div
      className={cn(
        'flex flex-wrap items-center gap-2 rounded-xl border border-border-subtle bg-surface-raised p-2',
        className
      )}
      role="group"
      aria-label={t('parent.childSelector.ariaLabel')}
    >
      <span className="inline-flex items-center gap-1.5 px-2 text-xs font-medium text-ink-muted">
        <Users className="h-3.5 w-3.5" />
        {t('parent.childSelector.label')}
      </span>

      {allowAll && children.length > 1 && (
        <button
          type="button"
          onClick={() => setSelectedChildId('all')}
          className={cn(
            'inline-flex items-center gap-1.5 rounded-lg px-3 py-1.5 text-xs font-medium transition-colors',
            selectedChildId === 'all'
              ? 'bg-accent-solid text-accent-solid-fg shadow-xs'
              : 'bg-surface text-ink-secondary hover:bg-surface-sunken'
          )}
        >
          {t('parent.childSelector.allChildren', { count: children.length })}
        </button>
      )}

      {children.map((child) => {
        const isActive = selectedChildId === child.studentId;
        const hasRestrictedConsent =
          child.shareGradesConsent === false ||
          child.shareAttendanceConsent === false ||
          child.shareScheduleConsent === false;

        return (
          <button
            key={child.studentId}
            type="button"
            onClick={() => setSelectedChildId(child.studentId)}
            className={cn(
              'inline-flex items-center gap-2 rounded-lg px-2.5 py-1.5 text-xs font-medium transition-colors',
              isActive
                ? 'bg-accent-solid text-accent-solid-fg shadow-xs'
                : 'bg-surface text-ink-secondary hover:bg-surface-sunken'
            )}
          >
            <Avatar name={child.studentName} size="sm" />
            <span className="max-w-[160px] truncate">{child.studentName}</span>
            {hasRestrictedConsent && (
              <span title={t('parent.childSelector.restrictedConsentTooltip')}>
                <ShieldAlert className={cn('h-3.5 w-3.5', isActive ? 'text-accent-solid-fg' : 'text-warning')} />
              </span>
            )}
          </button>
        );
      })}

      {selectedChildId !== 'all' && (
        <div className="ml-auto hidden items-center gap-1.5 sm:flex">
          {(() => {
            const active = children.find((c) => c.studentId === selectedChildId);
            if (!active) return null;
            return (
              <Badge tone="neutral" className="text-[11px]">
                {active.relationship}
              </Badge>
            );
          })()}
        </div>
      )}
    </div>
  );
}
