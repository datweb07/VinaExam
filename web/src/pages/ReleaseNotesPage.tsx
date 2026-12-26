import { useQuery } from '@tanstack/react-query';
import { Plus } from 'lucide-react';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, Checkbox, Dialog, Input, Textarea } from '../components/ui';
import { defaultRouteForRole } from '../components/RoleGuard';
import { PageHeader, QueryView, useAction, useFormat } from '../features/center/shared';
import { useLocale } from '../i18n/useLocale';
import { api } from '../lib/api';
import { useAuth } from '../lib/auth';
import type { UserRole } from '../lib/types';

interface ReleaseNote { id: string; version: string; titleVi: string; titleEn: string; bodyVi: string; bodyEn: string; roles: UserRole[]; publishedAt?: string | null }

const ROLES: UserRole[] = ['Admin', 'Teacher', 'Student', 'Parent'];
const EMPTY = { id: null as string | null, version: '', titleVi: '', titleEn: '', bodyVi: '', bodyEn: '', roles: [] as UserRole[] };

/** Product news for the reader's role. The platform team also writes the notes here. */
export function ReleaseNotesPage() {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { user } = useAuth();
  const { date } = useFormat();
  const isEditor = user?.role === 'SuperAdmin';
  const [draft, setDraft] = useState<typeof EMPTY | null>(null);
  const query = useQuery({
    queryKey: ['release-notes', user?.id],
    queryFn: async () => (await api.get<ReleaseNote[]>('/release-notes', { params: isEditor ? { includeDrafts: true } : {} })).data,
  });
  const save = useAction((publish: boolean) => api.post('/platform/release-notes', { ...draft, publish }), { refresh: [['release-notes']], success: t('center.saved'), onDone: () => setDraft(null) });

  return (
    <div className="space-y-6">
      <PageHeader
        home={user ? defaultRouteForRole(user.role) : '/'}
        title={t('center.news.title')}
        subtitle={t('center.news.subtitle')}
        actions={isEditor && <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setDraft(EMPTY)}>{t('center.news.create')}</Button>}
      />
      <QueryView query={query} isEmpty={(d) => d.length === 0} emptyTitle={t('center.news.empty')}>
        {(notes) => (
          <ol className="max-w-3xl space-y-4">
            {notes.map((n) => (
              <li key={n.id}>
                <Card className="space-y-2">
                  <div className="flex flex-wrap items-center gap-2 text-ds-xs text-fg-secondary">
                    <Badge tone="accent">{n.version}</Badge>
                    {n.publishedAt ? date(n.publishedAt) : <Badge tone="warning">{t('center.news.draft')}</Badge>}
                    {isEditor && <Button size="sm" variant="text" className="ml-auto" onClick={() => setDraft({ ...n })}>{t('common.edit')}</Button>}
                  </div>
                  <h2 className="text-ds-base font-semibold text-fg">{locale === 'vi' ? n.titleVi : n.titleEn}</h2>
                  <p className="whitespace-pre-wrap text-ds-sm text-fg-secondary">{locale === 'vi' ? n.bodyVi : n.bodyEn}</p>
                </Card>
              </li>
            ))}
          </ol>
        )}
      </QueryView>
      {draft && (
        <Dialog open size="lg" onOpenChange={(open) => !open && setDraft(null)} title={t('center.news.create')} description={t('center.news.createHint')}>
          <form className="max-h-[70vh] space-y-4 overflow-y-auto pr-1" onSubmit={(e: FormEvent) => { e.preventDefault(); save.mutate(true); }}>
            <Input label={t('center.news.version')} required maxLength={32} value={draft.version} onChange={(e) => setDraft({ ...draft, version: e.target.value })} />
            <div className="grid gap-4 sm:grid-cols-2">
              <Input label={t('center.news.titleVi')} required maxLength={200} value={draft.titleVi} onChange={(e) => setDraft({ ...draft, titleVi: e.target.value })} />
              <Input label={t('center.news.titleEn')} required maxLength={200} value={draft.titleEn} onChange={(e) => setDraft({ ...draft, titleEn: e.target.value })} />
              <Textarea label={t('center.news.bodyVi')} required rows={5} maxLength={4000} value={draft.bodyVi} onChange={(e) => setDraft({ ...draft, bodyVi: e.target.value })} />
              <Textarea label={t('center.news.bodyEn')} required rows={5} maxLength={4000} value={draft.bodyEn} onChange={(e) => setDraft({ ...draft, bodyEn: e.target.value })} />
            </div>
            <fieldset>
              <legend className="mb-2 text-ds-sm font-medium text-fg">{t('center.news.roles')}</legend>
              <div className="flex flex-wrap gap-4">
                {ROLES.map((r) => <Checkbox key={r} label={t(`roles.${r}`)} checked={draft.roles.includes(r)} onCheckedChange={(on) => setDraft({ ...draft, roles: on ? [...draft.roles, r] : draft.roles.filter((x) => x !== r) })} />)}
              </div>
            </fieldset>
            <div className="flex justify-end gap-2">
              <Button type="button" variant="secondary" loading={save.isPending && save.variables === false} onClick={() => save.mutate(false)}>{t('center.news.saveDraft')}</Button>
              <Button type="submit" loading={save.isPending && save.variables === true}>{t('center.news.publish')}</Button>
            </div>
          </form>
        </Dialog>
      )}
    </div>
  );
}
