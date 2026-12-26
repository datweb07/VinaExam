import { Plus, X } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, CardSkeleton, Dialog, IconButton, Input, Select, Textarea } from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { isWebUrl, libraryPath, type FileAssetDto } from '../../lib/files';
import { FileDropzone } from './FileDropzone';
import { accessSummary } from './itemMeta';
import { RichTextEditor } from './RichTextEditor';
import type { ClassContent, ContentCompletionRule, ContentItem, ContentVisibility } from './types';
import { useCourseItem, type CourseEditor, type CourseViewer } from './useCourseContent';

export function toLocalInput(value?: string | null): string {
  if (!value) return '';
  const date = new Date(value);
  return new Date(date.getTime() - date.getTimezoneOffset() * 60_000).toISOString().slice(0, 16);
}

export const fromLocalInput = (value: string): string | null => (value ? new Date(value).toISOString() : null);

/** Rules that make sense for each kind; the server applies the same limits. */
function rulesFor(item: ContentItem): ContentCompletionRule[] {
  switch (item.type) {
    case 'Label':
      return ['None'];
    case 'Assignment':
    case 'Exam':
      return ['None', 'Manual', 'Submit', 'MinScore'];
    default:
      return ['None', 'Manual', 'View'];
  }
}

interface Condition {
  target: string;
  minScore: string;
}

