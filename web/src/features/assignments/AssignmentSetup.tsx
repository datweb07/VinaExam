import { useQuery } from '@tanstack/react-query';
import { Trash2 } from 'lucide-react';
import { useEffect, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Checkbox, Dialog, IconButton, Input, Select, Switch, Tabs, Textarea } from '../../components/ui';
import { api } from '../../lib/api';
import type { FileAssetDto } from '../../lib/files';
import type { ClassEnrollmentDetailDto } from '../../lib/types';
import { QueryView, useAction, useFormat } from '../center/shared';
import { FileDropzone } from '../course/FileDropzone';

interface Override { id: string; studentId?: string | null; studyGroupId?: string | null; name: string; dueAt?: string | null; cutoffAt?: string | null; extraSubmissions: number }
interface Workflow {
  id: string; classGroupId: string; title: string; description?: string | null; dueAt: string; maxScore: number;
  allowLateSubmission: boolean; latePenaltyPercentPerDay: number; allowResubmission: boolean;
  settings: {
    isDraft: boolean; opensAt?: string | null; cutoffAt?: string | null; allowedSubmissionKinds: string; allowedFileExtensions?: string[] | null;
    maxFiles: number; maxSubmissions: number; onlyForOverrides: boolean;
  };
  files: FileAssetDto[];
  overrides: Override[];
}

export const KINDS = ['Text', 'File', 'Link'] as const;
export function parseKinds(value: string | null | undefined): string[] {
  return !value || value === 'Any' ? [...KINDS] : value.split(',').map((k) => k.trim());
}

function toLocal(iso?: string | null): string {
  if (!iso) return '';
  const d = new Date(iso);
  return new Date(d.getTime() - d.getTimezoneOffset() * 60_000).toISOString().slice(0, 16);
}
const toIso = (local: string) => (local ? new Date(local).toISOString() : null);

export function AssignmentSetupDialog({ assignmentId, onClose }: { assignmentId: string; onClose: () => void }) {
  const { t } = useTranslation();
  const key = ['assignment-workflow', assignmentId];
  const query = useQuery({ queryKey: key, queryFn: async () => (await api.get<Workflow>(`/assignments/${assignmentId}/workflow`)).data });
  return (
    <Dialog open size="lg" onOpenChange={(open) => !open && onClose()} title={t('center.work.setup')}>
      <div className="max-h-[70vh] overflow-y-auto pr-1">
        <QueryView query={query}>
          {(data) => (
            <Tabs
              items={[
                { value: 'settings', label: t('center.work.settings'), content: <SettingsForm data={data} queryKey={key} onClose={onClose} /> },
                { value: 'overrides', label: t('center.work.overrides', { count: data.overrides.length }), content: <Overrides data={data} queryKey={key} /> },
              ]}
            />
          )}
        </QueryView>
      </div>
    </Dialog>
  );
}

