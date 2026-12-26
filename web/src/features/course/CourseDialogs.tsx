import { useMutation, useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, CardSkeleton, Checkbox, Dialog, EmptyState, Input, Select, Textarea, useToast } from '../../components/ui';
import { api, extractErrorMessage } from '../../lib/api';
import { fromLocalInput, toLocalInput } from './ItemSettingsDialog';
import type { ClassContent, ContentItem, ContentSection, CourseTemplate, TemplateResult } from './types';
import type { CourseEditor } from './useCourseContent';

interface DialogBase {
  editor: CourseEditor;
  onClose: () => void;
}

export function SectionDialog({ section, position, editor, onClose }: DialogBase & { section?: ContentSection; position?: number }) {
  const { t } = useTranslation();
  const [title, setTitle] = useState(section?.title ?? '');
  const [description, setDescription] = useState(section?.description ?? '');
  const [from, setFrom] = useState(toLocalInput(section?.availableFrom));
  const [isHidden, setIsHidden] = useState(section?.isHidden ?? false);

  function save(e: FormEvent) {
    e.preventDefault();
    void editor.change
      .mutateAsync({
        method: section ? 'put' : 'post',
        path: section ? `/sections/${section.id}` : '/sections',
        body: { title: title.trim(), description: description.trim() || null, isHidden, availableFrom: fromLocalInput(from), position },
      })
      .then(onClose, () => undefined);
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={section ? t('course.editSection') : t('course.addSection')}>
      <form onSubmit={save} className="space-y-4">
        <Input label={t('course.sectionName')} value={title} maxLength={200} required autoFocus onChange={(e) => setTitle(e.target.value)} />
        <Textarea label={t('course.field.description')} rows={3} maxLength={2000} value={description} onChange={(e) => setDescription(e.target.value)} />
        <Input label={t('course.field.from')} type="datetime-local" value={from} onChange={(e) => setFrom(e.target.value)} />
        <Checkbox checked={isHidden} onCheckedChange={setIsHidden} label={t('course.sectionHidden')} />
        <div className="flex justify-end gap-2">
          <Button type="button" variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" variant="accent" loading={editor.change.isPending} disabled={!title.trim()}>{t('common.save')}</Button>
        </div>
      </form>
    </Dialog>
  );
}

export function MoveDialog({ content, itemIds, editor, onClose }: DialogBase & { content: ClassContent; itemIds: string[] }) {
  const { t } = useTranslation();
  const [target, setTarget] = useState('');
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={t('course.moveTitle', { count: itemIds.length })} size="sm">
      <div className="space-y-4">
        <Select label={t('course.moveTarget')} value={target} onValueChange={setTarget} options={content.sections.map((s) => ({ value: s.id, label: s.title ?? '' }))} />
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          <Button variant="accent" disabled={!target} loading={editor.change.isPending} onClick={() => void editor.bulk('Move', { itemIds, targetSectionId: target }).then(onClose, () => undefined)}>
            {t('course.move')}
          </Button>
        </div>
      </div>
    </Dialog>
  );
}

/** Deleting the record itself always shows how much student work hangs on it. */
export function DeleteRecordDialog({ content, item, editor, onClose }: DialogBase & { content: ClassContent; item: ContentItem }) {
  const { t } = useTranslation();
  const impact = useQuery({
    queryKey: ['course-delete-impact', item.id],
    queryFn: async () =>
      (await api.get<{ submissions: number; gradedSubmissions: number; attempts: number; completedStudents: number }>(
        `/classes/${content.classGroupId}/content/items/${item.id}/delete-impact`
      )).data,
    staleTime: 0,
  });
  const work = (impact.data?.submissions ?? 0) + (impact.data?.attempts ?? 0);
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={t('course.deleteTitle', { title: item.title ?? '' })} size="sm">
      <div className="space-y-4 text-ds-sm text-fg">
        {impact.isLoading ? (
          <CardSkeleton rows={2} />
        ) : impact.isError ? (
          <p className="text-danger">{extractErrorMessage(impact.error)}</p>
        ) : (
          <>
            <p>{work > 0 ? t('course.deleteWork', { count: work, graded: impact.data?.gradedSubmissions ?? 0 }) : t('course.deleteNoWork')}</p>
            <p className="text-fg-secondary">{t('course.deleteRestore')}</p>
          </>
        )}
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          <Button
            variant="danger"
            disabled={!impact.isSuccess}
            loading={editor.change.isPending}
            onClick={() =>
              void editor.change
                .mutateAsync({ method: 'delete', path: `/items/${item.id}`, params: { contentVersion: content.version, confirmedStudentWork: work } })
                .then(onClose, () => undefined)
            }
          >
            {t('course.deleteForever')}
          </Button>
        </div>
      </div>
    </Dialog>
  );
}