export function ItemSettingsDialog({ content, item, viewer, editor, onClose }: { content: ClassContent; item: ContentItem; viewer: CourseViewer; editor: CourseEditor; onClose: () => void }) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const ownsText = item.type === 'Page' || item.type === 'Label';
  const detail = useCourseItem(viewer, item.id, ownsText);
  const [title, setTitle] = useState(item.title ?? '');
  const [body, setBody] = useState<string | null>(null);
  const [url, setUrl] = useState(item.material?.url ?? '');
  const [description, setDescription] = useState(item.material?.description ?? '');
  const [files, setFiles] = useState<FileAssetDto[]>(item.files);
  const [isUploading, setIsUploading] = useState(false);
  const [visibility, setVisibility] = useState<ContentVisibility>(item.visibility);
  const [from, setFrom] = useState(toLocalInput(item.availableFrom));
  const [until, setUntil] = useState(toLocalInput(item.availableUntil));
  const [rule, setRule] = useState<ContentCompletionRule>(item.completionRule);
  const [minScore, setMinScore] = useState(item.completionMinScore?.toString() ?? '');
  const [groupId, setGroupId] = useState(item.restrictedToStudyGroupId ?? 'all');
  const [conditions, setConditions] = useState<Condition[]>(
    item.prerequisites.map((p) => ({
      target: p.requiredItemId ? `item:${p.requiredItemId}` : `section:${p.requiredSectionId}`,
      minScore: p.minScore?.toString() ?? '',
    }))
  );
  useEffect(() => {
    if (detail.data) setBody((current) => current ?? detail.data.body ?? '');
  }, [detail.data]);

  const targets = [
    ...content.sections
      .filter((s) => s.id !== item.sectionId)
      .map((s) => ({ value: `section:${s.id}`, label: t('course.access.wholeSection', { title: s.title }) })),
    ...content.sections
      .flatMap((s) => s.items)
      .filter((i) => i.id !== item.id && i.completionRule !== 'None')
      .map((i) => ({ value: `item:${i.id}`, label: i.title ?? '' })),
  ];
  const isLibraryFile = item.material?.type === 'File' && (item.files.length > 0 || Boolean(libraryPath(item.material.url)));
  const materialIsValid = !item.material || (isLibraryFile ? files.length > 0 : files.length > 0 || isWebUrl(url));
  const datesAreValid = !from || !until || from < until;
  const isValid =
    (item.type === 'Label' || !ownsText || title.trim().length > 0) &&
    (!item.material || title.trim().length > 0) &&
    materialIsValid &&
    datesAreValid &&
    !isUploading &&
    (rule !== 'MinScore' || minScore !== '') &&
    conditions.every((c) => c.target);

  const summary = accessSummary(
    {
      availableFrom: fromLocalInput(from),
      availableUntil: fromLocalInput(until),
      lockReason: 'None',
      restrictedToStudyGroupId: groupId === 'all' ? null : groupId,
      prerequisites: conditions
        .filter((c) => c.target)
        .map((c) => ({ requiredTitle: targets.find((x) => x.value === c.target)?.label, minScore: c.minScore === '' ? null : Number(c.minScore) })),
    },
    t,
    locale,
    content.studyGroups.find((g) => g.id === groupId)?.name
  );

  function save() {
    void editor.change
      .mutateAsync({
        method: 'put',
        path: `/items/${item.id}`,
        body: {
          visibility,
          availableFrom: fromLocalInput(from),
          availableUntil: fromLocalInput(until),
          completionRule: rule,
          completionMinScore: rule === 'MinScore' ? Number(minScore) : null,
          restrictedToStudyGroupId: groupId === 'all' ? null : groupId,
          prerequisites: conditions.map((c) => {
            const [kind, id] = c.target.split(':');
            return {
              requiredItemId: kind === 'item' ? id : null,
              requiredSectionId: kind === 'section' ? id : null,
              minScore: kind === 'item' && c.minScore !== '' ? Number(c.minScore) : null,
            };
          }),
          ...(ownsText ? { title: title.trim(), body: body ?? undefined } : {}),
          ...(item.material
            ? {
                material: {
                  title: title.trim(),
                  type: item.material.type,
                  url: files.length > 0 ? null : url.trim(),
                  description: description.trim() || null,
                  fileIds: files.map((f) => f.id),
                },
              }
            : {}),
        },
      })
      .then(onClose, () => undefined);
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={t('course.settingsOf', { title: item.title ?? '' })} size="lg">
      <form
        className="space-y-6"
        onSubmit={(e) => {
          e.preventDefault();
          if (isValid) save();
        }}
      >
        {(ownsText || item.material) && (
          <div className="space-y-4">
            <Input label={t('course.field.title')} value={title} maxLength={200} onChange={(e) => setTitle(e.target.value)} />
            {ownsText &&
              (body === null ? <CardSkeleton rows={3} /> : <RichTextEditor label={t('course.field.body')} value={body} onChange={setBody} />)}
            {item.material && (item.material.type === 'File' ? (
              <>
                <FileDropzone files={files} onChange={(update) => setFiles(update)} onBusyChange={setIsUploading} />
                {!isLibraryFile && files.length === 0 && <Input label={t('course.field.url')} value={url} onChange={(e) => setUrl(e.target.value)} />}
              </>
            ) : (
              <Input label={t('course.field.url')} type="url" value={url} onChange={(e) => setUrl(e.target.value)} />
            ))}
            {item.material && <Textarea label={t('course.field.description')} rows={3} maxLength={2000} value={description} onChange={(e) => setDescription(e.target.value)} />}
          </div>
        )}

        <fieldset className="space-y-4">
          <legend className="mb-2 text-ds-sm font-semibold text-fg">{t('course.access.title')}</legend>
          <div className="grid gap-4 sm:grid-cols-2">
            <Select
              label={t('course.field.visibility')}
              value={visibility}
              onValueChange={(v) => setVisibility(v as ContentVisibility)}
              options={(['Visible', 'Hidden', 'LinkOnly'] as const).map((v) => ({ value: v, label: t(`course.visibility.${v}`) }))}
            />
            {content.studyGroups.length > 0 && (
              <Select
                label={t('course.field.group')}
                value={groupId}
                onValueChange={setGroupId}
                options={[{ value: 'all', label: t('course.access.everyone') }, ...content.studyGroups.map((g) => ({ value: g.id, label: g.name }))]}
              />
            )}
            <Input label={t('course.field.from')} type="datetime-local" value={from} onChange={(e) => setFrom(e.target.value)} />
            <Input label={t('course.field.until')} type="datetime-local" value={until} error={datesAreValid ? undefined : t('course.access.datesInvalid')} onChange={(e) => setUntil(e.target.value)} />
          </div>
          <div className="space-y-2">
            {conditions.map((condition, index) => (
              <div key={index} className="flex items-end gap-2">
                <Select
                  className="min-w-0 flex-1"
                  label={index === 0 ? t('course.access.mustFinish') : undefined}
                  value={condition.target}
                  onValueChange={(target) => setConditions((list) => list.map((c, i) => (i === index ? { ...c, target } : c)))}
                  options={targets}
                />
                {condition.target.startsWith('item:') && (
                  <div className="w-28">
                    <Input
                      label={index === 0 ? t('course.access.minScore') : undefined}
                      aria-label={t('course.access.minScore')}
                      type="number"
                      min={0}
                      step="0.25"
                      value={condition.minScore}
                      onChange={(e) => setConditions((list) => list.map((c, i) => (i === index ? { ...c, minScore: e.target.value } : c)))}
                    />
                  </div>
                )}
                <IconButton type="button" aria-label={t('course.access.removeCondition')} onClick={() => setConditions((list) => list.filter((_, i) => i !== index))}>
                  <X className="h-4 w-4" aria-hidden="true" />
                </IconButton>
              </div>
            ))}
            <Button type="button" variant="text" size="sm" leftIcon={<Plus className="h-4 w-4" />} disabled={targets.length === 0} onClick={() => setConditions((list) => [...list, { target: '', minScore: '' }])}>
              {t('course.access.addCondition')}
            </Button>
          </div>
          <p className="rounded-control bg-surface px-3 py-2 text-ds-sm text-fg">
            {summary.length > 0 ? summary.join(' · ') : t('course.access.always')}
          </p>
        </fieldset>

        {rulesFor(item).length > 1 && (
          <div className="grid gap-4 sm:grid-cols-2">
            <Select
              label={t('course.field.completion')}
              value={rule}
              onValueChange={(v) => setRule(v as ContentCompletionRule)}
              options={rulesFor(item).map((r) => ({ value: r, label: t(`course.rule.${r}`) }))}
            />
            {rule === 'MinScore' && <Input label={t('course.access.minScore')} type="number" min={0} step="0.25" value={minScore} onChange={(e) => setMinScore(e.target.value)} />}
          </div>
        )}

        <div className="flex justify-end gap-2">
          <Button type="button" variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" variant="accent" loading={editor.change.isPending} disabled={!isValid || (ownsText && body === null)}>{t('common.save')}</Button>
        </div>
      </form>
    </Dialog>
  );
}
