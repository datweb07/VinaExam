import { useQuery } from '@tanstack/react-query';
import { Bell, ClipboardCheck, MessageCircle } from 'lucide-react';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router-dom';
import { useParentChild } from '../../components/parent/ParentChildContext';
import { Badge, Button, Card, Input, Switch, Tabs, Textarea } from '../../components/ui';
import { CenterFeedback } from '../../features/center/CenterFeedback';
import { PageHeader, QueryView, useAction, useFormat } from '../../features/center/shared';
import { api } from '../../lib/api';

export function ParentCenterPage() {
  const { t } = useTranslation();
  const [params, setParams] = useSearchParams();
  const { children } = useParentChild();
  return (
    <div className="space-y-6">
      <PageHeader home="/parent" title={t('center.parent.title')} subtitle={t('center.parent.subtitle')} />
      <Tabs
        value={params.get('tab') ?? 'consents'}
        onValueChange={(tab) => setParams({ tab }, { replace: true })}
        items={[
          { value: 'consents', label: t('center.consent.title'), icon: <ClipboardCheck className="h-4 w-4" />, content: <Consents /> },
          { value: 'feedback', label: t('center.feedback.title'), icon: <MessageCircle className="h-4 w-4" />, content: <CenterFeedback students={children.map((c) => ({ id: c.studentId, name: c.studentName }))} /> },
          { value: 'alerts', label: t('center.alerts.title'), icon: <Bell className="h-4 w-4" />, content: <AlertRules /> },
        ]}
      />
    </div>
  );
}

interface ConsentItem {
  formId: string; studentId: string; studentName: string; className?: string | null; title: string; body: string; purpose: string; closesAt?: string | null;
  isOpen: boolean; agreed?: boolean | null; note?: string | null; respondedAt?: string | null;
}

function Consents() {
  const { t } = useTranslation();
  const query = useQuery({ queryKey: ['my-consent-forms'], queryFn: async () => (await api.get<ConsentItem[]>('/parents/me/consent-forms')).data });
  return (
    <QueryView query={query} isEmpty={(d) => d.length === 0} emptyTitle={t('center.consent.empty')}>
      {(items) => <ul className="space-y-4">{items.map((i) => <li key={`${i.formId}-${i.studentId}`}><ConsentCard item={i} /></li>)}</ul>}
    </QueryView>
  );
}

function ConsentCard({ item }: { item: ConsentItem }) {
  const { t } = useTranslation();
  const { dateTime } = useFormat();
  const [note, setNote] = useState(item.note ?? '');
  const answer = useAction((agreed: boolean) => api.post(`/parents/me/consent-forms/${item.formId}/answers`, { studentId: item.studentId, agreed, note: note.trim() || null }), {
    refresh: [['my-consent-forms']],
    success: t('center.consent.answered'),
  });
  return (
    <Card className="space-y-3">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <h2 className="text-ds-base font-semibold text-fg">{item.title}</h2>
          <p className="text-ds-xs text-fg-secondary">{[item.studentName, item.className, item.closesAt && `${t('center.consent.closesAt')}: ${dateTime(item.closesAt)}`].filter(Boolean).join(' · ')}</p>
        </div>
        <Badge tone={item.agreed == null ? 'warning' : item.agreed ? 'success' : 'danger'}>{t(item.agreed == null ? 'center.consent.waiting' : item.agreed ? 'center.consent.agreed' : 'center.consent.declined')}</Badge>
      </div>
      <p className="whitespace-pre-wrap text-ds-sm text-fg">{item.body}</p>
      <p className="text-ds-sm text-fg-secondary">{t('center.consent.purpose')}: {item.purpose}</p>
      {item.respondedAt && <p className="text-ds-xs text-fg-secondary">{t('center.consent.answeredAt', { at: dateTime(item.respondedAt) })}</p>}
      {item.isOpen ? (
        <>
          <Textarea label={t('center.consent.note')} rows={2} maxLength={1000} value={note} onChange={(e) => setNote(e.target.value)} />
          <div className="flex flex-wrap justify-end gap-2">
            <Button size="sm" variant="secondary" loading={answer.isPending && answer.variables === false} disabled={answer.isPending} onClick={() => answer.mutate(false)}>{t('center.consent.decline')}</Button>
            <Button size="sm" loading={answer.isPending && answer.variables === true} disabled={answer.isPending} onClick={() => answer.mutate(true)}>{t('center.consent.agree')}</Button>
          </div>
        </>
      ) : <p className="text-ds-sm text-fg-secondary">{t('center.consent.closedHint')}</p>}
    </Card>
  );
}

