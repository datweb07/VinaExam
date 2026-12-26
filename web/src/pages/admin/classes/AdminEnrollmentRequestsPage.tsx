import { useQuery } from '@tanstack/react-query';
import { AlertTriangle, Check, X } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, Dialog, Tabs, Textarea } from '../../../components/ui';
import { PageHeader, QueryView, useAction, useFormat } from '../../../features/center/shared';
import { api } from '../../../lib/api';
import type { StudentEnrollmentRequestDto, StudentRequestStatus } from '../../../lib/types';

const STATUSES: StudentRequestStatus[] = ['Pending', 'Approved', 'Rejected'];

export function AdminEnrollmentRequestsPage() {
  const { t } = useTranslation();
  const [status, setStatus] = useState<StudentRequestStatus>('Pending');
  return (
    <div className="space-y-6">
      <PageHeader home="/admin" title={t('center.enrollment.queueTitle')} subtitle={t('center.enrollment.queueSubtitle')} />
      <Tabs
        value={status}
        onValueChange={(v) => setStatus(v as StudentRequestStatus)}
        items={STATUSES.map((s) => ({ value: s, label: t(`center.enrollment.status.${s}`), content: <RequestList status={s} /> }))}
      />
    </div>
  );
}

function RequestList({ status }: { status: StudentRequestStatus }) {
  const { t } = useTranslation();
  const { money, dateTime } = useFormat();
  const [target, setTarget] = useState<{ request: StudentEnrollmentRequestDto; approve: boolean } | null>(null);
  const [note, setNote] = useState('');
  const query = useQuery({
    queryKey: ['enrollment-requests', status],
    queryFn: async () => (await api.get<StudentEnrollmentRequestDto[]>(`/classes/enrollment-requests?status=${status}`)).data,
  });
  const resolve = useAction(
    () => api.post(`/classes/enrollment-requests/${target!.request.id}/resolve`, { approve: target!.approve, reviewNote: note.trim() || null }),
    { refresh: [['enrollment-requests'], ['classes']], success: t('center.enrollment.resolved'), onDone: () => setTarget(null) }
  );

  return (
    <>
      <QueryView query={query} isEmpty={(d) => d.length === 0} emptyTitle={t('center.enrollment.empty')}>
        {(requests) => (
          <ul className="space-y-3">
            {requests.map((r) => {
              const review = r.review;
              const isFull = review?.targetMaxStudents != null && (review.targetActiveCount ?? 0) >= review.targetMaxStudents;
              return (
                <li key={r.id}>
                  <Card className="space-y-3">
                    <div className="flex flex-wrap items-start justify-between gap-3">
                      <div className="min-w-0">
                        <h2 className="text-ds-base font-semibold text-fg">{r.studentName}</h2>
                        <p className="text-ds-sm text-fg-secondary">
                          {t(`center.enrollment.type.${r.requestType}`)}: {[r.fromClassName, r.targetClassName].filter(Boolean).join(' → ')}
                        </p>
                        <p className="text-ds-xs tabular-nums text-fg-secondary">{dateTime(r.createdAt)}</p>
                      </div>
                      {status === 'Pending' && (
                        <div className="flex gap-2">
                          <Button size="sm" variant="secondary" leftIcon={<X className="h-4 w-4" />} onClick={() => { setNote(''); setTarget({ request: r, approve: false }); }}>
                            {t('center.enrollment.reject')}
                          </Button>
                          <Button size="sm" leftIcon={<Check className="h-4 w-4" />} onClick={() => { setNote(''); setTarget({ request: r, approve: true }); }}>
                            {t('center.enrollment.approve')}
                          </Button>
                        </div>
                      )}
                    </div>
                    {r.reason && <p className="whitespace-pre-wrap text-ds-sm text-fg">{r.reason}</p>}
                    {r.reviewNote && <p className="text-ds-sm text-fg-secondary">{t('center.enrollment.note')}: {r.reviewNote}</p>}
                    {review && (
                      <div className="flex flex-wrap gap-2 border-t border-border-subtle pt-3">
                        {review.targetMaxStudents != null && (
                          <Badge tone={isFull ? 'danger' : 'success'}>
                            {t('center.enrollment.seats', { used: review.targetActiveCount ?? 0, max: review.targetMaxStudents })}
                          </Badge>
                        )}
                        {review.conflictingClassName && (
                          <Badge tone="warning">
                            <AlertTriangle className="mr-1 inline h-3 w-3" aria-hidden="true" />
                            {t('center.enrollment.conflict', { name: review.conflictingClassName, at: dateTime(review.conflictStartsAt) })}
                          </Badge>
                        )}
                        <Badge tone={review.outstandingBalance > 0 ? 'warning' : 'neutral'}>
                          {t('center.enrollment.balance', { amount: money(review.outstandingBalance) })}
                        </Badge>
                      </div>
                    )}
                  </Card>
                </li>
              );
            })}
          </ul>
        )}
      </QueryView>
      <Dialog
        open={target !== null}
        onOpenChange={(open) => !open && setTarget(null)}
        title={target?.approve ? t('center.enrollment.approve') : t('center.enrollment.reject')}
        description={target?.approve ? t('center.enrollment.approveHint') : t('center.enrollment.rejectHint')}
        footer={
          <>
            <Button variant="secondary" onClick={() => setTarget(null)}>{t('common.cancel')}</Button>
            <Button loading={resolve.isPending} disabled={!target?.approve && !note.trim()} onClick={() => resolve.mutate()}>{t('common.confirm')}</Button>
          </>
        }
      >
        <Textarea label={t('center.enrollment.note')} required={!target?.approve} value={note} onChange={(e) => setNote(e.target.value)} maxLength={500} />
      </Dialog>
    </>
  );
}
