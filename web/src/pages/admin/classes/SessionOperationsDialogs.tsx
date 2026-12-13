import { useMutation, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, CalendarClock, UserCheck, XCircle } from 'lucide-react';
import { FormEvent, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Chip, Dialog, Input, Select, Tabs, Textarea, useToast } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type { ClassGroupDto, ClassroomDto, ClassSessionDto, UserDto } from '../../../lib/types';
import { defaultDateTimeLocal, todayIsoDate, toDateTimeLocalValue, WEEK_DAYS } from './useAdminClassesData';

interface ScheduleSingleDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  classes: ClassGroupDto[];
  classrooms: ClassroomDto[];
}

export function ScheduleSingleDialog({ open, onOpenChange, classes, classrooms }: ScheduleSingleDialogProps) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [classId, setClassId] = useState('');
  const [roomId, setRoomId] = useState('');
  const [startsAt, setStartsAt] = useState(() => defaultDateTimeLocal(1));
  const [endsAt, setEndsAt] = useState(() => defaultDateTimeLocal(3));
  const [topic, setTopic] = useState('');
  const [conflict, setConflict] = useState<string | null>(null);

  useEffect(() => {
    if (open) setConflict(null);
  }, [open]);

  const mutation = useMutation({
    mutationFn: async () => {
      const targetClassId = classId || classes[0]?.id;
      const targetRoomId = roomId || classrooms[0]?.id;
      if (!targetClassId || !targetRoomId) throw new Error('Class and classroom are required.');
      await api.post(`/classes/${targetClassId}/sessions`, {
        classroomId: targetRoomId,
        startsAt: new Date(startsAt).toISOString(),
        endsAt: new Date(endsAt).toISOString(),
        topicTitle: topic.trim() || null,
      });
    },
    onSuccess: () => {
      setConflict(null);
      setTopic('');
      onOpenChange(false);
      toast({ tone: 'success', title: t('lms.sessionCreated') });
      void queryClient.invalidateQueries({ queryKey: ['sessions'] });
      void queryClient.invalidateQueries({ queryKey: ['class-session-progress'] });
    },
    onError: (err) => setConflict(extractErrorMessage(err)),
  });

  return (
    <Dialog open={open} onOpenChange={onOpenChange} title={t('lms.scheduleSingle')} size="md">
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault();
          mutation.mutate();
        }}
        className="space-y-4"
      >
        <Select
          label={t('lms.classLabel')}
          value={classId || classes[0]?.id || ''}
          onValueChange={setClassId}
          options={classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
        />
        <Select
          label={t('lms.classroomLabel')}
          value={roomId || classrooms[0]?.id || ''}
          onValueChange={setRoomId}
          options={classrooms.map((r) => ({ value: r.id, label: `${r.code} - ${r.name}` }))}
        />
        <div className="grid gap-3 sm:grid-cols-2">
          <Input
            label={t('lms.startsAt')}
            type="datetime-local"
            required
            value={startsAt}
            onChange={(e) => setStartsAt(e.target.value)}
          />
          <Input
            label={t('lms.endsAt')}
            type="datetime-local"
            required
            value={endsAt}
            onChange={(e) => setEndsAt(e.target.value)}
          />
        </div>
        <Input label={t('lms.topicTitle')} value={topic} onChange={(e) => setTopic(e.target.value)} />
        {conflict && (
          <div role="alert" className="flex items-start gap-2 rounded-control border border-warning/40 bg-warning-bg px-3.5 py-2.5 text-ds-sm text-warning">
            <AlertTriangle className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
            <div>
              <div className="font-semibold">{t('lms.conflictTitle')}</div>
              <div className="text-ds-xs mt-0.5">{conflict}</div>
            </div>
          </div>
        )}
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={() => onOpenChange(false)}>
            {t('common.cancel')}
          </Button>
          <Button type="submit" loading={mutation.isPending}>
            {t('common.save')}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

interface ScheduleRecurringDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  classes: ClassGroupDto[];
  classrooms: ClassroomDto[];
}

