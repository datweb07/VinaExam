import { useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { ParentChildSelector } from '../../components/parent/ParentChildSelector';
import { useParentChild } from '../../components/parent/ParentChildContext';
import { Badge, Button, Card, Dialog, EmptyState, Select, Textarea } from '../../components/ui';
import { PageHeader, QueryView, useAction, useFormat } from '../../features/center/shared';
import { api } from '../../lib/api';
import type { EnrollmentRequestType, OpenClassCatalogItemDto, StudentEnrollmentRequestDto } from '../../lib/types';

const NO_CLASS = 'none';

export function ParentEnrollmentPage() {
  const { t } = useTranslation();
  const { date, dateTime } = useFormat();
  const { children, selectedChildId, selectedChild } = useParentChild();
  const studentId = selectedChildId === 'all' ? (children.length === 1 ? children[0].studentId : null) : selectedChildId;
  const childName = selectedChild?.studentName ?? children.find((c) => c.studentId === studentId)?.studentName;
  const [draft, setDraft] = useState<{ type: EnrollmentRequestType; targetId: string } | null>(null);

  const classes = useQuery({
    queryKey: ['parent-open-classes', studentId],
    queryFn: async () => (await api.get<OpenClassCatalogItemDto[]>('/parents/me/open-classes', { params: { studentId } })).data,
    enabled: Boolean(studentId),
  });
  const requests = useQuery({
    queryKey: ['parent-enrollment-requests', studentId ?? 'all'],
    queryFn: async () => (await api.get<StudentEnrollmentRequestDto[]>('/parents/me/enrollment-requests', { params: studentId ? { studentId } : {} })).data,
  });

  return (
    <div className="space-y-6">
      <PageHeader home="/parent" title={t('center.enrollment.parentTitle')} subtitle={t('center.enrollment.parentSubtitle')} />
      <ParentChildSelector allowAll />
      {!studentId ? <Card><EmptyState title={t('course.my.chooseChild')} /></Card> : (
        <section className="space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <h2 className="text-ds-lg font-semibold text-fg">{t('center.enrollment.openClasses')}</h2>
            <div className="flex gap-2">
              <Button size="sm" variant="secondary" onClick={() => setDraft({ type: 'Transfer', targetId: NO_CLASS })}>{t('center.enrollment.type.Transfer')}</Button>
              <Button size="sm" variant="secondary" onClick={() => setDraft({ type: 'Hold', targetId: NO_CLASS })}>{t('center.enrollment.type.Hold')}</Button>
            </div>
          </div>
          <QueryView query={classes} isEmpty={(d) => d.length === 0} emptyTitle={t('center.enrollment.noOpenClasses')}>
            {(items) => (
              <ul className="grid gap-4 md:grid-cols-2">
                {items.map((c) => (
                  <li key={c.classGroupId}>
                    <Card className="flex h-full flex-col gap-2 text-ds-sm">
                      <h3 className="text-ds-base font-semibold text-fg">{c.name}</h3>
                      <p className="text-fg-secondary">{c.courseName} · {c.teacherName}</p>
                      <p className="tabular-nums text-fg-secondary">{date(c.startDate)}{c.endDate && ` – ${date(c.endDate)}`}</p>
                      <div className="mt-auto flex items-center justify-between gap-2 pt-2">
                        <Badge tone={c.availableSeats > 0 ? 'success' : 'danger'}>{t('center.admission.seats', { count: c.availableSeats })}</Badge>
                        {c.myEnrollmentStatus ? <Badge tone="accent">{t('center.enrollment.enrolled')}</Badge> : (
                          <Button size="sm" disabled={c.availableSeats <= 0} onClick={() => setDraft({ type: 'Enroll', targetId: c.classGroupId })}>{t('center.enrollment.type.Enroll')}</Button>
                        )}
                      </div>
                    </Card>
                  </li>
                ))}
              </ul>
            )}
          </QueryView>
        </section>
      )}
      <section className="space-y-3">
        <h2 className="text-ds-lg font-semibold text-fg">{t('center.enrollment.history')}</h2>
        <QueryView query={requests} isEmpty={(d) => d.length === 0} emptyTitle={t('center.enrollment.empty')}>
          {(items) => (
            <Card className="p-0">
              <ul className="divide-y divide-border-subtle">
                {items.map((r) => (
                  <li key={r.id} className="flex flex-wrap items-start justify-between gap-2 p-4 text-ds-sm">
                    <div className="min-w-0">
                      <p className="font-medium text-fg">{r.studentName} · {t(`center.enrollment.type.${r.requestType}`)}</p>
                      <p className="text-fg-secondary">{[r.fromClassName, r.targetClassName].filter(Boolean).join(' → ')}</p>
                      {r.reviewNote && <p className="text-fg-secondary">{t('center.enrollment.note')}: {r.reviewNote}</p>}
                      <p className="text-ds-xs tabular-nums text-fg-secondary">{dateTime(r.createdAt)}</p>
                    </div>
                    <Badge tone={r.status === 'Approved' ? 'success' : r.status === 'Rejected' ? 'danger' : 'warning'}>{t(`center.enrollment.status.${r.status}`)}</Badge>
                  </li>
                ))}
              </ul>
            </Card>
          )}
        </QueryView>
      </section>
      {draft && studentId && (
        <RequestDialog draft={draft} studentId={studentId} studentName={childName ?? ''} classes={classes.data ?? []} onClose={() => setDraft(null)} />
      )}
    </div>
  );
}

function RequestDialog({ draft, studentId, studentName, classes, onClose }: {
  draft: { type: EnrollmentRequestType; targetId: string }; studentId: string; studentName: string; classes: OpenClassCatalogItemDto[]; onClose: () => void;
}) {
  const { t } = useTranslation();
  const [targetId, setTargetId] = useState(draft.targetId);
  const [fromId, setFromId] = useState(NO_CLASS);
  const [reason, setReason] = useState('');
  const current = useQuery({
    queryKey: ['my-courses', studentId],
    queryFn: async () => (await api.get<Array<{ classGroupId: string; name: string }>>('/my-courses', { params: { studentId } })).data,
    enabled: draft.type !== 'Enroll',
  });
  const needsTarget = draft.type !== 'Hold';
  const needsFrom = draft.type !== 'Enroll';
  const send = useAction(
    () => api.post('/parents/me/enrollment-requests', {
      requestType: draft.type,
      targetClassGroupId: needsTarget ? targetId : null,
      fromClassGroupId: needsFrom ? fromId : null,
      reason: reason.trim() || null,
      studentId,
    }),
    { refresh: [['parent-enrollment-requests'], ['parent-open-classes']], success: t('center.enrollment.sent'), onDone: onClose }
  );
  const none = { value: NO_CLASS, label: t('center.enrollment.chooseClass') };
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={`${t(`center.enrollment.type.${draft.type}`)}: ${studentName}`} description={t('center.enrollment.requestHint')}>
      <form className="space-y-4" onSubmit={(e: FormEvent) => { e.preventDefault(); send.mutate(); }}>
        {needsFrom && <Select label={t('center.enrollment.fromClass')} required value={fromId} onValueChange={setFromId} options={[none, ...(current.data ?? []).map((c) => ({ value: c.classGroupId, label: c.name }))]} />}
        {needsTarget && <Select label={t('center.enrollment.targetClass')} required value={targetId} onValueChange={setTargetId} options={[none, ...classes.filter((c) => !c.myEnrollmentStatus).map((c) => ({ value: c.classGroupId, label: c.name }))]} />}
        <Textarea label={t('center.reason')} maxLength={1000} value={reason} onChange={(e) => setReason(e.target.value)} />
        <div className="flex justify-end gap-2">
          <Button type="button" variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" loading={send.isPending} disabled={(needsTarget && targetId === NO_CLASS) || (needsFrom && fromId === NO_CLASS)}>{t('center.enrollment.send')}</Button>
        </div>
      </form>
    </Dialog>
  );
}