export function ShiftDatesDialog({ editor, onClose }: DialogBase) {
  const { t } = useTranslation();
  const [days, setDays] = useState('7');
  const value = Number(days);
  const isValid = Number.isInteger(value) && value !== 0 && Math.abs(value) <= 730;
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={t('course.tools.shift')} description={t('course.tools.shiftHint')} size="sm">
      <form
        className="space-y-4"
        onSubmit={(e) => {
          e.preventDefault();
          if (isValid) void editor.change.mutateAsync({ method: 'post', path: '/shift-dates', body: { days: value } }).then(onClose, () => undefined);
        }}
      >
        <Input label={t('course.tools.shiftDays')} type="number" min={-730} max={730} value={days} onChange={(e) => setDays(e.target.value)} />
        <div className="flex justify-end gap-2">
          <Button type="button" variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" variant="accent" disabled={!isValid} loading={editor.change.isPending}>{t('course.tools.shiftRun')}</Button>
        </div>
      </form>
    </Dialog>
  );
}

export function CopyDialog({ classId, classes, editor, onClose }: DialogBase & { classId: string; classes: { id: string; code: string; name: string }[] }) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const [sourceId, setSourceId] = useState('');
  const [chosen, setChosen] = useState<string[]>([]);
  const source = useQuery({
    queryKey: ['course-content', sourceId, '', false],
    queryFn: async () => (await api.get<ClassContent>(`/classes/${sourceId}/content`)).data,
    enabled: Boolean(sourceId),
  });
  const others = classes.filter((c) => c.id !== classId);
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={t('course.tools.copy')} description={t('course.tools.copyHint')}>
      <div className="space-y-4">
        <Select
          label={t('course.tools.sourceClass')}
          value={sourceId}
          onValueChange={(id) => {
            setSourceId(id);
            setChosen([]);
          }}
          options={others.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
        />
        {source.isLoading && <CardSkeleton rows={3} />}
        {source.isError && <p className="text-ds-sm text-danger">{extractErrorMessage(source.error)}</p>}
        {source.data && (source.data.sections.length === 0 ? (
          <EmptyState title={t('course.empty')} />
        ) : (
          <div className="max-h-64 space-y-2 overflow-y-auto">
            <Checkbox checked={chosen.length === 0} onCheckedChange={() => setChosen([])} label={t('course.tools.everything')} />
            {source.data.sections.map((s) => (
              <Checkbox
                key={s.id}
                checked={chosen.includes(s.id)}
                onCheckedChange={(on) => setChosen((list) => (on ? [...list, s.id] : list.filter((id) => id !== s.id)))}
                label={`${s.title} (${s.items.length})`}
              />
            ))}
          </div>
        ))}
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          <Button
            variant="accent"
            disabled={!source.data?.sections.length}
            loading={editor.change.isPending}
            onClick={() =>
              void editor.change
                .mutateAsync({ method: 'post', path: '/copy', body: { sourceClassGroupId: sourceId, sectionIds: chosen } })
                .then((result) => {
                  toast({ tone: 'success', title: t('course.tools.copied'), description: result.skipped > 0 ? t('course.tools.skipped', { count: result.skipped }) : undefined });
                  onClose();
                }, () => undefined)
            }
          >
            {t('course.tools.copyRun')}
          </Button>
        </div>
      </div>
    </Dialog>
  );
}