export function ScheduleRecurringDialog({ open, onOpenChange, classes, classrooms }: ScheduleRecurringDialogProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [classId, setClassId] = useState('');
  const [roomId, setRoomId] = useState('');
  const [firstDate, setFirstDate] = useState(todayIsoDate);
  const [startTime, setStartTime] = useState('18:30');
  const [duration, setDuration] = useState(90);
  const [days, setDays] = useState<string[]>(['Monday', 'Wednesday']);
  const [totalSessions, setTotalSessions] = useState(4);
  const [prefix, setPrefix] = useState('');
  const [conflict, setConflict] = useState<string | null>(null);

  useEffect(() => {
    if (open) setConflict(null);
  }, [open]);

  const mutation = useMutation({
    mutationFn: async () => {
      const targetClassId = classId || classes[0]?.id;
      const targetRoomId = roomId || classrooms[0]?.id;
      if (!targetClassId || !targetRoomId) throw new Error('Class and classroom are required.');
      const res = await api.post<ClassSessionDto[]>(`/classes/${targetClassId}/sessions/recurring`, {
        classroomId: targetRoomId,
        firstDate,
        startTime: `${startTime}:00`,
        durationMinutes: duration,
        utcOffsetMinutes: -new Date().getTimezoneOffset(),
        daysOfWeek: days,
        totalSessions,
        topicTitlePrefix: prefix.trim() || null,
      });
      return res.data;
    },
    onSuccess: (created) => {
      setConflict(null);
      onOpenChange(false);
      toast({ tone: 'success', title: t('lms.recurringCreated', { count: created.length }) });
      void queryClient.invalidateQueries({ queryKey: ['sessions'] });
      void queryClient.invalidateQueries({ queryKey: ['class-session-progress'] });
    },
    onError: (err) => setConflict(extractErrorMessage(err)),
  });

  return (
    <Dialog open={open} onOpenChange={onOpenChange} title={t('lms.scheduleRecurring')} size="md">
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault();
          mutation.mutate();
        }}
        className="space-y-4"
      >
        <div className="grid gap-3 sm:grid-cols-2">
          <Select
            label={t('lms.classLabel')}
            value={classId || classes[0]?.id || ''}
            onValueChange={setClassId}
            options={classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
          />
          <Select
            label={t('lms.classroomLabel')}
            value={roomId || classrooms[0]?.id || ''}
            onValueChange={setRoomId}
            options={classrooms.map((r) => ({ value: r.id, label: `${r.code} - ${r.name}` }))}
          />
        </div>
        <div className="grid gap-3 sm:grid-cols-3">
          <Input
            label={t('lms.firstDate')}
            type="date"
            required
            value={firstDate}
            onChange={(e) => setFirstDate(e.target.value)}
          />
          <Input
            label={t('lms.startTime')}
            type="time"
            required
            value={startTime}
            onChange={(e) => setStartTime(e.target.value)}
          />
          <Input
            label={t('lms.durationMinutes')}
            type="number"
            min={30}
            value={duration}
            onChange={(e) => setDuration(Number(e.target.value))}
          />
        </div>
        <div className="space-y-1.5">
          <span className="block text-ds-sm font-medium text-fg">{t('lms.daysOfWeek')}</span>
          <div className="flex flex-wrap gap-1.5">
            {WEEK_DAYS.map((d) => (
              <Chip
                key={d.value}
                label={locale === 'vi' ? d.labelVi : d.labelEn}
                selected={days.includes(d.value)}
                onClick={() =>
                  setDays((prev) =>
                    prev.includes(d.value) ? prev.filter((x) => x !== d.value) : [...prev, d.value]
                  )
                }
              />
            ))}
          </div>
        </div>
        <div className="grid gap-3 sm:grid-cols-2">
          <Input
            label={t('lms.totalSessions')}
            type="number"
            min={1}
            max={60}
            value={totalSessions}
            onChange={(e) => setTotalSessions(Number(e.target.value))}
          />
          <Input label={t('lms.topicTitle')} value={prefix} onChange={(e) => setPrefix(e.target.value)} />
        </div>
        {conflict && (
          <div role="alert" className="flex items-start gap-2 rounded-control border border-warning/40 bg-warning-bg px-3.5 py-2.5 text-ds-sm text-warning">
            <AlertTriangle className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
            <div>
              <div className="font-semibold">{t('lms.conflictTitle')}</div>
              <div className="text-ds-xs mt-0.5">{conflict}</div>
            </div>
          </div>
        )}
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={() => onOpenChange(false)}>
            {t('common.cancel')}
          </Button>
          <Button type="submit" loading={mutation.isPending} disabled={days.length === 0}>
            {t('common.save')}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

interface SessionManageDialogProps {
  session: ClassSessionDto | null;
  onClose: () => void;
  classrooms: ClassroomDto[];
  teachers: UserDto[];
}

export function SessionManageDialog({ session, onClose, classrooms, teachers }: SessionManageDialogProps) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [classroomId, setClassroomId] = useState('');
  const [startsAt, setStartsAt] = useState('');
  const [endsAt, setEndsAt] = useState('');
  const [rescheduleNotes, setRescheduleNotes] = useState('');
  const [subTeacherId, setSubTeacherId] = useState('');
  const [subNotes, setSubNotes] = useState('');
  const [cancelReason, setCancelReason] = useState('');
  const [conflictError, setConflictError] = useState<string | null>(null);

  useEffect(() => {
    if (!session) return;
    setClassroomId(session.classroomId);
    setStartsAt(toDateTimeLocalValue(session.startsAt));
    setEndsAt(toDateTimeLocalValue(session.endsAt));
    setRescheduleNotes('');
    setSubTeacherId(teachers.find((tr) => tr.id !== session.teacherId)?.id ?? teachers[0]?.id ?? '');
    setSubNotes('');
    setCancelReason('');
    setConflictError(null);
  }, [session, teachers]);

  const rescheduleMutation = useMutation({
    mutationFn: async () => {
      if (!session) return;
      await api.put(`/sessions/${session.id}/reschedule`, {
        classroomId,
        startsAt: new Date(startsAt).toISOString(),
        endsAt: new Date(endsAt).toISOString(),
        notes: rescheduleNotes.trim() || null,
      });
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('lms.ops.sessionRescheduled') });
      void queryClient.invalidateQueries({ queryKey: ['sessions'] });
      void queryClient.invalidateQueries({ queryKey: ['class-session-progress'] });
      onClose();
    },
    onError: (err) => setConflictError(extractErrorMessage(err)),
  });

  const substituteMutation = useMutation({
    mutationFn: async () => {
      if (!session || !subTeacherId) return;
      await api.post(`/sessions/${session.id}/substitute`, {
        substituteTeacherId: subTeacherId,
        notes: subNotes.trim() || null,
      });
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('lms.ops.substituteAssigned') });
      void queryClient.invalidateQueries({ queryKey: ['sessions'] });
      onClose();
    },
    onError: (err) => setConflictError(extractErrorMessage(err)),
  });

  const cancelMutation = useMutation({
    mutationFn: async () => {
      if (!session) return;
      await api.post(`/sessions/${session.id}/cancel`, { reason: cancelReason.trim() });
    },
    onSuccess: () => {
      toast({ tone: 'info', title: t('lms.ops.sessionCancelled') });
      void queryClient.invalidateQueries({ queryKey: ['sessions'] });
      void queryClient.invalidateQueries({ queryKey: ['class-session-progress'] });
      onClose();
    },
    onError: (err) => setConflictError(extractErrorMessage(err)),
  });

  return (
    <Dialog
      open={Boolean(session)}
      onOpenChange={(open) => !open && onClose()}
      title={session ? `${session.className}${session.topicTitle ? ` · ${session.topicTitle}` : ''}` : ''}
      size="md"
    >
      {session && (
        <div className="space-y-4">
          {conflictError && (
            <div role="alert" className="flex items-start gap-2 rounded-control border border-warning/40 bg-warning-bg px-3.5 py-2.5 text-ds-sm text-warning">
              <AlertTriangle className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
              <div>
                <div className="font-semibold">{t('lms.conflictTitle')}</div>
                <div className="text-ds-xs mt-0.5">{conflictError}</div>
              </div>
            </div>
          )}

          <Tabs
            onValueChange={() => setConflictError(null)}
            items={[
              {
                value: 'reschedule',
                label: t('lms.ops.rescheduleTab'),
                icon: <CalendarClock className="h-4 w-4" />,
                content: (
                  <form
                    onSubmit={(e: FormEvent) => {
                      e.preventDefault();
                      rescheduleMutation.mutate();
                    }}
                    className="space-y-3"
                  >
                    <Select
                      label={t('lms.classroomLabel')}
                      value={classroomId}
                      onValueChange={setClassroomId}
                      options={classrooms.map((r) => ({ value: r.id, label: `${r.code} - ${r.name}` }))}
                    />
                    <div className="grid gap-3 sm:grid-cols-2">
                      <Input
                        label={t('lms.startsAt')}
                        type="datetime-local"
                        required
                        value={startsAt}
                        onChange={(e) => setStartsAt(e.target.value)}
                      />
                      <Input
                        label={t('lms.endsAt')}
                        type="datetime-local"
                        required
                        value={endsAt}
                        onChange={(e) => setEndsAt(e.target.value)}
                      />
                    </div>
                    <Input
                      label={t('lms.ops.notesOptional')}
                      value={rescheduleNotes}
                      onChange={(e) => setRescheduleNotes(e.target.value)}
                    />
                    <div className="flex justify-end gap-2 pt-2">
                      <Button variant="secondary" onClick={onClose}>
                        {t('common.cancel')}
                      </Button>
                      <Button type="submit" loading={rescheduleMutation.isPending}>
                        {t('lms.ops.rescheduleBtn')}
                      </Button>
                    </div>
                  </form>
                ),
              },
              {
                value: 'substitute',
                label: t('lms.ops.substituteTab'),
                icon: <UserCheck className="h-4 w-4" />,
                content: (
                  <form
                    onSubmit={(e: FormEvent) => {
                      e.preventDefault();
                      substituteMutation.mutate();
                    }}
                    className="space-y-3"
                  >
                    <Select
                      label={t('lms.ops.substituteTeacher')}
                      value={subTeacherId}
                      onValueChange={setSubTeacherId}
                      options={teachers.map((tr) => ({ value: tr.id, label: `${tr.fullName} (${tr.email})` }))}
                    />
                    <Input
                      label={t('lms.ops.notesOptional')}
                      value={subNotes}
                      onChange={(e) => setSubNotes(e.target.value)}
                    />
                    <div className="flex justify-end gap-2 pt-2">
                      <Button variant="secondary" onClick={onClose}>
                        {t('common.cancel')}
                      </Button>
                      <Button type="submit" loading={substituteMutation.isPending} disabled={!subTeacherId}>
                        {t('lms.ops.assignSubstituteBtn')}
                      </Button>
                    </div>
                  </form>
                ),
              },
              {
                value: 'cancel',
                label: t('lms.ops.cancelSessionTab'),
                icon: <XCircle className="h-4 w-4" />,
                content: (
                  <form
                    onSubmit={(e: FormEvent) => {
                      e.preventDefault();
                      if (cancelReason.trim()) cancelMutation.mutate();
                    }}
                    className="space-y-3"
                  >
                    <div role="alert" className="rounded-control border border-danger/30 bg-danger-bg px-3.5 py-2.5 text-ds-xs text-danger">
                      {t('lms.ops.cancelSessionConsequence')}
                    </div>
                    <Textarea
                      label={t('lms.ops.reasonRequired')}
                      required
                      rows={3}
                      value={cancelReason}
                      onChange={(e) => setCancelReason(e.target.value)}
                    />
                    <div className="flex justify-end gap-2 pt-2">
                      <Button variant="secondary" onClick={onClose}>
                        {t('common.cancel')}
                      </Button>
                      <Button
                        type="submit"
                        variant="danger"
                        loading={cancelMutation.isPending}
                        disabled={!cancelReason.trim()}
                      >
                        {t('lms.ops.confirmCancelSession')}
                      </Button>
                    </div>
                  </form>
                ),
              },
            ]}
          />
        </div>
      )}
    </Dialog>
  );
}
