import { ArrowDown, ArrowUp, Check, Circle, Copy, Eye, EyeOff, GripVertical, IndentDecrease, IndentIncrease, Link as LinkIcon, Lock, MoreVertical, MoveRight, Settings2, Trash2, X } from 'lucide-react';
import type { DragEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Checkbox, DropdownMenu, IconButton } from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { cn } from '../../lib/cn';
import { accessSummary, formatDateTime, itemIcon, itemTypeLabel } from './itemMeta';
import type { ContentItem } from './types';

export interface ItemActions {
  open: (item: ContentItem) => void;
  toggleDone?: (item: ContentItem) => void;
  settings: (item: ContentItem) => void;
  toggleVisibility: (item: ContentItem) => void;
  move: (item: ContentItem, step: -1 | 1) => void;
  moveTo: (item: ContentItem) => void;
  indent: (item: ContentItem, step: -1 | 1) => void;
  copyLink: (item: ContentItem) => void;
  remove: (item: ContentItem) => void;
  deleteRecord: (item: ContentItem) => void;
}

const INDENTS = ['', 'ml-5 sm:ml-8', 'ml-8 sm:ml-16', 'ml-10 sm:ml-24'];

export function ItemRow({
  item,
  isEditing,
  isSelected,
  onSelect,
  actions,
  groupName,
  isPending,
  onDragStart,
  onDragEnd,
}: {
  item: ContentItem;
  isEditing: boolean;
  isSelected: boolean;
  onSelect: (selected: boolean) => void;
  actions: ItemActions;
  groupName?: string;
  isPending: boolean;
  onDragStart: (event: DragEvent) => void;
  onDragEnd: () => void;
}) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const Icon = itemIcon(item);
  const isLocked = item.lockReason !== 'None';
  const title = item.title || (item.lockReason === 'NotYetOpen' ? t('course.notOpenTitle') : t('course.untitled'));
  const conditions = accessSummary(item, t, locale, groupName);
  const isDraft = item.assignment?.isDraft || item.exam?.isPublished === false;

  if (item.type === 'Label' && !isEditing) {
    return (
      <li className={cn('px-3 pb-1 pt-4', INDENTS[item.indent])} id={`item-${item.id}`}>
        <p className="text-ds-sm font-semibold text-fg">{title}</p>
        {item.body && (
          <div className="course-body text-ds-sm text-fg-secondary" dangerouslySetInnerHTML={{ __html: item.body }} />
        )}
      </li>
    );
  }

  return (
    <li
      id={`item-${item.id}`}
      className={cn(
        'group flex items-start gap-2 rounded-control px-2 py-2.5 transition-colors hover:bg-surface-hover sm:gap-3 sm:px-3',
        INDENTS[item.indent],
        isSelected && 'bg-accent-bg'
      )}
    >
      {isEditing && (
        <>
          <span
            draggable
            onDragStart={onDragStart}
            onDragEnd={onDragEnd}
            title={t('course.dragHint')}
            className="mt-1.5 hidden shrink-0 cursor-grab touch-none text-fg-secondary active:cursor-grabbing sm:block"
          >
            <GripVertical className="h-4 w-4" aria-hidden="true" />
          </span>
          <span className="mt-1.5 shrink-0" aria-label={t('course.selectItem', { title })} role="group">
            <Checkbox checked={isSelected} onCheckedChange={onSelect} />
          </span>
        </>
      )}

      <span
        className={cn(
          'mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-control bg-surface text-fg-secondary',
          !isLocked && 'text-accent'
        )}
      >
        {isLocked ? <Lock className="h-4 w-4" aria-hidden="true" /> : <Icon className="h-4 w-4" aria-hidden="true" />}
      </span>

      <div className="min-w-0 flex-1 space-y-0.5">
        <button
          type="button"
          disabled={isLocked}
          onClick={() => actions.open(item)}
          className={cn(
            'block max-w-full break-words text-left text-ds-sm font-medium text-fg',
            isLocked ? 'cursor-default text-fg-secondary' : 'hover:text-accent hover:underline underline-offset-2'
          )}
        >
          {title}
        </button>
        <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-ds-xs text-fg-secondary">
          <span>{itemTypeLabel(item, t)}</span>
          {item.assignment && <span className="tabular-nums">{t('course.due', { date: formatDateTime(item.assignment.dueAt, locale) })}</span>}
          {item.exam && <span className="tabular-nums">{t('course.minutes', { count: item.exam.durationMinutes })}</span>}
          {item.exam?.startsAt && <span className="tabular-nums">{formatDateTime(item.exam.startsAt, locale)}</span>}
          {item.session && <span className="tabular-nums">{formatDateTime(item.session.startsAt, locale)}</span>}
          {typeof item.score === 'number' && (
            <span className="font-semibold tabular-nums text-fg">
              {t('course.score', { score: item.score, max: item.assignment?.maxScore ?? item.exam?.totalPoints ?? '' })}
            </span>
          )}
          {item.visibility === 'Hidden' && <Badge tone="neutral" icon={<EyeOff className="h-3 w-3" />}>{t('course.hidden')}</Badge>}
          {item.visibility === 'LinkOnly' && <Badge tone="info" icon={<LinkIcon className="h-3 w-3" />}>{t('course.linkOnly')}</Badge>}
          {isDraft && isEditing && <Badge tone="warning">{t('course.draft')}</Badge>}
          {item.assignment?.myStatus && item.assignment.myStatus !== 'NotSubmitted' && (
            <Badge tone={item.assignment.myStatus === 'Late' ? 'warning' : 'success'}>
              {t(`course.submission.${item.assignment.myStatus}`)}
            </Badge>
          )}
        </div>
        {conditions.length > 0 && <p className="text-ds-xs text-fg-secondary">{conditions.join(' · ')}</p>}
      </div>

      {actions.toggleDone && !isLocked && item.completionRule !== 'None' && (
        <DoneControl item={item} isPending={isPending} onToggle={actions.toggleDone} />
      )}
      {!actions.toggleDone && item.isCompleted && (
        <Badge tone="success" icon={<Check className="h-3 w-3" />}>{t('course.doneState')}</Badge>
      )}

      {isEditing && (
        <DropdownMenu
          trigger={
            <IconButton aria-label={t('course.itemMenu', { title })} size="sm">
              <MoreVertical className="h-4 w-4" aria-hidden="true" />
            </IconButton>
          }
          items={[
            { label: t('course.settings'), icon: <Settings2 className="h-4 w-4" />, onSelect: () => actions.settings(item) },
            {
              label: item.visibility === 'Hidden' ? t('course.show') : t('course.hide'),
              icon: item.visibility === 'Hidden' ? <Eye className="h-4 w-4" /> : <EyeOff className="h-4 w-4" />,
              onSelect: () => actions.toggleVisibility(item),
            },
            { label: t('course.copyLink'), icon: <Copy className="h-4 w-4" />, onSelect: () => actions.copyLink(item) },
            { label: t('course.moveUp'), icon: <ArrowUp className="h-4 w-4" />, onSelect: () => actions.move(item, -1), separatorBefore: true },
            { label: t('course.moveDown'), icon: <ArrowDown className="h-4 w-4" />, onSelect: () => actions.move(item, 1) },
            { label: t('course.moveTo'), icon: <MoveRight className="h-4 w-4" />, onSelect: () => actions.moveTo(item) },
            { label: t('course.indentMore'), icon: <IndentIncrease className="h-4 w-4" />, onSelect: () => actions.indent(item, 1), disabled: item.indent >= 3 },
            { label: t('course.indentLess'), icon: <IndentDecrease className="h-4 w-4" />, onSelect: () => actions.indent(item, -1), disabled: item.indent === 0 },
            { label: t('course.removeFromPage'), icon: <X className="h-4 w-4" />, onSelect: () => actions.remove(item), separatorBefore: true },
            ...(item.type === 'Material' || item.type === 'Assignment'
              ? [{ label: t('course.deleteForever'), icon: <Trash2 className="h-4 w-4" />, onSelect: () => actions.deleteRecord(item), destructive: true }]
              : []),
          ]}
        />
      )}
    </li>
  );
}

