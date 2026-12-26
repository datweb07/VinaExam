import { useMutation } from '@tanstack/react-query';
import { Link2 } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Card, CardHeader, Input, Select, useToast } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { useAction } from '../../../features/center/shared';
import { useAuth } from '../../../lib/auth';
import { api, extractErrorMessage } from '../../../lib/api';
import type { AttendanceStatus, ClassGroupDto, ClassSessionDto, UserDto } from '../../../lib/types';

interface AttendanceGradesTabProps {
  classes: ClassGroupDto[];
  sessions: ClassSessionDto[];
  students: UserDto[];
}

export function AttendanceGradesTab({ classes, sessions, students }: AttendanceGradesTabProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { toast } = useToast();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [attSessionId, setAttSessionId] = useState('');
  const [attStudentId, setAttStudentId] = useState('');
  const [attStatus, setAttStatus] = useState<AttendanceStatus>('Present');
  const [attNote, setAttNote] = useState('');

  const [grClassId, setGrClassId] = useState('');
  const [grStudentId, setGrStudentId] = useState('');
  const [grTitle, setGrTitle] = useState('');
  const [grScore, setGrScore] = useState(8);
  const [grMaxScore, setGrMaxScore] = useState(10);
  const [grWeight, setGrWeight] = useState(1);
  const [grComment, setGrComment] = useState('');

  const isAdmin = useAuth().user?.role === 'Admin';
  const unlock = useAction((sessionId: string) => api.post(`/sessions/${sessionId}/attendance/unlock`, { hours: 24 }), { success: t('center.unlocked') });

  const attendanceMutation = useMutation({
    mutationFn: async () => {
      const sid = attSessionId || sessions[0]?.id;
      const stId = attStudentId || students[0]?.id;
      if (!sid || !stId) throw new Error('Session and student are required.');
      await api.put(`/sessions/${sid}/attendance`, {
        entries: [{ studentId: stId, status: attStatus, note: attNote.trim() || null }],
      });
    },
    onSuccess: () => {
      setAttNote('');
      toast({ tone: 'success', title: t('lms.attendanceSaved') });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const gradeMutation = useMutation({
    mutationFn: async () => {
      const cid = grClassId || classes[0]?.id;
      const stId = grStudentId || students[0]?.id;
      if (!cid || !stId) throw new Error('Class and student are required.');
      await api.post(`/classes/${cid}/grades`, {
        studentId: stId,
        title: grTitle.trim(),
        score: grScore,
        maxScore: grMaxScore,
        weight: grWeight,
        comment: grComment.trim() || null,
      });
    },
    onSuccess: () => {
      setGrTitle('');
      setGrComment('');
      toast({ tone: 'success', title: t('lms.gradeSaved') });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <div className="grid gap-6 lg:grid-cols-2">
      <Card>
        <CardHeader title={t('lms.recordAttendance')} />
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            attendanceMutation.mutate();
          }}
          className="mt-4 space-y-3"
        >
          <Select
            label={t('lms.selectSession')}
            value={attSessionId || sessions[0]?.id || ''}
            onValueChange={setAttSessionId}
            options={sessions.map((s) => ({
              value: s.id,
              label: `${s.className} · ${new Date(s.startsAt).toLocaleString(intlLocale)}`,
            }))}
          />
          <Select
            label={t('lms.studentLabel')}
            value={attStudentId || students[0]?.id || ''}
            onValueChange={setAttStudentId}
            options={students.map((st) => ({ value: st.id, label: `${st.fullName} (${st.email})` }))}
          />
          <Select
            label={t('common.status')}
            value={attStatus}
            onValueChange={(v) => setAttStatus(v as AttendanceStatus)}
            options={[
              { value: 'Present', label: t('dashboard.parent.present') },
              { value: 'Late', label: t('dashboard.parent.late') },
              { value: 'Absent', label: t('dashboard.parent.absent') },
            ]}
          />
          <Input label={t('lms.attendanceNote')} value={attNote} onChange={(e) => setAttNote(e.target.value)} />
          <Button type="submit" loading={attendanceMutation.isPending}>
            {t('lms.recordAttendance')}
          </Button>
          {isAdmin && sessions.length > 0 && (
            <div className="border-t border-border-subtle pt-3">
              <p className="mb-2 text-ds-xs text-fg-secondary">{t('center.unlockHint')}</p>
              <Button type="button" size="sm" variant="secondary" loading={unlock.isPending} onClick={() => unlock.mutate(attSessionId || sessions[0].id)}>
                {t('center.unlock')}
              </Button>
            </div>
          )}
        </form>
      </Card>

      <Card>
        <CardHeader title={t('lms.recordGrade')} />
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            gradeMutation.mutate();
          }}
          className="mt-4 space-y-3"
        >
          <Select
            label={t('lms.classLabel')}
            value={grClassId || classes[0]?.id || ''}
            onValueChange={setGrClassId}
            options={classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
          />
          <Select
            label={t('lms.studentLabel')}
            value={grStudentId || students[0]?.id || ''}
            onValueChange={setGrStudentId}
            options={students.map((st) => ({ value: st.id, label: `${st.fullName} (${st.email})` }))}
          />
          <Input label={t('lms.gradeTitle')} required value={grTitle} onChange={(e) => setGrTitle(e.target.value)} />
          <div className="grid grid-cols-3 gap-2">
            <Input
              label={t('lms.gradeScore')}
              type="number"
              step="0.5"
              min={0}
              value={grScore}
              onChange={(e) => setGrScore(Number(e.target.value))}
            />
            <Input
              label={t('lms.gradeMaxScore')}
              type="number"
              step="0.5"
              min={1}
              value={grMaxScore}
              onChange={(e) => setGrMaxScore(Number(e.target.value))}
            />
            <Input
              label={t('lms.gradeWeight')}
              type="number"
              step="0.1"
              min={0.1}
              value={grWeight}
              onChange={(e) => setGrWeight(Number(e.target.value))}
            />
          </div>
          <Input label={t('lms.gradeComment')} value={grComment} onChange={(e) => setGrComment(e.target.value)} />
          <Button type="submit" loading={gradeMutation.isPending}>
            {t('lms.recordGrade')}
          </Button>
        </form>
      </Card>
    </div>
  );
}

interface ParentLinksTabProps {
  parents: UserDto[];
  students: UserDto[];
}

export function ParentLinksTab({ parents, students }: ParentLinksTabProps) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const [lkParentId, setLkParentId] = useState('');
  const [lkStudentId, setLkStudentId] = useState('');
  const [lkRel, setLkRel] = useState('Parent');

  const linkParentMutation = useMutation({
    mutationFn: async () => {
      const pid = lkParentId || parents[0]?.id;
      const stId = lkStudentId || students[0]?.id;
      if (!pid || !stId) throw new Error('Parent and student are required.');
      await api.post('/parents/links', {
        parentId: pid,
        studentId: stId,
        relationship: lkRel.trim() || 'Parent',
      });
    },
    onSuccess: () => toast({ tone: 'success', title: t('lms.parentLinked') }),
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <Card className="max-w-lg">
      <CardHeader title={t('lms.tabs.parentLinks')} />
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault();
          linkParentMutation.mutate();
        }}
        className="mt-4 space-y-4"
      >
        <Select
          label={t('lms.parentLabel')}
          value={lkParentId || parents[0]?.id || ''}
          onValueChange={setLkParentId}
          options={parents.map((p) => ({ value: p.id, label: `${p.fullName} (${p.email})` }))}
        />
        <Select
          label={t('lms.studentLabel')}
          value={lkStudentId || students[0]?.id || ''}
          onValueChange={setLkStudentId}
          options={students.map((st) => ({ value: st.id, label: `${st.fullName} (${st.email})` }))}
        />
        <Input label={t('lms.relationship')} value={lkRel} onChange={(e) => setLkRel(e.target.value)} />
        <Button type="submit" loading={linkParentMutation.isPending} leftIcon={<Link2 className="h-4 w-4" />}>
          {t('lms.linkParent')}
        </Button>
      </form>
    </Card>
  );
}