function SettingsForm({ data, queryKey, onClose }: { data: Workflow; queryKey: string[]; onClose: () => void }) {
  const { t } = useTranslation();
  const [form, setForm] = useState(() => toForm(data));
  const [files, setFiles] = useState(data.files);
  const [isUploading, setIsUploading] = useState(false);
  useEffect(() => {
    setForm(toForm(data));
    setFiles(data.files);
  }, [data]);
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));

  const save = useAction(
    () => api.put(`/assignments/${data.id}/workflow`, {
      title: form.title.trim(),
      description: form.description.trim() || null,
      dueAt: toIso(form.dueAt),
      maxScore: Number(form.maxScore),
      allowLateSubmission: form.allowLate,
      latePenaltyPercentPerDay: Number(form.latePenalty) || 0,
      allowResubmission: form.allowResubmission,
      settings: {
        isDraft: form.isDraft,
        opensAt: toIso(form.opensAt),
        cutoffAt: toIso(form.cutoffAt),
        allowedSubmissionKinds: form.kinds.join(', '),
        allowedFileExtensions: form.extensions.split(/[\s,;]+/).map((e) => e.replace(/^\./, '').toLowerCase()).filter(Boolean),
        maxFiles: Number(form.maxFiles),
        maxSubmissions: Number(form.maxSubmissions) || 0,
        onlyForOverrides: form.onlyForOverrides,
      },
      fileIds: files.map((f) => f.id),
    }),
    { refresh: [queryKey, ['teacher-assignments'], ['class-assignments'], ['assignments'], ['class-content']], success: t('center.saved'), onDone: onClose }
  );

  return (
    <form className="space-y-4" onSubmit={(e: FormEvent) => { e.preventDefault(); save.mutate(); }}>
      <Input label={t('center.work.title')} required maxLength={250} value={form.title} onChange={(e) => set({ title: e.target.value })} />
      <Textarea label={t('center.work.description')} rows={4} maxLength={8000} value={form.description} onChange={(e) => set({ description: e.target.value })} />
      <div className="grid gap-4 sm:grid-cols-2">
        <Input type="datetime-local" label={t('center.work.opensAt')} value={form.opensAt} onChange={(e) => set({ opensAt: e.target.value })} />
        <Input type="datetime-local" required label={t('center.work.dueAt')} value={form.dueAt} onChange={(e) => set({ dueAt: e.target.value })} />
        <Input type="datetime-local" label={t('center.work.cutoffAt')} hint={t('center.work.cutoffHint')} value={form.cutoffAt} onChange={(e) => set({ cutoffAt: e.target.value })} />
        <Input type="number" required min={0.25} max={1000} step={0.25} label={t('center.work.maxScore')} value={form.maxScore} onChange={(e) => set({ maxScore: e.target.value })} />
      </div>
      <Switch checked={form.isDraft} onCheckedChange={(isDraft) => set({ isDraft })} label={t('center.work.isDraft')} description={t('center.work.isDraftHint')} />
      <Switch checked={form.allowLate} onCheckedChange={(allowLate) => set({ allowLate })} label={t('center.work.allowLate')} />
      {form.allowLate && <Input type="number" min={0} max={100} className="max-w-40" label={t('center.work.latePenalty')} value={form.latePenalty} onChange={(e) => set({ latePenalty: e.target.value })} />}
      <Switch checked={form.allowResubmission} onCheckedChange={(allowResubmission) => set({ allowResubmission })} label={t('center.work.allowResubmission')} />
      <fieldset>
        <legend className="mb-2 text-ds-sm font-medium text-fg">{t('center.work.kinds')}</legend>
        <div className="flex flex-wrap gap-4">
          {KINDS.map((k) => <Checkbox key={k} label={t(`center.work.kind.${k}`)} checked={form.kinds.includes(k)} onCheckedChange={(on) => set({ kinds: on ? [...form.kinds, k] : form.kinds.filter((x) => x !== k) })} />)}
        </div>
        {form.kinds.length === 0 && <p role="alert" className="mt-1 text-ds-xs text-danger">{t('center.work.kindsRequired')}</p>}
      </fieldset>
      <div className="grid gap-4 sm:grid-cols-3">
        <Input label={t('center.work.extensions')} hint={t('center.work.extensionsHint')} disabled={!form.kinds.includes('File')} value={form.extensions} onChange={(e) => set({ extensions: e.target.value })} placeholder="pdf, docx" />
        <Input type="number" min={1} max={20} label={t('center.work.maxFiles')} disabled={!form.kinds.includes('File')} value={form.maxFiles} onChange={(e) => set({ maxFiles: e.target.value })} />
        <Input type="number" min={0} max={50} label={t('center.work.maxSubmissions')} hint={t('center.work.maxSubmissionsHint')} value={form.maxSubmissions} onChange={(e) => set({ maxSubmissions: e.target.value })} />
      </div>
      <Switch checked={form.onlyForOverrides} onCheckedChange={(onlyForOverrides) => set({ onlyForOverrides })} label={t('center.work.onlyFor')} description={t('center.work.onlyForHint')} />
      <div className="space-y-1.5">
        <h3 className="text-ds-sm font-medium text-fg">{t('center.work.briefFiles')}</h3>
        <FileDropzone files={files} onChange={setFiles} onBusyChange={setIsUploading} />
      </div>
      <div className="flex justify-end"><Button type="submit" loading={save.isPending} disabled={isUploading || form.kinds.length === 0 || !form.title.trim()}>{t('common.save')}</Button></div>
    </form>
  );
}

function toForm(data: Workflow) {
  const s = data.settings;
  return {
    title: data.title, description: data.description ?? '', dueAt: toLocal(data.dueAt), maxScore: String(data.maxScore),
    allowLate: data.allowLateSubmission, latePenalty: String(data.latePenaltyPercentPerDay), allowResubmission: data.allowResubmission,
    isDraft: s.isDraft, opensAt: toLocal(s.opensAt), cutoffAt: toLocal(s.cutoffAt), kinds: parseKinds(s.allowedSubmissionKinds),
    extensions: (s.allowedFileExtensions ?? []).join(', '), maxFiles: String(s.maxFiles), maxSubmissions: String(s.maxSubmissions), onlyForOverrides: s.onlyForOverrides,
  };
}

