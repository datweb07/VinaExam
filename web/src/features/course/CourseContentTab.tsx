import { ArrowRight, CalendarRange, Copy, Eye, LayoutTemplate, ListTree, MoreHorizontal, Pencil, Plus, Table2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router-dom';
import { Button, CardSkeleton, Drawer, DropdownMenu, EmptyState, ErrorState, Progress, Switch, useToast } from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { extractErrorMessage } from '../../lib/api';
import { cn } from '../../lib/cn';
import { AddContentDialog } from './AddContentDialog';
import { CopyDialog, DeleteRecordDialog, MoveDialog, SectionDialog, ShiftDatesDialog, TemplateDialog } from './CourseDialogs';
import type { ItemActions } from './ItemRow';
import { ItemSettingsDialog } from './ItemSettingsDialog';
import { ItemViewer } from './ItemViewer';
import { findItem, moveItem, moveSection, readableItems, setIndent, type DragSource } from './layout';
import { ProgressMatrix } from './ProgressMatrix';
import { SectionBlock, type SectionActions } from './SectionBlock';
import type { ContentItem, ContentSection } from './types';
import { useCourseContent, useCourseEditor, useCourseItem, useItemProgress, type CourseViewer } from './useCourseContent';

type OpenDialog =
  | { kind: 'section'; section?: ContentSection; position?: number }
  | { kind: 'add'; section: ContentSection }
  | { kind: 'settings' | 'delete'; item: ContentItem }
  | { kind: 'move'; itemIds: string[] }
  | { kind: 'copy' | 'shift' | 'template' };

export type CourseRole = 'staff' | 'student' | 'parent';

export function CourseContentTab({
  classId,
  role,
  studentId,
  classes = [],
}: {
  classId: string;
  role: CourseRole;
  studentId?: string;
  classes?: { id: string; code: string; name: string }[];
}) {
  const { t } = useTranslation();
  const { to } = useLocale();
  const { toast } = useToast();
  const [params, setParams] = useSearchParams();
  const [isEditing, setIsEditing] = useState(false);
  const [asStudent, setAsStudent] = useState(false);
  const [showProgress, setShowProgress] = useState(false);
  const [closed, setClosed] = useState<ReadonlySet<string>>(new Set());
  const [selected, setSelected] = useState<ReadonlySet<string>>(new Set());
  const [drag, setDrag] = useState<DragSource | null>(null);
  const [sectionDrop, setSectionDrop] = useState<number | null>(null);
  const [dialog, setDialog] = useState<OpenDialog | null>(null);
  const [isOutlineOpen, setIsOutlineOpen] = useState(false);

  const viewer: CourseViewer = { classId, studentId, asStudent: role === 'staff' && asStudent };
  const query = useCourseContent(viewer);
  const content = query.data;
  const editor = useCourseEditor(content, viewer);
  const progress = useItemProgress(viewer);
  const groupNames = useMemo(() => new Map(content?.studyGroups.map((g) => [g.id, g.name])), [content]);
  const readable = useMemo(() => readableItems(content?.sections ?? []), [content]);

  const itemId = params.get('item');
  const listedItem = itemId && content ? findItem(content.sections, itemId) : undefined;
  // "Link only" items are not in the list, so a shared link loads them directly.
  const direct = useCourseItem(viewer, itemId, Boolean(content) && !listedItem);
  const openItem = listedItem ?? direct.data;
  const canEdit = role === 'staff' && Boolean(content?.canEdit) && !asStudent;
  const editing = isEditing && canEdit;

  function setItem(id: string | null) {
    setParams((current) => {
      const next = new URLSearchParams(current);
      if (id) next.set('item', id);
      else next.delete('item');
      return next;
    });
  }

  if (query.isLoading) return <CardSkeleton rows={6} />;
  if (query.isError || !content) {
    return <ErrorState title={t('common.somethingWentWrong')} description={query.error ? extractErrorMessage(query.error) : undefined} onRetry={() => void query.refetch()} retryLabel={t('common.retry')} />;
  }

  const toggleDone = role === 'student' ? (item: ContentItem) => progress.mutate({ itemId: item.id, isCompleted: !item.isCompleted }) : undefined;

  if (itemId) {
    if (!openItem || openItem.lockReason !== 'None') {
      return direct.isLoading ? (
        <CardSkeleton rows={5} />
      ) : (
        <EmptyState title={t('course.notAvailable')} description={t('course.notAvailableHint')} action={<Button variant="secondary" onClick={() => setItem(null)}>{t('course.backToCourse')}</Button>} />
      );
    }
    const at = readable.findIndex((i) => i.id === openItem.id);
    return (
      <ItemViewer
        key={openItem.id}
        viewer={viewer}
        item={openItem}
        previous={at > 0 ? readable[at - 1] : undefined}
        next={at >= 0 ? readable[at + 1] : undefined}
        onNavigate={(item) => setItem(item.id)}
        onBack={() => setItem(null)}
        onToggleDone={toggleDone}
        onViewed={role === 'student' ? (item) => progress.mutate({ itemId: item.id, isCompleted: true }) : undefined}
        isPending={progress.isPending}
        actionPath={asStudent ? undefined : actionPath(openItem, role, classId, to)}
      />
    );
  }

  const sections = content.sections;
  const nextItem = content.nextItemId ? findItem(sections, content.nextItemId) : undefined;
  const reorder = (next: ContentSection[]) => next !== sections && editor.reorder.mutate(next);

  function moveByStep(item: ContentItem, step: -1 | 1) {
    const sectionIndex = sections.findIndex((s) => s.id === item.sectionId);
    const at = sections[sectionIndex].items.findIndex((i) => i.id === item.id);
    if (at + step >= 0 && at + step < sections[sectionIndex].items.length) {
      reorder(moveItem(sections, item.id, item.sectionId, step > 0 ? at + 2 : at - 1));
      return;
    }
    const neighbour = sections[sectionIndex + step];
    if (neighbour) reorder(moveItem(sections, item.id, neighbour.id, step > 0 ? 0 : neighbour.items.length));
  }

  const itemActions: ItemActions = {
    open: (item) => setItem(item.id),
    toggleDone,
    settings: (item) => setDialog({ kind: 'settings', item }),
    toggleVisibility: (item) => void editor.bulkWithUndo(item.visibility === 'Hidden' ? 'Show' : 'Hide', { itemIds: [item.id] }),
    move: moveByStep,
    moveTo: (item) => setDialog({ kind: 'move', itemIds: [item.id] }),
    indent: (item, step) => reorder(setIndent(sections, item.id, item.indent + step)),
    copyLink: (item) =>
      void navigator.clipboard
        .writeText(`${window.location.origin}${to(`/classes/${classId}`)}?item=${item.id}`)
        .then(() => toast({ tone: 'success', title: t('course.linkCopied') }), () => toast({ tone: 'danger', title: t('common.somethingWentWrong') })),
    remove: (item) => void editor.bulkWithUndo('Remove', { itemIds: [item.id] }),
    deleteRecord: (item) => setDialog({ kind: 'delete', item }),
  };
  const sectionActions: SectionActions = {
    rename: (section, title) =>
      editor.change.mutate({
        method: 'put',
        path: `/sections/${section.id}`,
        body: { title, description: section.description, isHidden: section.isHidden, availableFrom: section.availableFrom },
      }),
    edit: (section) => setDialog({ kind: 'section', section }),
    toggleVisibility: (section) => void editor.bulkWithUndo(section.isHidden ? 'Show' : 'Hide', { sectionIds: [section.id] }),
    duplicate: (section) =>
      void editor.bulk('Duplicate', { sectionIds: [section.id] }).then(
        (result) => toast({ tone: 'success', title: t('course.duplicated'), description: result.skipped > 0 ? t('course.tools.skipped', { count: result.skipped }) : undefined }),
        () => undefined
      ),
    move: (section, step) => {
      const at = sections.findIndex((s) => s.id === section.id);
      if (at + step >= 0 && at + step < sections.length) reorder(moveSection(sections, section.id, step > 0 ? at + 2 : at - 1));
    },
    remove: (section) => void editor.bulkWithUndo('Remove', { sectionIds: [section.id] }),
    addItem: (section) => setDialog({ kind: 'add', section }),
  };

  function onDrop(target: { sectionId: string; index: number }) {
    if (drag?.kind === 'item') reorder(moveItem(sections, drag.id, target.sectionId, target.index));
    setDrag(null);
  }

  const outline = (
    <ul className="space-y-0.5 text-ds-sm">
      {sections.map((section) => (
        <li key={section.id}>
          <button
            type="button"
            className="w-full truncate rounded-control px-2 py-1.5 text-left text-fg-secondary hover:bg-surface-hover hover:text-fg"
            onClick={() => {
              setIsOutlineOpen(false);
              setClosed((c) => new Set([...c].filter((id) => id !== section.id)));
              // The drawer returns focus when it closes, so scroll afterwards.
              window.setTimeout(() => document.getElementById(`section-${section.id}`)?.scrollIntoView({ block: 'start' }), 60);
            }}
          >
            {section.title ?? t('course.notOpenTitle')}
          </button>
        </li>
      ))}
    </ul>
  );

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex min-w-0 flex-1 flex-wrap items-center gap-3">
          {sections.length > 1 && (
            <Button variant="secondary" size="sm" className="lg:hidden" leftIcon={<ListTree className="h-4 w-4" />} onClick={() => setIsOutlineOpen(true)}>
              {t('course.outline')}
            </Button>
          )}
          {role !== 'staff' && content.trackedCount > 0 && (
            <div className="flex min-w-[180px] max-w-sm flex-1 items-center gap-3">
              <div className="flex-1"><Progress value={content.progressPercent} tone={content.progressPercent === 100 ? 'success' : 'default'} /></div>
              <span className="text-ds-sm tabular-nums text-fg">
                {t('course.progressSummary', { completed: content.completedCount, total: content.trackedCount, percent: content.progressPercent })}
              </span>
            </div>
          )}
        </div>
        {role === 'student' && nextItem && (
          <Button variant="accent" size="sm" rightIcon={<ArrowRight className="h-4 w-4" />} onClick={() => setItem(nextItem.id)}>{t('course.continue')}</Button>
        )}
        {role === 'staff' && content.canEdit && (
          <div className="flex flex-wrap items-center gap-3">
            {!asStudent && <Switch checked={isEditing} onCheckedChange={setIsEditing} label={t('course.editMode')} />}
            <Button variant="secondary" size="sm" aria-pressed={asStudent} leftIcon={asStudent ? <Pencil className="h-4 w-4" /> : <Eye className="h-4 w-4" />} onClick={() => setAsStudent((v) => !v)}>
              {asStudent ? t('course.leavePreview') : t('course.viewAsStudent')}
            </Button>
            {!asStudent && (
              <DropdownMenu
                trigger={<Button variant="secondary" size="sm" leftIcon={<MoreHorizontal className="h-4 w-4" />}>{t('course.tools.menu')}</Button>}
                items={[
                  { label: showProgress ? t('course.tools.hideProgress') : t('course.tools.progress'), icon: <Table2 className="h-4 w-4" />, onSelect: () => setShowProgress((v) => !v) },
                  { label: t('course.tools.copy'), icon: <Copy className="h-4 w-4" />, onSelect: () => setDialog({ kind: 'copy' }) },
                  { label: t('course.tools.shift'), icon: <CalendarRange className="h-4 w-4" />, onSelect: () => setDialog({ kind: 'shift' }) },
                  { label: t('course.tools.template'), icon: <LayoutTemplate className="h-4 w-4" />, onSelect: () => setDialog({ kind: 'template' }) },
                  {
                    label: t('course.tools.fromPlan'),
                    icon: <ListTree className="h-4 w-4" />,
                    onSelect: () => editor.change.mutate({ method: 'post', path: '/from-lesson-plan', body: {} }),
                  },
                ]}
              />
            )}
          </div>
        )}
      </div>

      {asStudent && <p role="status" className="rounded-control bg-info-bg px-3 py-2 text-ds-sm text-info">{t('course.previewNotice')}</p>}
      {showProgress && canEdit && <ProgressMatrix classId={classId} />}

      {editing && selected.size > 0 && (
        <div className="sticky top-2 z-20 flex flex-wrap items-center gap-2 rounded-card border border-border bg-bg p-2.5 shadow-popover">
          <span className="mr-auto px-1 text-ds-sm font-medium text-fg">{t('course.selected', { count: selected.size })}</span>
          {(['Hide', 'Show', 'Remove'] as const).map((action) => (
            <Button
              key={action}
              size="sm"
              variant="secondary"
              disabled={editor.isBusy}
              onClick={() => {
                void editor.bulkWithUndo(action, { itemIds: [...selected] });
                setSelected(new Set());
              }}
            >
              {t(action === 'Hide' ? 'course.hide' : action === 'Show' ? 'course.show' : 'course.removeFromPage')}
            </Button>
          ))}
          <Button size="sm" variant="secondary" onClick={() => setDialog({ kind: 'move', itemIds: [...selected] })}>{t('course.moveTo')}</Button>
          <Button size="sm" variant="text" onClick={() => setSelected(new Set())}>{t('course.clearSelection')}</Button>
        </div>
      )}

      {sections.length === 0 ? (
        <EmptyState
          title={t('course.empty')}
          description={canEdit ? t('course.emptyStaff') : t('course.emptyLearner')}
          action={canEdit ? <Button variant="accent" onClick={() => { setIsEditing(true); setDialog({ kind: 'section' }); }}>{t('course.addSection')}</Button> : undefined}
        />
      ) : (
        <div className={cn(sections.length > 1 && 'lg:grid lg:grid-cols-[200px_minmax(0,1fr)] lg:gap-6')}>
          {sections.length > 1 && (
            <nav aria-label={t('course.outline')} className="sticky top-20 hidden max-h-[calc(100vh-6rem)] self-start overflow-y-auto lg:block">{outline}</nav>
          )}
          <div className={cn(editing ? 'space-y-1' : 'space-y-3')}>
            {sections.map((section, index) => (
              <div key={section.id}>
                {editing && addSectionLine(index)}
                <SectionBlock
                  section={section}
                  index={index}
                  isOpen={!closed.has(section.id) && drag?.kind !== 'section'}
                  onToggle={() => setClosed((c) => { const next = new Set(c); if (!next.delete(section.id)) next.add(section.id); return next; })}
                  isEditing={editing}
                  selectedIds={selected}
                  onSelect={(id, on) => setSelected((c) => { const next = new Set(c); if (on) next.add(id); else next.delete(id); return next; })}
                  sectionActions={sectionActions}
                  itemActions={itemActions}
                  groupNames={groupNames}
                  pendingItemId={progress.isPending ? progress.variables?.itemId : undefined}
                  drag={drag}
                  onDragSource={setDrag}
                  onDrop={onDrop}
                />
              </div>
            ))}
            {editing && addSectionLine(sections.length)}
          </div>
        </div>
      )}

      <Drawer open={isOutlineOpen} onOpenChange={setIsOutlineOpen} side="left" title={t('course.outline')}>{outline}</Drawer>
      {dialog?.kind === 'section' && <SectionDialog section={dialog.section} position={dialog.position} editor={editor} onClose={() => setDialog(null)} />}
      {dialog?.kind === 'add' && <AddContentDialog classId={classId} section={dialog.section} editor={editor} onClose={() => setDialog(null)} />}
      {dialog?.kind === 'settings' && <ItemSettingsDialog content={content} item={dialog.item} viewer={viewer} editor={editor} onClose={() => setDialog(null)} />}
      {dialog?.kind === 'delete' && <DeleteRecordDialog content={content} item={dialog.item} editor={editor} onClose={() => setDialog(null)} />}
      {dialog?.kind === 'move' && <MoveDialog content={content} itemIds={dialog.itemIds} editor={editor} onClose={() => { setDialog(null); setSelected(new Set()); }} />}
      {dialog?.kind === 'copy' && <CopyDialog classId={classId} classes={classes} editor={editor} onClose={() => setDialog(null)} />}
      {dialog?.kind === 'shift' && <ShiftDatesDialog editor={editor} onClose={() => setDialog(null)} />}
      {dialog?.kind === 'template' && <TemplateDialog content={content} editor={editor} onClose={() => setDialog(null)} />}
    </div>
  );

  function addSectionLine(position: number) {
    const acceptsSection = drag?.kind === 'section';
    return (
      <div
        className={cn('flex justify-center rounded-control border-2 border-transparent py-0.5', acceptsSection && 'border-dashed border-border-strong py-2', acceptsSection && sectionDrop === position && 'border-accent bg-accent-bg')}
        onDragOver={(e) => { if (acceptsSection) { e.preventDefault(); setSectionDrop(position); } }}
        onDragLeave={() => setSectionDrop(null)}
        onDrop={(e) => {
          if (!acceptsSection) return;
          e.preventDefault();
          reorder(moveSection(sections, drag!.id, position));
          setDrag(null);
          setSectionDrop(null);
        }}
      >
        <Button variant="text" size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setDialog({ kind: 'section', position })}>{t('course.addSection')}</Button>
      </div>
    );
  }
}

function actionPath(item: ContentItem, role: CourseRole, classId: string, to: (path: string) => string): string | undefined {
  if (role === 'parent') return undefined;
  switch (item.type) {
    case 'Assignment':
      return role === 'staff' ? to('/teacher/assignments') : to(`/student/assignments?assignment=${item.referenceId}`);
    case 'Exam':
      return role === 'staff' ? to('/teacher/exams') : to(`/student/exams/${item.referenceId}/prepare`);
    case 'DiscussionTopic':
      return to(`/classes/${classId}?tab=discussions`);
    case 'OnlineSession':
      return role === 'staff' ? to('/teacher/schedule') : to('/student/schedule');
    default:
      return undefined;
  }
}
