import { useQuery } from '@tanstack/react-query';
import { Paperclip } from 'lucide-react';
import { useEffect, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { downloadSignedAttachment } from '../../components/student/AssignmentSubmissionUploader';
import { Badge, Button, Textarea, useToast } from '../../components/ui';
import { api, extractErrorMessage } from '../../lib/api';
import type { FileAssetDto } from '../../lib/files';
import type { AssignmentAttachmentDto } from '../../lib/types';
import { ResourceLink } from '../center/ResourceLink';
import { QueryView, useAction, useFormat } from '../center/shared';
import { FileDropzone } from '../course/FileDropzone';

interface Work {
  briefFiles: FileAssetDto[];
  versions: Array<{ versionNumber: number; submittedAt: string; isLate: boolean; textContent?: string | null; fileUrl?: string | null; files: AssignmentAttachmentDto[] }>;
  comments: Array<{ id: string; authorName: string; isMine: boolean; body: string; createdAt: string }>;
  returnedFiles: FileAssetDto[];
}

/** One student's work: the brief, every hand-in with its receipt time, files the teacher returned and the private conversation. */
export function StudentWorkPanel({ assignmentId, studentId, isTeacher = false, hideNames = false }: { assignmentId: string; studentId: string; isTeacher?: boolean; hideNames?: boolean }) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const { dateTime } = useFormat();
  const [body, setBody] = useState('');
  useEffect(() => setBody(''), [assignmentId, studentId]);
  const key = ['student-work', assignmentId, studentId];
  const base = `/assignments/${assignmentId}/work/${studentId}`;
  const query = useQuery({ queryKey: key, queryFn: async () => (await api.get<Work>(base)).data });
  const comment = useAction(() => api.post(`${base}/comments`, { body: body.trim() }), { refresh: [key], onDone: () => setBody('') });
  const download = (file: AssignmentAttachmentDto) =>
    void downloadSignedAttachment(file).catch((e: unknown) => toast({ tone: 'danger', title: t('center.actionFailed'), description: extractErrorMessage(e) }));

  return (
    <QueryView query={query}>
      {(work) => (
        <div className="space-y-5">
          {work.briefFiles.length > 0 && <Section title={t('center.work.briefFiles')}><FileList files={work.briefFiles} /></Section>}

          {work.versions.length > 0 && (
            <Section title={t('center.work.history')}>
              <ol className="space-y-3">
                {[...work.versions].sort((a, b) => b.versionNumber - a.versionNumber).map((v, index) => (
                  <li key={v.versionNumber} className="space-y-1.5 rounded-control border border-border p-3 text-ds-sm">
                    <p className="flex flex-wrap items-center gap-2">
                      <span className="font-medium text-fg">{t('center.work.version', { number: v.versionNumber })}</span>
                      <span className="tabular-nums text-fg-secondary">{dateTime(v.submittedAt)}</span>
                      {index === 0 && <Badge tone="success">{t('center.work.latest')}</Badge>}
                      {v.isLate && <Badge tone="warning">{t('center.work.late')}</Badge>}
                    </p>
                    {v.textContent && (
                      <details>
                        <summary className="cursor-pointer text-fg-secondary">{t('center.work.showText')}</summary>
                        <p className="mt-1 whitespace-pre-wrap break-words text-fg">{v.textContent}</p>
                      </details>
                    )}
                    {v.fileUrl && <ResourceLink url={v.fileUrl} name="link" className="block break-all text-left text-accent underline">{v.fileUrl}</ResourceLink>}
                    {v.files.map((f) => (
                      <button key={f.id} type="button" onClick={() => download(f)} className="flex max-w-full items-center gap-1.5 text-accent underline">
                        <Paperclip className="h-3.5 w-3.5 shrink-0" aria-hidden="true" /><span className="truncate">{f.fileName}</span>
                      </button>
                    ))}
                  </li>
                ))}
              </ol>
            </Section>
          )}

          {isTeacher ? work.versions.length > 0 && <ReturnedFiles key={studentId} files={work.returnedFiles} base={base} queryKey={key} /> : work.returnedFiles.length > 0 && (
            <Section title={t('center.work.returned')}><FileList files={work.returnedFiles} /></Section>
          )}

          <Section title={t('center.work.comments')}>
            <p className="text-ds-xs text-fg-secondary">{t('center.work.commentsHint')}</p>
            {work.comments.length > 0 && (
              <ol className="space-y-2" aria-live="polite">
                {work.comments.map((c) => (
                  <li key={c.id} className="rounded-control bg-surface-hover p-3">
                    <p className="text-ds-xs text-fg-secondary">{hideNames && !c.isMine ? t('center.work.student') : c.authorName} · {dateTime(c.createdAt)}</p>
                    <p className="whitespace-pre-wrap break-words text-ds-sm text-fg">{c.body}</p>
                  </li>
                ))}
              </ol>
            )}
            <form className="space-y-2" onSubmit={(e: FormEvent) => { e.preventDefault(); if (body.trim()) comment.mutate(); }}>
              <Textarea aria-label={t('center.work.writeComment')} placeholder={t('center.work.writeComment')} rows={2} maxLength={2000} value={body} onChange={(e) => setBody(e.target.value)} />
              <div className="flex justify-end"><Button type="submit" size="sm" variant="secondary" loading={comment.isPending} disabled={!body.trim()}>{t('center.feedback.send')}</Button></div>
            </form>
          </Section>
        </div>
      )}
    </QueryView>
  );
}

function ReturnedFiles({ files, base, queryKey }: { files: FileAssetDto[]; base: string; queryKey: string[] }) {
  const { t } = useTranslation();
  const [draft, setDraft] = useState(files);
  const [isUploading, setIsUploading] = useState(false);
  useEffect(() => setDraft(files), [files]);
  const save = useAction(() => api.put(`${base}/returned-files`, { fileIds: draft.map((f) => f.id) }), { refresh: [queryKey], success: t('center.saved') });
  const isChanged = draft.map((f) => f.id).join() !== files.map((f) => f.id).join();
  return (
    <Section title={t('center.work.returned')}>
      <FileDropzone files={draft} onChange={setDraft} onBusyChange={setIsUploading} />
      {isChanged && <div className="flex justify-end"><Button size="sm" loading={save.isPending} disabled={isUploading} onClick={() => save.mutate()}>{t('center.work.returnFiles')}</Button></div>}
    </Section>
  );
}

function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return <section className="space-y-2"><h3 className="text-ds-sm font-semibold text-fg">{title}</h3>{children}</section>;
}

function FileList({ files }: { files: FileAssetDto[] }) {
  return (
    <ul className="space-y-1">
      {files.map((f) => (
        <li key={f.id}>
          <ResourceLink url={f.url} name={f.fileName} className="flex max-w-full items-center gap-1.5 text-ds-sm text-accent underline">
            <Paperclip className="h-3.5 w-3.5 shrink-0" aria-hidden="true" /><span className="truncate">{f.fileName}</span>
          </ResourceLink>
        </li>
      ))}
    </ul>
  );
}