function Overrides({ data, queryKey }: { data: Workflow; queryKey: string[] }) {
  const { t } = useTranslation();
  const { dateTime } = useFormat();
  const [form, setForm] = useState({ target: '', dueAt: '', cutoffAt: '', extra: '0' });
  const groups = useQuery({
    queryKey: ['teacher-study-groups', data.classGroupId],
    queryFn: async () => (await api.get<Array<{ id: string; name: string }>>(`/teachers/me/classes/${data.classGroupId}/study-groups`)).data,
    retry: false,
  });
  const students = useQuery({
    queryKey: ['class-enrollments', data.classGroupId],
    queryFn: async () => (await api.get<ClassEnrollmentDetailDto[]>(`/classes/${data.classGroupId}/enrollments`)).data,
  });
  const save = useAction(
    () => api.put(`/assignments/${data.id}/overrides`, { [form.target.startsWith('g:') ? 'studyGroupId' : 'studentId']: form.target.slice(2), dueAt: toIso(form.dueAt), cutoffAt: toIso(form.cutoffAt), extraSubmissions: Number(form.extra) || 0 }),
    { refresh: [queryKey], success: t('center.saved'), onDone: () => setForm({ target: '', dueAt: '', cutoffAt: '', extra: '0' }) }
  );
  const remove = useAction((id: string) => api.delete(`/assignments/${data.id}/overrides/${id}`), { refresh: [queryKey] });
  return (
    <div className="space-y-5">
      <p className="text-ds-sm text-fg-secondary">{t('center.work.overridesHint')}</p>
      {data.overrides.length > 0 && (
        <ul className="divide-y divide-border-subtle rounded-control border border-border">
          {data.overrides.map((o) => (
            <li key={o.id} className="flex items-center justify-between gap-3 px-3 py-2 text-ds-sm">
              <div className="min-w-0">
                <p className="font-medium text-fg">{o.name}</p>
                <p className="text-ds-xs text-fg-secondary">
                  {[o.dueAt && `${t('center.work.dueAt')}: ${dateTime(o.dueAt)}`, o.cutoffAt && `${t('center.work.cutoffAt')}: ${dateTime(o.cutoffAt)}`, o.extraSubmissions > 0 && t('center.work.extraCount', { count: o.extraSubmissions })].filter(Boolean).join(' · ') || t('center.work.sameTimes')}
                </p>
              </div>
              <IconButton size="sm" aria-label={t('center.work.removeOverride', { name: o.name })} disabled={remove.isPending} onClick={() => remove.mutate(o.id)}><Trash2 className="h-4 w-4" aria-hidden="true" /></IconButton>
            </li>
          ))}
        </ul>
      )}
      <form className="space-y-4" onSubmit={(e: FormEvent) => { e.preventDefault(); save.mutate(); }}>
        <Select
          label={t('center.work.studentOrGroup')}
          required
          placeholder={t('center.work.chooseStudent')}
          value={form.target}
          onValueChange={(target) => {
            const existing = data.overrides.find((o) => `s:${o.studentId}` === target || `g:${o.studyGroupId}` === target);
            setForm({ target, dueAt: toLocal(existing?.dueAt), cutoffAt: toLocal(existing?.cutoffAt), extra: String(existing?.extraSubmissions ?? 0) });
          }}
          options={[
            ...(students.data ?? []).filter((s) => s.status === 'Active').map((s) => ({ value: `s:${s.studentId}`, label: s.studentName })),
            ...(groups.data ?? []).map((g) => ({ value: `g:${g.id}`, label: t('center.work.group', { name: g.name }) })),
          ]}
        />
        <div className="grid gap-4 sm:grid-cols-3">
          <Input type="datetime-local" label={t('center.work.dueAt')} value={form.dueAt} onChange={(e) => setForm({ ...form, dueAt: e.target.value })} />
          <Input type="datetime-local" label={t('center.work.cutoffAt')} value={form.cutoffAt} onChange={(e) => setForm({ ...form, cutoffAt: e.target.value })} />
          <Input type="number" min={0} max={20} label={t('center.work.extra')} value={form.extra} onChange={(e) => setForm({ ...form, extra: e.target.value })} />
        </div>
        <div className="flex justify-end"><Button type="submit" size="sm" loading={save.isPending} disabled={!form.target}>{t('center.work.addOverride')}</Button></div>
      </form>
    </div>
  );
}