export function TemplateDialog({ content, editor, onClose }: DialogBase & { content: ClassContent }) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const [name, setName] = useState(content.courseName);
  const [preview, setPreview] = useState<TemplateResult | null>(null);
  const templates = useQuery({
    queryKey: ['course-templates'],
    queryFn: async () => (await api.get<CourseTemplate[]>('/course-templates')).data,
  });
  const template = templates.data?.find((x) => x.courseName === content.courseName);
  const showError = (error: unknown) =>
    toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(error) });

  const save = useMutation({
    mutationFn: async () => api.post(`/classes/${content.classGroupId}/content/template`, { name: name.trim() }),
    onSuccess: () => {
      toast({ tone: 'success', title: t('course.tools.templateSaved') });
      void templates.refetch();
    },
    onError: showError,
  });
  const apply = useMutation({
    mutationFn: async (run: boolean) =>
      (await api.post<TemplateResult>(`/classes/${content.classGroupId}/content/apply-template`, { version: content.version, templateId: template!.id, apply: run })).data,
    onSuccess: (result) => {
      if (!result.applied) {
        setPreview(result);
        return;
      }
      editor.refresh();
      toast({ tone: 'success', title: t('course.tools.templateApplied') });
      onClose();
    },
    onError: showError,
  });
  const changes = preview?.changes.filter((c) => c.change === 'Add' || c.change === 'Update') ?? [];

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={t('course.tools.template')} description={t('course.tools.templateHint', { course: content.courseName })}>
      <div className="space-y-6">
        <section className="space-y-3">
          <h3 className="text-ds-sm font-semibold text-fg">{t('course.tools.templateApply')}</h3>
          {templates.isLoading ? (
            <CardSkeleton rows={2} />
          ) : !template ? (
            <p className="text-ds-sm text-fg-secondary">{t('course.tools.noTemplate')}</p>
          ) : preview ? (
            <>
              <ul className="max-h-56 divide-y divide-border-subtle overflow-y-auto rounded-card border border-border text-ds-sm">
                {preview.changes.map((c, i) => (
                  <li key={i} className="flex justify-between gap-3 px-3 py-2">
                    <span className="min-w-0 truncate text-fg">{`${c.sectionTitle} / ${c.itemTitle}`}</span>
                    <span className="shrink-0 text-ds-xs text-fg-secondary">{t(`course.change.${c.change}`)}</span>
                  </li>
                ))}
              </ul>
              <Button variant="accent" size="sm" disabled={changes.length === 0} loading={apply.isPending} onClick={() => apply.mutate(true)}>
                {t('course.tools.templateRun', { count: changes.length })}
              </Button>
            </>
          ) : (
            <div className="flex flex-wrap items-center justify-between gap-3">
              <span className="text-ds-sm text-fg">
                {`${template.name} · ${t('course.tools.templateSize', { sections: template.sectionCount, items: template.itemCount, version: template.version })}`}
              </span>
              <Button variant="secondary" size="sm" loading={apply.isPending} onClick={() => apply.mutate(false)}>{t('course.tools.templatePreview')}</Button>
            </div>
          )}
        </section>
        <section className="space-y-3 border-t border-border-subtle pt-4">
          <h3 className="text-ds-sm font-semibold text-fg">{template ? t('course.tools.templateReplace') : t('course.tools.templateCreate')}</h3>
          <Input label={t('course.tools.templateName')} value={name} maxLength={200} onChange={(e) => setName(e.target.value)} />
          <Button variant="secondary" size="sm" disabled={!name.trim()} loading={save.isPending} onClick={() => save.mutate()}>{t('course.tools.templateSave')}</Button>
        </section>
      </div>
    </Dialog>
  );
}
