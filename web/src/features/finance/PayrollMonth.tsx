import { Download, Lock, Plus, Trash2, Unlock } from 'lucide-react';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, ConfirmDialog, Dialog, IconButton, Input, Select } from '../../components/ui';
import { api } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import { saveBlob } from '../../lib/files';
import type { MonthlyPayrollSummaryDto, TeacherPayrollRowDto } from '../../lib/types';
import { useAction, useFormat } from '../center/shared';

const REFRESH = [['admin-payroll-summary']];

export function PayrollMonth({ summary }: { summary: MonthlyPayrollSummaryDto }) {
  const { t } = useTranslation();
  const { user } = useAuth();
  const { money, dateTime } = useFormat();
  const [confirming, setConfirming] = useState<'close' | 'reopen' | null>(null);
  const [adjusting, setAdjusting] = useState<TeacherPayrollRowDto | null>(null);
  const period = `/payroll/periods/${summary.year}/${summary.month}`;
  const isClosed = Boolean(summary.closedAt);
  const hasEnded = new Date() >= new Date(summary.year, summary.month, 1);

  const setClosed = useAction(() => api.post(`${period}/${confirming}`), {
    refresh: REFRESH,
    success: t(confirming === 'close' ? 'payroll.closed' : 'payroll.reopened'),
    onDone: () => setConfirming(null),
  });
  const payslip = useAction(async (row: TeacherPayrollRowDto) => {
    const response = await api.get<Blob>(`${period}/payslips/${row.teacherId}.pdf`, { responseType: 'blob' });
    saveBlob(response.data, `payslip-${summary.year}-${summary.month}-${row.teacherName}.pdf`);
  });

  return (
    <div className="space-y-4">
      <Card padding="sm" className="flex flex-wrap items-center justify-between gap-3">
        <p className="text-ds-sm text-fg-secondary">
          {isClosed ? t('payroll.closedAt', { time: dateTime(summary.closedAt!) }) : t(hasEnded ? 'payroll.openHint' : 'payroll.runningHint')}
        </p>
        {!isClosed && hasEnded && <Button size="sm" leftIcon={<Lock className="h-4 w-4" />} onClick={() => setConfirming('close')}>{t('payroll.close')}</Button>}
        {isClosed && user?.role === 'Admin' && <Button size="sm" variant="secondary" leftIcon={<Unlock className="h-4 w-4" />} onClick={() => setConfirming('reopen')}>{t('payroll.reopen')}</Button>}
      </Card>

      <ul className="space-y-3">
        {summary.teachers.map((row) => (
          <li key={row.teacherId}>
            <Card className="space-y-3">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div>
                  <h3 className="text-ds-base font-semibold text-fg">{row.teacherName}</h3>
                  <p className="text-ds-sm text-fg-secondary">
                    {t('payroll.work', { sessions: row.totalTaughtSessions, hours: row.taughtHours, substitute: row.substituteSessionsCount, makeup: row.makeupSessionsCount })}
                  </p>
                </div>
                <p className="text-ds-lg font-semibold tabular-nums text-fg">{money(row.totalPayVnd)}</p>
              </div>
              <dl className="grid gap-x-8 gap-y-1 text-ds-sm sm:grid-cols-2">
                <Line label={t('payroll.bySession')} count={row.totalTaughtSessions} rate={row.ratePerSession} />
                <Line label={t('payroll.byHour')} count={row.taughtHours} rate={row.ratePerHour} />
                <Line label={t('payroll.byStudent')} count={row.attendedStudents} rate={row.ratePerStudent} />
                <Line label={t('payroll.makeup')} count={row.makeupSessionsCount} rate={row.makeupBonusPerSession} />
              </dl>
              {row.adjustments.length > 0 && (
                <ul className="space-y-1 border-t border-border-subtle pt-2 text-ds-sm">
                  {row.adjustments.map((a) => <Adjustment key={a.id} adjustment={a} canDelete={!isClosed} />)}
                </ul>
              )}
              {row.ratePerStudent > 0 && row.sessionsWithoutAttendance > 0 && (
                <Badge tone="warning">{t('payroll.missingAttendance', { count: row.sessionsWithoutAttendance })}</Badge>
              )}
              <div className="flex flex-wrap gap-2">
                {isClosed
                  ? <Button size="sm" variant="secondary" loading={payslip.isPending} leftIcon={<Download className="h-4 w-4" />} onClick={() => payslip.mutate(row)}>{t('payroll.payslip')}</Button>
                  : <Button size="sm" variant="secondary" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setAdjusting(row)}>{t('payroll.adjust')}</Button>}
              </div>
            </Card>
          </li>
        ))}
      </ul>

      {adjusting && <AdjustDialog row={adjusting} year={summary.year} month={summary.month} onClose={() => setAdjusting(null)} />}
      <ConfirmDialog
        open={confirming !== null}
        onOpenChange={(open) => !open && setConfirming(null)}
        title={t(confirming === 'reopen' ? 'payroll.reopenTitle' : 'payroll.closeTitle', { month: summary.month, year: summary.year })}
        description={t(confirming === 'reopen' ? 'payroll.reopenText' : 'payroll.closeText')}
        confirmLabel={t(confirming === 'reopen' ? 'payroll.reopen' : 'payroll.close')}
        cancelLabel={t('common.cancel')}
        loading={setClosed.isPending}
        onConfirm={() => setClosed.mutate()}
      />
    </div>
  );
}

