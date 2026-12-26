import { useQuery } from '@tanstack/react-query';
import { Award, Download } from 'lucide-react';
import { useEffect, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, Checkbox, Dialog, Input, Switch, Textarea, useToast } from '../../components/ui';
import { api, extractErrorMessage } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import { QueryView, useAction, useFormat } from './shared';

interface Rule { minProgressPercent: number; minAttendancePercent: number; minAverageScore: number; isEnabled: boolean }
interface Candidate { studentId: string; studentName: string; progressPercent: number; attendancePercent: number; averageScore?: number | null; isEligible: boolean; certificateId?: string | null; code?: string | null }

export function useCertificateDownload() {
  const { t } = useTranslation();
  const { toast } = useToast();
  return async (id: string, code: string) => {
    try {
      const { data } = await api.get<Blob>(`/course-certificates/${id}/pdf`, { responseType: 'blob' });
      const url = URL.createObjectURL(data);
      const link = document.createElement('a');
      link.href = url;
      link.download = `${code}.pdf`;
      link.click();
      window.setTimeout(() => URL.revokeObjectURL(url), 60_000);
    } catch (error) {
      toast({ tone: 'danger', title: t('center.actionFailed'), description: extractErrorMessage(error) });
    }
  };
}

export function ClassCertificates({ classId, courseId }: { classId: string; courseId: string }) {
  const { t } = useTranslation();
  const { user } = useAuth();
  const isAdmin = user?.role === 'Admin';
  const download = useCertificateDownload();
  const [selected, setSelected] = useState<string[]>([]);
  const [revoking, setRevoking] = useState<Candidate | null>(null);
  const [reason, setReason] = useState('');
  const key = ['class-certificates', classId];
  const query = useQuery({ queryKey: key, queryFn: async () => (await api.get<{ rule: Rule; students: Candidate[] }>(`/classes/${classId}/certificates`)).data });
  const issue = useAction(() => api.post(`/classes/${classId}/certificates`, { studentIds: selected }), { refresh: [key], success: t('center.certificate.issued'), onDone: () => setSelected([]) });
  const revoke = useAction(() => api.post(`/course-certificates/${revoking!.certificateId}/revoke`, { reason: reason.trim() }), { refresh: [key], success: t('center.certificate.revokedDone'), onDone: () => setRevoking(null) });

  return (
    <QueryView query={query}>
      {({ rule, students }) => {
        const eligible = students.filter((s) => s.isEligible && !s.certificateId).map((s) => s.studentId);
        return (
          <div className="space-y-4">
            {isAdmin ? <RuleForm rule={rule} courseId={courseId} queryKey={key} /> : (
              <Card><p className="text-ds-sm text-fg-secondary">{rule.isEnabled ? t('center.certificate.ruleText', { progress: rule.minProgressPercent, attendance: rule.minAttendancePercent, score: rule.minAverageScore }) : t('center.certificate.ruleOff')}</p></Card>
            )}
            <div className="flex flex-wrap items-center justify-between gap-2">
              <Button size="sm" variant="secondary" disabled={eligible.length === 0} onClick={() => setSelected(eligible)}>{t('center.certificate.selectEligible', { count: eligible.length })}</Button>
              <Button size="sm" leftIcon={<Award className="h-4 w-4" />} disabled={selected.length === 0} loading={issue.isPending} onClick={() => issue.mutate()}>{t('center.certificate.issue', { count: selected.length })}</Button>
            </div>
            <Card className="p-0">
              {students.length === 0 ? <p className="p-4 text-ds-sm text-fg-secondary">{t('common.noData')}</p> : (
                <ul className="divide-y divide-border-subtle">
                  {students.map((s) => (
                    <li key={s.studentId} className="flex flex-wrap items-center justify-between gap-3 p-4">
                      <div className="min-w-0">
                        <Checkbox
                          label={s.studentName}
                          disabled={!s.isEligible || Boolean(s.certificateId)}
                          checked={selected.includes(s.studentId)}
                          onCheckedChange={(on) => setSelected((c) => (on ? [...c, s.studentId] : c.filter((id) => id !== s.studentId)))}
                        />
                        <p className="mt-1 pl-7 text-ds-xs tabular-nums text-fg-secondary">
                          {t('center.certificate.numbers', { progress: s.progressPercent, attendance: s.attendancePercent, score: s.averageScore ?? '–' })}
                        </p>
                      </div>
                      <div className="flex items-center gap-2">
                        {s.certificateId ? (
                          <>
                            <span className="font-mono text-ds-xs text-fg-secondary">{s.code}</span>
                            <Button size="sm" variant="secondary" leftIcon={<Download className="h-4 w-4" />} onClick={() => void download(s.certificateId!, s.code ?? 'certificate')}>PDF</Button>
                            {isAdmin && <Button size="sm" variant="text" onClick={() => { setReason(''); setRevoking(s); }}>{t('center.certificate.revoke')}</Button>}
                          </>
                        ) : <Badge tone={s.isEligible ? 'success' : 'neutral'}>{t(s.isEligible ? 'center.certificate.eligible' : 'center.certificate.notYet')}</Badge>}
                      </div>
                    </li>
                  ))}
                </ul>
              )}
            </Card>
            <Dialog
              open={revoking !== null}
              onOpenChange={(open) => !open && setRevoking(null)}
              title={t('center.certificate.revoke')}
              description={t('center.certificate.revokeHint', { name: revoking?.studentName })}
              footer={
                <>
                  <Button variant="secondary" onClick={() => setRevoking(null)}>{t('common.cancel')}</Button>
                  <Button variant="danger" disabled={!reason.trim()} loading={revoke.isPending} onClick={() => revoke.mutate()}>{t('center.certificate.revoke')}</Button>
                </>
              }
            >
              <Textarea label={t('center.reason')} required maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} />
            </Dialog>
          </div>
        );
      }}
    </QueryView>
  );
}

