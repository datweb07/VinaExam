import { ArrowDown, ArrowUp, ChevronDown, Copy, Eye, EyeOff, GripVertical, MoreVertical, Pencil, Plus, X } from 'lucide-react';
import { useEffect, useState, type DragEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, DropdownMenu, IconButton } from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { cn } from '../../lib/cn';
import { formatDateTime } from './itemMeta';
import { ItemRow, type ItemActions } from './ItemRow';
import type { DragSource } from './layout';
import type { ContentSection } from './types';

export interface SectionActions {
  rename: (section: ContentSection, title: string) => void;
  edit: (section: ContentSection) => void;
  toggleVisibility: (section: ContentSection) => void;
  duplicate: (section: ContentSection) => void;
  move: (section: ContentSection, step: -1 | 1) => void;
  remove: (section: ContentSection) => void;
  addItem: (section: ContentSection) => void;
}

export function SectionBlock({
  section,
  index,
  isOpen,
  onToggle,
  isEditing,
  selectedIds,
  onSelect,
  sectionActions,
  itemActions,
  groupNames,
  pendingItemId,
  drag,
  onDragSource,
  onDrop,
}: {
  section: ContentSection;
  index: number;
  isOpen: boolean;
  onToggle: () => void;
  isEditing: boolean;
  selectedIds: ReadonlySet<string>;
  onSelect: (itemId: string, selected: boolean) => void;
  sectionActions: SectionActions;
  itemActions: ItemActions;
  groupNames: ReadonlyMap<string, string>;
  pendingItemId?: string;
  drag: DragSource | null;
  onDragSource: (source: DragSource | null) => void;
  onDrop: (target: { sectionId: string; index: number }) => void;
}) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const [title, setTitle] = useState(section.title ?? '');
  const [isRenaming, setIsRenaming] = useState(false);
  const [dropIndex, setDropIndex] = useState<number | null>(null);
  useEffect(() => setTitle(section.title ?? ''), [section.title]);
  useEffect(() => {
    if (!drag) setDropIndex(null);
  }, [drag]);

  const isLocked = section.title == null;
  const tracked = section.items.filter((i) => i.completionRule !== 'None');
  const completed = tracked.filter((i) => i.isCompleted).length;
  const name = section.title ?? t('course.notOpenTitle');
  const acceptsItem = isEditing && drag?.kind === 'item';

  function saveTitle() {
    setIsRenaming(false);
    const next = title.trim();
    if (next && next !== section.title) sectionActions.rename(section, next);
    else setTitle(section.title ?? '');
  }

  function dropProps(at: number) {
    if (!acceptsItem) return {};
    return {
      onDragOver: (e: DragEvent) => {
        e.preventDefault();
        e.stopPropagation();
        const box = e.currentTarget.getBoundingClientRect();
        setDropIndex(e.clientY > box.top + box.height / 2 ? at + 1 : at);
      },
      onDrop: (e: DragEvent) => {
        e.preventDefault();
        e.stopPropagation();
        onDrop({ sectionId: section.id, index: dropIndex ?? at });
      },
    };
  }

  return (
    <section
      id={`section-${section.id}`}
      aria-labelledby={`section-title-${section.id}`}
      className={cn('scroll-mt-20 rounded-card border border-border bg-bg', section.isHidden && 'border-dashed')}
      onDragOver={(e) => {
        if (acceptsItem) e.preventDefault();
      }}
      onDragLeave={(e) => {
        if (!e.currentTarget.contains(e.relatedTarget as Node | null)) setDropIndex(null);
      }}
      onDrop={(e) => {
        if (!acceptsItem) return;
        e.preventDefault();
        onDrop({ sectionId: section.id, index: section.items.length });
      }}
    >
      <div className="flex items-start gap-2 p-3 sm:p-4">
        {isEditing && (
          <span
            draggable
            onDragStart={(e) => {
              e.dataTransfer.effectAllowed = 'move';
              e.dataTransfer.setData('text/plain', section.id);
              // Sections fold up while one is dragged; changing the page inside dragstart would cancel the drag.
              window.setTimeout(() => onDragSource({ kind: 'section', id: section.id }));
            }}
            onDragEnd={() => onDragSource(null)}
            title={t('course.dragHint')}
            className="mt-1.5 hidden cursor-grab text-fg-secondary active:cursor-grabbing sm:block"
          >
            <GripVertical className="h-4 w-4" aria-hidden="true" />
          </span>
        )}
        <IconButton
          size="sm"
          aria-expanded={isOpen}
          aria-controls={`section-items-${section.id}`}
          aria-label={isOpen ? t('course.collapse', { title: name }) : t('course.expand', { title: name })}
          onClick={onToggle}
          disabled={isLocked}
        >
          <ChevronDown className={cn('h-4 w-4 transition-transform motion-reduce:transition-none', !isOpen && '-rotate-90')} aria-hidden="true" />
        </IconButton>

        <div className="min-w-0 flex-1">
          {isRenaming ? (
            <input
              autoFocus
              value={title}
              maxLength={200}
              aria-label={t('course.sectionName')}
              onChange={(e) => setTitle(e.target.value)}
              onBlur={saveTitle}
              onKeyDown={(e) => {
                if (e.key === 'Enter') e.currentTarget.blur();
                if (e.key === 'Escape') {
                  setTitle(section.title ?? '');
                  setIsRenaming(false);
                }
              }}
              className="w-full rounded-control border border-border-strong bg-bg px-2 py-1 text-ds-base font-semibold text-fg"
            />
          ) : (
            <h2 id={`section-title-${section.id}`} className="flex flex-wrap items-center gap-2 text-ds-base font-semibold text-fg">
              <span className={cn('break-words', isLocked && 'text-fg-secondary')}>{name}</span>
              {isEditing && (
                <IconButton size="sm" aria-label={t('course.renameSection', { title: name })} onClick={() => setIsRenaming(true)}>
                  <Pencil className="h-3.5 w-3.5" aria-hidden="true" />
                </IconButton>
              )}
              {section.isHidden && <Badge tone="neutral" icon={<EyeOff className="h-3 w-3" />}>{t('course.hidden')}</Badge>}
            </h2>
          )}
          {section.description && <p className="mt-0.5 whitespace-pre-line text-ds-sm text-fg-secondary">{section.description}</p>}
          {section.availableFrom && new Date(section.availableFrom) > new Date() && (
            <p className="mt-0.5 text-ds-xs text-fg-secondary">
              {t('course.access.from', { date: formatDateTime(section.availableFrom, locale) })}
            </p>
          )}
        </div>

        {tracked.length > 0 && !isEditing && (
          <span className="mt-1 shrink-0 text-ds-xs tabular-nums text-fg-secondary" aria-label={t('course.sectionProgress', { completed, total: tracked.length })}>
            {completed}/{tracked.length}
          </span>
        )}

        {isEditing && (
          <DropdownMenu
            trigger={
              <IconButton size="sm" aria-label={t('course.sectionMenu', { title: name })}>
                <MoreVertical className="h-4 w-4" aria-hidden="true" />
              </IconButton>
            }
            items={[
              { label: t('course.editSection'), icon: <Pencil className="h-4 w-4" />, onSelect: () => sectionActions.edit(section) },
              {
                label: section.isHidden ? t('course.show') : t('course.hide'),
                icon: section.isHidden ? <Eye className="h-4 w-4" /> : <EyeOff className="h-4 w-4" />,
                onSelect: () => sectionActions.toggleVisibility(section),
              },
              { label: t('course.duplicate'), icon: <Copy className="h-4 w-4" />, onSelect: () => sectionActions.duplicate(section) },
              { label: t('course.moveUp'), icon: <ArrowUp className="h-4 w-4" />, onSelect: () => sectionActions.move(section, -1), disabled: index === 0, separatorBefore: true },
              { label: t('course.moveDown'), icon: <ArrowDown className="h-4 w-4" />, onSelect: () => sectionActions.move(section, 1) },
              { label: t('course.removeSection'), icon: <X className="h-4 w-4" />, onSelect: () => sectionActions.remove(section), separatorBefore: true, destructive: true },
            ]}
          />
        )}
      </div>

      {isOpen && !isLocked && (
        <div id={`section-items-${section.id}`} className="border-t border-border-subtle p-1.5 sm:p-2">
          {section.items.length === 0 ? (
            <p className="px-3 py-4 text-ds-sm text-fg-secondary">{t('course.emptySection')}</p>
          ) : (
            <ul>
              {section.items.map((item, i) => (
                <div
                  key={item.id}
                  role="presentation"
                  {...dropProps(i)}
                  className={cn(
                    'border-y-2 border-transparent',
                    acceptsItem && dropIndex === i && 'border-t-accent',
                    acceptsItem && dropIndex === i + 1 && i === section.items.length - 1 && 'border-b-accent'
                  )}
                >
                  <ItemRow
                    item={item}
                    isEditing={isEditing}
                    isSelected={selectedIds.has(item.id)}
                    onSelect={(selected) => onSelect(item.id, selected)}
                    actions={itemActions}
                    groupName={item.restrictedToStudyGroupId ? groupNames.get(item.restrictedToStudyGroupId) : undefined}
                    isPending={pendingItemId === item.id}
                    onDragStart={(e) => {
                      e.dataTransfer.effectAllowed = 'move';
                      e.dataTransfer.setData('text/plain', item.id);
                      onDragSource({ kind: 'item', id: item.id });
                    }}
                    onDragEnd={() => onDragSource(null)}
                  />
                </div>
              ))}
            </ul>
          )}
          {isEditing && (
            <Button variant="text" size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => sectionActions.addItem(section)}>
              {t('course.addContent')}
            </Button>
          )}
        </div>
      )}
    </section>
  );
}
