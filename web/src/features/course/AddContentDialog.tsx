import { useMutation, useQuery } from '@tanstack/react-query';
import { CalendarClock, ClipboardCheck, FileUp, Heading, Link2, MessageCircle, NotebookPen, PlayCircle, RotateCcw, ScrollText, type LucideIcon } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Button, CardSkeleton, Dialog, EmptyState, Input, Textarea, useToast } from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import { isWebUrl, toEmbedUrl, type FileAssetDto } from '../../lib/files';
import { FileDropzone } from './FileDropzone';
import { formatDateTime } from './itemMeta';
import { RichTextEditor } from './RichTextEditor';
import type { ContentCandidates, ContentSection } from './types';
import type { CourseEditor } from './useCourseContent';

type Choice = 'File' | 'Link' | 'Video' | 'Page' | 'Label' | 'Assignment' | 'Exam' | 'DiscussionTopic' | 'OnlineSession' | 'Removed';

const CHOICES: { id: Choice; icon: LucideIcon }[] = [
  { id: 'File', icon: FileUp },
  { id: 'Link', icon: Link2 },
  { id: 'Video', icon: PlayCircle },
  { id: 'Page', icon: ScrollText },
  { id: 'Label', icon: Heading },
  { id: 'Assignment', icon: NotebookPen },
  { id: 'Exam', icon: ClipboardCheck },
  { id: 'DiscussionTopic', icon: MessageCircle },
  { id: 'OnlineSession', icon: CalendarClock },
  { id: 'Removed', icon: RotateCcw },
];

export function AddContentDialog({ classId, section, editor, onClose }: { classId: string; section: ContentSection; editor: CourseEditor; onClose: () => void }) {
  const { t } = useTranslation();
  const [choice, setChoice] = useState<Choice | null>(null);
  return (
    <Dialog
      open
      onOpenChange={(open) => !open && onClose()}
      title={choice ? t(`course.add.${choice}`) : t('course.addContent')}
      description={t('course.add.into', { section: section.title })}
      size="lg"
    >
      {!choice ? (
        <ul className="grid grid-cols-2 gap-2 sm:grid-cols-3">
          {CHOICES.map(({ id, icon: Icon }) => (
            <li key={id}>
              <button
                type="button"
                onClick={() => setChoice(id)}
                className="flex h-full w-full flex-col items-start gap-2 rounded-card border border-border p-3 text-left text-ds-sm font-medium text-fg hover:border-accent hover:bg-surface-hover"
              >
                <Icon className="h-5 w-5 text-accent" aria-hidden="true" />
                {t(`course.add.${id}`)}
              </button>
            </li>
          ))}
        </ul>
      ) : choice === 'Exam' || choice === 'DiscussionTopic' || choice === 'OnlineSession' || choice === 'Removed' ? (
        <ExistingContent classId={classId} section={section} choice={choice} editor={editor} onBack={() => setChoice(null)} onClose={onClose} />
      ) : (
        <NewContent classId={classId} section={section} choice={choice} editor={editor} onBack={() => setChoice(null)} onClose={onClose} />
      )}
    </Dialog>
  );
}