function RuleForm({ rule, courseId, queryKey }: { rule: Rule; courseId: string; queryKey: string[] }) {
  const { t } = useTranslation();
  const [form, setForm] = useState(rule);
  useEffect(() => setForm(rule), [rule]);
  const save = useAction(() => api.put(`/courses/${courseId}/certificate-rule`, form), { refresh: [queryKey], success: t('center.saved') });
  return (
    <Card>
      <form className="space-y-4" onSubmit={(e: FormEvent) => { e.preventDefault(); save.mutate(); }}>
        <Switch checked={form.isEnabled} onCheckedChange={(isEnabled) => setForm({ ...form, isEnabled })} label={t('center.certificate.enable')} description={t('center.certificate.enableHint')} />
        <div className="grid gap-3 sm:grid-cols-3">
          {([['minProgressPercent', 100, 1], ['minAttendancePercent', 100, 1], ['minAverageScore', 10, 0.1]] as const).map(([field, max, step]) => (
            <Input key={field} type="number" required min={0} max={max} step={step} label={t(`center.certificate.${field}`)} value={Number.isNaN(form[field]) ? '' : form[field]} onChange={(e) => setForm({ ...form, [field]: e.target.valueAsNumber })} />
          ))}
        </div>
        <div className="flex justify-end"><Button type="submit" size="sm" variant="secondary" loading={save.isPending}>{t('common.save')}</Button></div>
      </form>
    </Card>
  );
}

interface MyCertificate { id: string; code: string; courseName: string; issuedAt: string }

export function MyCourseCertificates() {
  const { t } = useTranslation();
  const { date } = useFormat();
  const download = useCertificateDownload();
  const query = useQuery({ queryKey: ['my-course-certificates'], queryFn: async () => (await api.get<MyCertificate[]>('/students/me/course-certificates')).data });
  return (
    <section className="space-y-3">
      <h2 className="text-ds-lg font-semibold text-fg">{t('center.certificate.mine')}</h2>
      <QueryView query={query} rows={2} isEmpty={(d) => d.length === 0} emptyTitle={t('center.certificate.none')} emptyDescription={t('center.certificate.noneHint')}>
        {(items) => (
          <ul className="grid gap-4 md:grid-cols-2">
            {items.map((c) => (
              <li key={c.id}>
                <Card className="flex h-full flex-col gap-2">
                  <h3 className="text-ds-base font-semibold text-fg">{c.courseName}</h3>
                  <p className="text-ds-xs text-fg-secondary">{t('center.certificate.issuedAt')}: {date(c.issuedAt)}</p>
                  <p className="font-mono text-ds-xs text-fg-secondary">{c.code}</p>
                  <div className="mt-auto flex gap-2 pt-2">
                    <Button size="sm" leftIcon={<Download className="h-4 w-4" />} onClick={() => void download(c.id, c.code)}>PDF</Button>
                    <a href={`/verify/${encodeURIComponent(c.code)}`} target="_blank" rel="noopener noreferrer" className="inline-flex items-center text-ds-sm font-medium text-accent underline">{t('center.certificate.verify')}</a>
                  </div>
                </Card>
              </li>
            ))}
          </ul>
        )}
      </QueryView>
    </section>
  );
}