function Line({ label, count, rate }: { label: string; count: number; rate: number }) {
  const { money } = useFormat();
  if (rate === 0) return null;
  return (
    <div className="flex justify-between gap-3">
      <dt className="text-fg-secondary">{label}: {count} × {money(rate)}</dt>
      <dd className="tabular-nums text-fg">{money(count * rate)}</dd>
    </div>
  );
}

function Adjustment({ adjustment, canDelete }: { adjustment: TeacherPayrollRowDto['adjustments'][number]; canDelete: boolean }) {
  const { t } = useTranslation();
  const { money } = useFormat();
  const remove = useAction(() => api.delete(`/payroll/adjustments/${adjustment.id}`), { refresh: REFRESH });
  return (
    <li className="flex items-center justify-between gap-3">
      <span className="min-w-0 break-words text-fg">{adjustment.reason}</span>
      <span className="flex shrink-0 items-center gap-1 tabular-nums text-fg">
        {adjustment.amount > 0 ? '+' : ''}{money(adjustment.amount)}
        {canDelete && <IconButton size="sm" disabled={remove.isPending} aria-label={t('payroll.removeAdjustment', { reason: adjustment.reason })} onClick={() => remove.mutate()}><Trash2 className="h-4 w-4" /></IconButton>}
      </span>
    </li>
  );
}

function AdjustDialog({ row, year, month, onClose }: { row: TeacherPayrollRowDto; year: number; month: number; onClose: () => void }) {
  const { t } = useTranslation();
  const [kind, setKind] = useState('allowance');
  const [amount, setAmount] = useState('');
  const [reason, setReason] = useState('');
  const value = Number(amount);
  const isValid = Number.isFinite(value) && value > 0 && reason.trim().length > 0;
  const save = useAction(
    () => api.post('/payroll/adjustments', { teacherId: row.teacherId, year, month, amount: kind === 'allowance' ? value : -value, reason: reason.trim() }),
    { refresh: REFRESH, onDone: onClose }
  );
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={t('payroll.adjustTitle', { name: row.teacherName })} size="sm">
      <form className="space-y-3" onSubmit={(e: FormEvent) => { e.preventDefault(); if (isValid) save.mutate(); }}>
        <Select label={t('payroll.kind')} value={kind} onValueChange={setKind} options={[{ value: 'allowance', label: t('payroll.allowance') }, { value: 'deduction', label: t('payroll.deduction') }]} />
        <Input label={t('payroll.amount')} type="number" min={1} step={1} required value={amount} onChange={(e) => setAmount(e.target.value)} />
        <Input label={t('payroll.reason')} maxLength={200} required value={reason} onChange={(e) => setReason(e.target.value)} />
        <div className="flex justify-end gap-2 pt-2">
          <Button type="button" variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" loading={save.isPending} disabled={!isValid}>{t('common.save')}</Button>
        </div>
      </form>
    </Dialog>
  );
}