function defaultDueDate(): string {
  const date = new Date(Date.now() + 7 * 86_400_000);
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}T23:59`;
}

function NewContent({ classId, section, choice, editor, onBack, onClose }: { classId: string; section: ContentSection; choice: Choice; editor: CourseEditor; onBack: () => void; onClose: () => void }) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const [title, setTitle] = useState('');
  const [url, setUrl] = useState('');
  const [description, setDescription] = useState('');
  const [body, setBody] = useState('');
  const [files, setFiles] = useState<FileAssetDto[]>([]);
  const [asOne, setAsOne] = useState(false);
  const [isUploading, setIsUploading] = useState(false);
  const [dueAt, setDueAt] = useState(defaultDueDate);
  const [maxScore, setMaxScore] = useState('10');

  const save = useMutation({
    mutationFn: async () => {
      const add = (value: Record<string, unknown>, version?: number) =>
        editor.change.mutateAsync({ method: 'post', path: '/items', body: { sectionId: section.id, ...value, ...(version ? { version } : {}) } });
      const material = (value: Record<string, unknown>) => ({ type: 'Material', material: { description: description.trim() || null, ...value } });
      if (choice === 'File') {
        if (files.length === 1 || asOne) {
          await add(material({ title: title.trim() || stripExtension(files[0].fileName), type: 'File', fileIds: files.map((f) => f.id) }));
          return;
        }

        // One item per file, each based on the version the previous one produced.
        let version: number | undefined;
        for (const file of files) {
          version = (await add(material({ title: stripExtension(file.fileName), type: 'File', fileIds: [file.id] }), version)).version;
        }
      } else if (choice === 'Link' || choice === 'Video') {
        await add(material({ title: title.trim(), type: choice, url: url.trim() }));
      } else if (choice === 'Assignment') {
        const created = await api
          .post<{ id: string }>(`/classes/${classId}/assignments`, {
            title: title.trim(),
            description: description.trim() || null,
            dueAt: new Date(dueAt).toISOString(),
            maxScore: Number(maxScore),
            allowLateSubmission: true,
          })
          .catch((error) => {
            toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(error) });
            throw error;
          });
        await add({ type: 'Assignment', referenceId: created.data.id });
      } else {
        await add({ type: choice, title: title.trim(), body: body || null });
      }
    },
    onSuccess: onClose,
  });

  const needsTitle = choice !== 'File';
  const isValid =
    (!needsTitle || title.trim().length > 0) &&
    (choice !== 'File' || (files.length > 0 && !isUploading)) &&
    ((choice !== 'Link' && choice !== 'Video') || isWebUrl(url.trim())) &&
    (choice !== 'Assignment' || (Boolean(dueAt) && Number(maxScore) > 0));

  return (
    <form
      className="space-y-4"
      onSubmit={(e) => {
        e.preventDefault();
        if (isValid) save.mutate();
      }}
    >
      {choice === 'File' && (
        <>
          <FileDropzone files={files} onChange={(update) => setFiles(update)} onBusyChange={setIsUploading} />
          {files.length > 1 && (
            <label className="flex items-center gap-2 text-ds-sm text-fg">
              <input type="checkbox" checked={asOne} onChange={(e) => setAsOne(e.target.checked)} className="h-4 w-4 accent-[var(--accent)]" />
              {t('course.upload.asOne')}
            </label>
          )}
        </>
      )}
      {(needsTitle || files.length === 1 || asOne) && (
        <Input
          label={t('course.field.title')}
          value={title}
          maxLength={200}
          required={needsTitle}
          placeholder={choice === 'File' && files[0] ? stripExtension(files[0].fileName) : undefined}
          onChange={(e) => setTitle(e.target.value)}
        />
      )}
      {(choice === 'Link' || choice === 'Video') && (
        <Input
          label={t('course.field.url')}
          value={url}
          type="url"
          required
          placeholder="https://"
          hint={choice === 'Video' ? (url && isWebUrl(url) && !toEmbedUrl(url) ? t('course.field.videoOpensOutside') : t('course.field.videoHint')) : undefined}
          onChange={(e) => setUrl(e.target.value)}
        />
      )}
      {choice === 'Assignment' && (
        <div className="grid gap-4 sm:grid-cols-2">
          <Input label={t('course.field.dueAt')} type="datetime-local" value={dueAt} required onChange={(e) => setDueAt(e.target.value)} />
          <Input label={t('course.field.maxScore')} type="number" min={1} step="0.5" value={maxScore} required onChange={(e) => setMaxScore(e.target.value)} />
        </div>
      )}
      {(choice === 'Page' || choice === 'Label') && <RichTextEditor label={t('course.field.body')} value={body} onChange={setBody} />}
      {(choice === 'File' || choice === 'Link' || choice === 'Video' || choice === 'Assignment') && (
        <Textarea label={t('course.field.description')} rows={3} maxLength={2000} value={description} onChange={(e) => setDescription(e.target.value)} />
      )}
      <div className="flex justify-between gap-2">
        <Button type="button" variant="text" onClick={onBack}>{t('common.back')}</Button>
        <Button type="submit" variant="accent" loading={save.isPending} disabled={!isValid}>{t('course.add.submit')}</Button>
      </div>
    </form>
  );
}

function stripExtension(name: string): string {
  return name.replace(/\.[^.]+$/, '');
}

function ExistingContent({ classId, section, choice, editor, onBack, onClose }: { classId: string; section: ContentSection; choice: Choice; editor: CourseEditor; onBack: () => void; onClose: () => void }) {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const [search, setSearch] = useState('');
  const candidates = useQuery({
    queryKey: ['course-candidates', classId],
    queryFn: async () => (await api.get<ContentCandidates>(`/classes/${classId}/content/candidates`)).data,
  });
  const rows =
    choice === 'Removed'
      ? (candidates.data?.removed ?? []).map((r) => ({
          id: r.id,
          title: r.title,
          note: r.isSection ? t('course.sectionKind') : t(`course.type.${r.type === 'Material' ? 'File' : r.type}`),
          run: () => editor.bulk('Restore', r.isSection ? { sectionIds: [r.id] } : { itemIds: [r.id] }),
        }))
      : (candidates.data?.available ?? [])
          .filter((c) => c.type === choice)
          .map((c) => ({
            id: c.referenceId,
            title: c.title || t(`course.type.${c.type}`),
            note: [c.date ? formatDateTime(c.date, locale) : '', c.isAssignedToClass ? '' : t('course.add.willAssign')].filter(Boolean).join(' · '),
            run: () => editor.change.mutateAsync({ method: 'post', path: '/items', body: { sectionId: section.id, type: c.type, referenceId: c.referenceId } }),
          }));
  const shown = rows.filter((r) => r.title.toLocaleLowerCase().includes(search.trim().toLocaleLowerCase()));

  return (
    <div className="space-y-4">
      <Input label={t('course.field.search')} value={search} onChange={(e) => setSearch(e.target.value)} />
      {candidates.isLoading ? (
        <CardSkeleton rows={3} />
      ) : shown.length === 0 ? (
        <EmptyState title={t('course.add.nothingFound')} description={choice === 'Removed' ? undefined : t(`course.add.createFirst.${choice}`)} />
      ) : (
        <ul className="max-h-80 divide-y divide-border-subtle overflow-y-auto rounded-card border border-border">
          {shown.map((row) => (
            <li key={row.id} className="flex items-center gap-3 px-3 py-2.5">
              <div className="min-w-0 flex-1">
                <p className="truncate text-ds-sm font-medium text-fg">{row.title}</p>
                {row.note && <p className="text-ds-xs text-fg-secondary">{row.note}</p>}
              </div>
              <Button size="sm" variant="secondary" disabled={editor.isBusy} onClick={() => void row.run().then(onClose, () => undefined)}>
                {choice === 'Removed' ? t('course.restore') : t('course.add.pick')}
              </Button>
            </li>
          ))}
        </ul>
      )}
      <div className="flex justify-between gap-2">
        <Button variant="text" onClick={onBack}>{t('common.back')}</Button>
        {choice === 'Exam' && (
          <Link to={to('/teacher/exams')} className="self-center text-ds-sm font-medium text-accent hover:underline">{t('course.add.newExam')}</Link>
        )}
      </div>
    </div>
  );
}