export function DoneControl({
  item,
  isPending,
  onToggle,
}: {
  item: ContentItem;
  isPending: boolean;
  onToggle: (item: ContentItem) => void;
}) {
  const { t } = useTranslation();
  const isAutomatic = item.completionRule === 'Submit' || item.completionRule === 'MinScore';
  if (isAutomatic) {
    return item.isCompleted ? (
      <Badge tone="success" icon={<Check className="h-3 w-3" />}>{t('course.doneState')}</Badge>
    ) : (
      <span className="mt-1 hidden shrink-0 text-ds-xs text-fg-secondary sm:block">
        {item.completionRule === 'Submit'
          ? t('course.doneBySubmit')
          : t('course.doneByScore', { score: item.completionMinScore ?? 0 })}
      </span>
    );
  }

  return (
    <Button
      size="sm"
      variant={item.isCompleted ? 'accent' : 'secondary'}
      disabled={isPending}
      aria-pressed={item.isCompleted}
      className="shrink-0"
      leftIcon={item.isCompleted ? <Check className="h-3.5 w-3.5" /> : <Circle className="h-3.5 w-3.5" />}
      onClick={() => onToggle(item)}
    >
      {item.isCompleted ? t('course.doneState') : t('course.markDone')}
    </Button>
  );
}
