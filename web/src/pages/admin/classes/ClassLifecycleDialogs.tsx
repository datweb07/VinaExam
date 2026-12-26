import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle } from 'lucide-react';
import { FormEvent, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Dialog, Input, Select, Textarea, useToast } from '../../../components/ui';
import { TermSelect } from '../../../features/center/Terms';
import { api, extractErrorMessage } from '../../../lib/api';
import type {
  ClassGroupDto,
  ClassGroupStatus,
  ClassroomDto,
  CourseDto,
  UserDto,
} from '../../../lib/types';
import { defaultDateTimeLocal, todayIsoDate } from './useAdminClassesData';

interface CreateClassDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  courses: CourseDto[];
  teachers: UserDto[];
}

export function CreateClassDialog({ open, onOpenChange, courses, teachers }: CreateClassDialogProps) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [courseId, setCourseId] = useState('');
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [teacherId, setTeacherId] = useState('');
  const [maxStudents, setMaxStudents] = useState(25);
  const [startDate, setStartDate] = useState(todayIsoDate);
  const [endDate, setEndDate] = useState('');
  const [academicTermId, setAcademicTermId] = useState<string | null>(null);

  const createMutation = useMutation({
    mutationFn: async () => {
      await api.post('/classes', {
        courseId: courseId || courses[0]?.id,
        code: code.trim(),
        name: name.trim(),
        teacherId: teacherId || teachers[0]?.id,
        maxStudents,
        startDate,
        endDate: endDate || null,
        academicTermId,
      });
    },
    onSuccess: () => {
      onOpenChange(false);
      setCode('');
      setName('');
      setEndDate('');
      toast({ tone: 'success', title: t('lms.classCreated') });
      void queryClient.invalidateQueries({ queryKey: ['classes'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <Dialog open={open} onOpenChange={onOpenChange} title={t('lms.createClass')} size="md">
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault();
          createMutation.mutate();
        }}
        className="space-y-3"
      >
        <Select
          label={t('lms.courseLabel')}
          value={courseId || courses[0]?.id || ''}
          onValueChange={setCourseId}
          options={courses.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
        />
        <div className="grid gap-3 sm:grid-cols-2">
          <Input label={t('lms.code')} required value={code} onChange={(e) => setCode(e.target.value)} />
          <Input label={t('lms.name')} required value={name} onChange={(e) => setName(e.target.value)} />
        </div>
        <Select
          label={t('lms.teacherLabel')}
          value={teacherId || teachers[0]?.id || ''}
          onValueChange={setTeacherId}
          options={teachers.map((tr) => ({ value: tr.id, label: tr.fullName }))}
        />
        <div className="grid gap-3 sm:grid-cols-3">
          <Input
            label={t('lms.maxStudents')}
            type="number"
            min={1}
            max={200}
            value={maxStudents}
            onChange={(e) => setMaxStudents(Number(e.target.value))}
          />
          <Input
            label={t('lms.startDate')}
            type="date"
            required
            value={startDate}
            onChange={(e) => setStartDate(e.target.value)}
          />
          <Input
            label={t('lms.ops.endDateOptional')}
            type="date"
            value={endDate}
            onChange={(e) => setEndDate(e.target.value)}
          />
        </div>
        <TermSelect value={academicTermId} onChange={setAcademicTermId} noneLabel={t('terms.none')} />
        <div className="flex justify-end gap-2 pt-2">
          <Button variant="secondary" onClick={() => onOpenChange(false)}>
            {t('common.cancel')}
          </Button>
          <Button type="submit" loading={createMutation.isPending}>
            {t('common.create')}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

interface EditClassDialogProps {
  target: ClassGroupDto | null;
  onClose: () => void;
  teachers: UserDto[];
}

export function EditClassDialog({ target, onClose, teachers }: EditClassDialogProps) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [name, setName] = useState('');
  const [teacherId, setTeacherId] = useState('');
  const [maxStudents, setMaxStudents] = useState(25);
  const [startDate, setStartDate] = useState(todayIsoDate);
  const [endDate, setEndDate] = useState('');
  const [status, setStatus] = useState<ClassGroupStatus>('Active');
  const [branchId, setBranchId] = useState('none');
  const [academicTermId, setAcademicTermId] = useState<string | null>(null);
  const branches = useQuery({
    queryKey: ['admin-branches'],
    queryFn: async () => (await api.get<Array<{ id: string; name: string; isActive: boolean }>>('/admin/branches')).data,
    enabled: Boolean(target),
    retry: false,
  });

  useEffect(() => {
    if (!target) return;
    setName(target.name);
    setTeacherId(target.teacherId);
    setMaxStudents(target.maxStudents);
    setStartDate(target.startDate);
    setEndDate(target.endDate ?? '');
    setStatus(target.isActive ? 'Active' : 'Cancelled');
    setBranchId(target.branchId ?? 'none');
    setAcademicTermId(target.academicTermId ?? null);
  }, [target]);

  const updateMutation = useMutation({
    mutationFn: async () => {
      if (!target) return;
      await api.put(`/classes/${target.id}`, {
        name: name.trim(),
        teacherId,
        maxStudents,
        startDate,
        endDate: endDate || null,
        status,
      });
      if (branchId !== (target.branchId ?? 'none')) {
        await api.put(`/admin/classes/${target.id}/branch`, { branchId: branchId === 'none' ? null : branchId });
      }
      if (academicTermId !== (target.academicTermId ?? null)) {
        await api.put(`/classes/${target.id}/academic-term`, { academicTermId });
      }
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('lms.ops.classUpdated') });
      void queryClient.invalidateQueries({ queryKey: ['classes'] });
      if (target) {
        void queryClient.invalidateQueries({ queryKey: ['class-session-progress', target.id] });
      }
      onClose();
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <Dialog open={Boolean(target)} onOpenChange={(open) => !open && onClose()} title={t('lms.ops.editClassTitle')} size="md">
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault();
          updateMutation.mutate();
        }}
        className="space-y-3"
      >
        <Input label={t('lms.name')} required value={name} onChange={(e) => setName(e.target.value)} />
        <Select
          label={t('lms.teacherLabel')}
          value={teacherId}
          onValueChange={setTeacherId}
          options={teachers.map((tr) => ({ value: tr.id, label: tr.fullName }))}
        />
        <div className="grid gap-3 sm:grid-cols-3">
          <Input
            label={t('lms.maxStudents')}
            type="number"
            min={1}
            max={200}
            value={maxStudents}
            onChange={(e) => setMaxStudents(Number(e.target.value))}
          />
          <Input
            label={t('lms.startDate')}
            type="date"
            required
            value={startDate}
            onChange={(e) => setStartDate(e.target.value)}
          />
          <Input
            label={t('lms.ops.endDateOptional')}
            type="date"
            value={endDate}
            onChange={(e) => setEndDate(e.target.value)}
          />
        </div>
        <Select
          label={t('common.status')}
          value={status}
          onValueChange={(v) => setStatus(v as ClassGroupStatus)}
          options={[
            { value: 'Active', label: t('lms.classStatus.Active') },
            { value: 'Completed', label: t('lms.classStatus.Completed') },
            { value: 'Cancelled', label: t('lms.classStatus.Cancelled') },
          ]}
        />
        <TermSelect value={academicTermId} onChange={setAcademicTermId} noneLabel={t('terms.none')} />
        {(branches.data?.length ?? 0) > 0 && (
          <Select
            label={t('center.branch')}
            value={branchId}
            onValueChange={setBranchId}
            options={[{ value: 'none', label: t('center.noBranch') }, ...(branches.data ?? []).filter((b) => b.isActive || b.id === branchId).map((b) => ({ value: b.id, label: b.name }))]}
          />
        )}
        <div className="flex justify-end gap-2 pt-2">
          <Button variant="secondary" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button type="submit" loading={updateMutation.isPending}>
            {t('common.save')}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

interface CancelClassDialogProps {
  target: ClassGroupDto | null;
  onClose: () => void;
}

export function CancelClassDialog({ target, onClose }: CancelClassDialogProps) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const [reason, setReason] = useState('');

  useEffect(() => {
    if (target) setReason('');
  }, [target]);

  const cancelMutation = useMutation({
    mutationFn: async () => {
      if (!target) return;
      await api.post(`/classes/${target.id}/cancel`, { reason: reason.trim() });
    },
    onSuccess: () => {
      toast({ tone: 'info', title: t('lms.ops.classCancelled') });
      void queryClient.invalidateQueries({ queryKey: ['classes'] });
      void queryClient.invalidateQueries({ queryKey: ['sessions'] });
      if (target) {
        void queryClient.invalidateQueries({ queryKey: ['class-session-progress', target.id] });
      }
      onClose();
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <Dialog
      open={Boolean(target)}
      onOpenChange={(open) => !open && onClose()}
      title={t('lms.ops.cancelClassTitle', { name: target?.name ?? '' })}
      size="md"
    >
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault();
          if (reason.trim()) cancelMutation.mutate();
        }}
        className="space-y-4"
      >
        <div role="alert" className="flex items-start gap-2.5 rounded-control border border-danger/30 bg-danger-bg px-3.5 py-2.5 text-ds-sm text-danger">
          <AlertTriangle className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
          <p>{t('lms.ops.cancelClassConsequence')}</p>
        </div>
        <Textarea
          label={t('lms.ops.reasonRequired')}
          required
          rows={3}
          placeholder={t('lms.ops.cancelClassReasonPlaceholder')}
          value={reason}
          onChange={(e) => setReason(e.target.value)}
        />
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button type="submit" variant="danger" loading={cancelMutation.isPending} disabled={!reason.trim()}>
            {t('lms.ops.confirmCancelClass')}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

interface CreateMakeupDialogProps {
  targetClass: ClassGroupDto | null;
  onClose: () => void;
  classrooms: ClassroomDto[];
  teachers: UserDto[];
}

export function CreateMakeupDialog({ targetClass, onClose, classrooms, teachers }: CreateMakeupDialogProps) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [classroomId, setClassroomId] = useState('');
  const [startsAt, setStartsAt] = useState(() => defaultDateTimeLocal(24));
  const [endsAt, setEndsAt] = useState(() => defaultDateTimeLocal(26));
  const [substituteTeacherId, setSubstituteTeacherId] = useState('__default__');
  const [topicTitle, setTopicTitle] = useState('');
  const [notes, setNotes] = useState('');
  const [conflictError, setConflictError] = useState<string | null>(null);

  useEffect(() => {
    if (!targetClass) return;
    setClassroomId(classrooms[0]?.id ?? '');
    setStartsAt(defaultDateTimeLocal(24));
    setEndsAt(defaultDateTimeLocal(26));
    setSubstituteTeacherId('__default__');
    setTopicTitle('');
    setNotes('');
    setConflictError(null);
  }, [targetClass, classrooms]);

  const makeupMutation = useMutation({
    mutationFn: async () => {
      if (!targetClass) return;
      await api.post(`/classes/${targetClass.id}/sessions/makeup`, {
        classroomId: classroomId || classrooms[0]?.id,
        startsAt: new Date(startsAt).toISOString(),
        endsAt: new Date(endsAt).toISOString(),
        substituteTeacherId: substituteTeacherId === '__default__' ? null : substituteTeacherId,
        originalSessionId: null,
        topicTitle: topicTitle.trim() || null,
        notes: notes.trim() || null,
      });
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('lms.ops.makeupCreated') });
      void queryClient.invalidateQueries({ queryKey: ['sessions'] });
      if (targetClass) {
        void queryClient.invalidateQueries({ queryKey: ['class-session-progress', targetClass.id] });
      }
      onClose();
    },
    onError: (err) => setConflictError(extractErrorMessage(err)),
  });

  return (
    <Dialog
      open={Boolean(targetClass)}
      onOpenChange={(open) => !open && onClose()}
      title={t('lms.ops.createMakeupTitle', { name: targetClass?.name ?? '' })}
      size="md"
    >
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault();
          makeupMutation.mutate();
        }}
        className="space-y-3"
      >
        <Select
          label={t('lms.classroomLabel')}
          value={classroomId || classrooms[0]?.id || ''}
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
        <Select
          label={t('lms.ops.substituteOptional')}
          value={substituteTeacherId}
          onValueChange={setSubstituteTeacherId}
          options={[
            { value: '__default__', label: t('lms.ops.usePrimaryTeacher') },
            ...teachers.map((tr) => ({ value: tr.id, label: tr.fullName })),
          ]}
        />
        <Input label={t('lms.topicTitle')} value={topicTitle} onChange={(e) => setTopicTitle(e.target.value)} />
        <Input label={t('lms.ops.notesOptional')} value={notes} onChange={(e) => setNotes(e.target.value)} />

        {conflictError && (
          <div role="alert" className="flex items-start gap-2 rounded-control border border-warning/40 bg-warning-bg px-3.5 py-2.5 text-ds-sm text-warning">
            <AlertTriangle className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
            <div>
              <div className="font-semibold">{t('lms.conflictTitle')}</div>
              <div className="text-ds-xs mt-0.5">{conflictError}</div>
            </div>
          </div>
        )}

        <div className="flex justify-end gap-2 pt-2">
          <Button variant="secondary" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button type="submit" loading={makeupMutation.isPending}>
            {t('lms.ops.createMakeup')}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}