interface AlertRule {
  studentId: string; studentName: string; absencesInMonth?: number | null; scoreBelowPercent?: number | null; onMissingWork: boolean; feeDueInDays?: number | null; weeklyEmail: boolean;
}

function AlertRules() {
  const { t } = useTranslation();
  const query = useQuery({ queryKey: ['my-alert-rules'], queryFn: async () => (await api.get<AlertRule[]>('/parents/me/alert-rules')).data });
  return (
    <div className="space-y-4">
      <p className="text-ds-sm text-fg-secondary">{t('center.alerts.hint')}</p>
      <QueryView query={query} isEmpty={(d) => d.length === 0}>
        {(rules) => <ul className="grid gap-4 lg:grid-cols-2">{rules.map((r) => <li key={r.studentId}><AlertRuleForm rule={r} /></li>)}</ul>}
      </QueryView>
    </div>
  );
}

const LIMITS = [
  { field: 'absencesInMonth', max: 20, initial: 2 },
  { field: 'scoreBelowPercent', max: 100, initial: 50 },
  { field: 'feeDueInDays', max: 30, initial: 3 },
] as const;

function AlertRuleForm({ rule }: { rule: AlertRule }) {
  const { t } = useTranslation();
  const [form, setForm] = useState(rule);
  const save = useAction(
    () => api.put('/parents/me/alert-rules', {
      studentId: form.studentId, absencesInMonth: form.absencesInMonth ?? null, scoreBelowPercent: form.scoreBelowPercent ?? null,
      onMissingWork: form.onMissingWork, feeDueInDays: form.feeDueInDays ?? null, weeklyEmail: form.weeklyEmail,
    }),
    { refresh: [['my-alert-rules']], success: t('center.saved') }
  );
  return (
    <Card className="h-full">
      <form className="space-y-4" onSubmit={(e: FormEvent) => { e.preventDefault(); save.mutate(); }}>
        <h2 className="text-ds-base font-semibold text-fg">{form.studentName}</h2>
        {LIMITS.map(({ field, max, initial }) => {
          const value = form[field];
          return (
            <div key={field} className="flex items-center justify-between gap-3">
              <Switch checked={value != null} onCheckedChange={(on) => setForm({ ...form, [field]: on ? initial : null })} label={t(`center.alerts.${field}`)} />
              {value != null && (
                <Input
                  type="number" min={1} max={max} required className="w-20" aria-label={t(`center.alerts.${field}Value`)}
                  value={Number.isNaN(value) ? '' : value}
                  onChange={(e) => setForm({ ...form, [field]: e.target.valueAsNumber })}
                />
              )}
            </div>
          );
        })}
        <Switch checked={form.onMissingWork} onCheckedChange={(onMissingWork) => setForm({ ...form, onMissingWork })} label={t('center.alerts.onMissingWork')} />
        <Switch checked={form.weeklyEmail} onCheckedChange={(weeklyEmail) => setForm({ ...form, weeklyEmail })} label={t('center.alerts.weeklyEmail')} description={t('center.alerts.weeklyEmailHint')} />
        <div className="flex justify-end"><Button type="submit" size="sm" loading={save.isPending}>{t('common.save')}</Button></div>
      </form>
    </Card>
  );
}
