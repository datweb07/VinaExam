import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Edit3, Plus, Trash2 } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  ConfirmDialog,
  Dialog,
  Input,
  Textarea,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type { ClassroomDto, CourseDto } from '../../../lib/types';

interface CoursesRoomsTabProps {
  courses: CourseDto[];
  classrooms: ClassroomDto[];
}

export function CoursesRoomsTab({ courses, classrooms }: CoursesRoomsTabProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [courseDialogOpen, setCourseDialogOpen] = useState(false);
  const [editCourse, setEditCourse] = useState<CourseDto | null>(null);
  const [deleteCourse, setDeleteCourse] = useState<CourseDto | null>(null);

  const [roomDialogOpen, setRoomDialogOpen] = useState(false);
  const [editRoom, setEditRoom] = useState<ClassroomDto | null>(null);
  const [deleteRoom, setDeleteRoom] = useState<ClassroomDto | null>(null);

  const [coCode, setCoCode] = useState('');
  const [coName, setCoName] = useState('');
  const [coFee, setCoFee] = useState(3000000);
  const [coSessions, setCoSessions] = useState(24);
  const [coDesc, setCoDesc] = useState('');

  const [rmCode, setRmCode] = useState('');
  const [rmName, setRmName] = useState('');
  const [rmCap, setRmCap] = useState(30);
  const [rmLocation, setRmLocation] = useState('');

  const createCourseMutation = useMutation({
    mutationFn: async () => {
      await api.post('/courses', {
        code: coCode.trim(),
        name: coName.trim(),
        tuitionFee: coFee,
        totalSessions: coSessions,
        description: coDesc.trim() || null,
      });
    },
    onSuccess: () => {
      setCourseDialogOpen(false);
      setCoCode('');
      setCoName('');
      setCoDesc('');
      toast({ tone: 'success', title: t('lms.courseCreated') });
      void queryClient.invalidateQueries({ queryKey: ['courses'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const updateCourseMutation = useMutation({
    mutationFn: async () => {
      if (!editCourse) return;
      await api.put(`/courses/${editCourse.id}`, {
        name: coName.trim(),
        tuitionFee: coFee,
        totalSessions: coSessions,
        description: coDesc.trim() || null,
      });
    },
    onSuccess: () => {
      setEditCourse(null);
      toast({ tone: 'success', title: t('catalog.courseUpdated') });
      void queryClient.invalidateQueries({ queryKey: ['courses'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteCourseMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/courses/${id}`);
    },
    onSuccess: () => {
      setDeleteCourse(null);
      toast({ tone: 'info', title: t('catalog.courseDeleted') });
      void queryClient.invalidateQueries({ queryKey: ['courses'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const createRoomMutation = useMutation({
    mutationFn: async () => {
      await api.post('/classrooms', {
        code: rmCode.trim(),
        name: rmName.trim(),
        capacity: rmCap,
        location: rmLocation.trim() || null,
      });
    },
    onSuccess: () => {
      setRoomDialogOpen(false);
      setRmCode('');
      setRmName('');
      setRmLocation('');
      toast({ tone: 'success', title: t('lms.classroomCreated') });
      void queryClient.invalidateQueries({ queryKey: ['classrooms'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const updateRoomMutation = useMutation({
    mutationFn: async () => {
      if (!editRoom) return;
      await api.put(`/classrooms/${editRoom.id}`, {
        name: rmName.trim(),
        capacity: rmCap,
        location: rmLocation.trim() || null,
      });
    },
    onSuccess: () => {
      setEditRoom(null);
      toast({ tone: 'success', title: t('catalog.roomUpdated') });
      void queryClient.invalidateQueries({ queryKey: ['classrooms'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteRoomMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/classrooms/${id}`);
    },
    onSuccess: () => {
      setDeleteRoom(null);
      toast({ tone: 'info', title: t('catalog.roomDeleted') });
      void queryClient.invalidateQueries({ queryKey: ['classrooms'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <>
      <div className="grid gap-6 lg:grid-cols-2">
        <Card>
          <CardHeader
            title={`${t('lms.courseLabel')} (${courses.length})`}
            action={
              <Button
                variant="secondary"
                size="sm"
                leftIcon={<Plus className="h-3.5 w-3.5" />}
                onClick={() => {
                  setCoCode('');
                  setCoName('');
                  setCoFee(3000000);
                  setCoSessions(24);
                  setCoDesc('');
                  setCourseDialogOpen(true);
                }}
              >
                {t('lms.createCourse')}
              </Button>
            }
          />
          <div className="mt-4 divide-y divide-border-subtle">
            {courses.map((co) => (
              <div key={co.id} className="flex items-center justify-between gap-3 py-3 first:pt-0 last:pb-0">
                <div className="min-w-0">
                  <div className="text-ds-sm font-medium text-fg truncate">{co.name}</div>
                  <div className="text-ds-xs text-fg-secondary font-mono">
                    {co.code} · {co.totalSessions} {t('lms.ops.sessionsUnit')} · {co.tuitionFee.toLocaleString(intlLocale)} ₫
                  </div>
                </div>
                <div className="flex items-center gap-1 shrink-0">
                  <Button
                    size="sm"
                    variant="text"
                    leftIcon={<Edit3 className="h-3.5 w-3.5" />}
                    onClick={() => {
                      setEditCourse(co);
                      setCoName(co.name);
                      setCoFee(co.tuitionFee);
                      setCoSessions(co.totalSessions);
                      setCoDesc(co.description ?? '');
                    }}
                  >
                    {t('common.edit')}
                  </Button>
                  <Button
                    size="sm"
                    variant="text"
                    className="text-danger hover:bg-danger-bg"
                    leftIcon={<Trash2 className="h-3.5 w-3.5" />}
                    onClick={() => setDeleteCourse(co)}
                  >
                    {t('common.delete')}
                  </Button>
                </div>
              </div>
            ))}
          </div>
        </Card>

        <Card>
          <CardHeader
            title={`${t('lms.classroomLabel')} (${classrooms.length})`}
            action={
              <Button
                variant="secondary"
                size="sm"
                leftIcon={<Plus className="h-3.5 w-3.5" />}
                onClick={() => {
                  setRmCode('');
                  setRmName('');
                  setRmCap(30);
                  setRmLocation('');
                  setRoomDialogOpen(true);
                }}
              >
                {t('lms.createClassroom')}
              </Button>
            }
          />
          <div className="mt-4 divide-y divide-border-subtle">
            {classrooms.map((rm) => (
              <div key={rm.id} className="flex items-center justify-between gap-3 py-3 first:pt-0 last:pb-0">
                <div className="min-w-0">
                  <div className="flex items-center gap-2">
                    <span className="text-ds-sm font-medium text-fg truncate">{rm.name}</span>
                    <Badge tone="neutral">{rm.capacity}</Badge>
                  </div>
                  <div className="text-ds-xs text-fg-secondary">
                    {rm.code}
                    {rm.location ? ` · ${rm.location}` : ''}
                  </div>
                </div>
                <div className="flex items-center gap-1 shrink-0">
                  <Button
                    size="sm"
                    variant="text"
                    leftIcon={<Edit3 className="h-3.5 w-3.5" />}
                    onClick={() => {
                      setEditRoom(rm);
                      setRmName(rm.name);
                      setRmCap(rm.capacity);
                      setRmLocation(rm.location ?? '');
                    }}
                  >
                    {t('common.edit')}
                  </Button>
                  <Button
                    size="sm"
                    variant="text"
                    className="text-danger hover:bg-danger-bg"
                    leftIcon={<Trash2 className="h-3.5 w-3.5" />}
                    onClick={() => setDeleteRoom(rm)}
                  >
                    {t('common.delete')}
                  </Button>
                </div>
              </div>
            ))}
          </div>
        </Card>
      </div>

      {/* Create / Edit Course Dialog */}
      <Dialog
        open={courseDialogOpen || Boolean(editCourse)}
        onOpenChange={(open) => {
          if (!open) {
            setCourseDialogOpen(false);
            setEditCourse(null);
          }
        }}
        title={editCourse ? t('catalog.editCourse') : t('lms.createCourse')}
        size="sm"
      >
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            if (editCourse) updateCourseMutation.mutate();
            else createCourseMutation.mutate();
          }}
          className="space-y-3"
        >
          {!editCourse && (
            <Input label={t('lms.code')} required value={coCode} onChange={(e) => setCoCode(e.target.value)} />
          )}
          <Input label={t('lms.name')} required value={coName} onChange={(e) => setCoName(e.target.value)} />
          <div className="grid grid-cols-2 gap-3">
            <Input
              label={t('lms.tuitionFee')}
              type="number"
              min={0}
              step={50000}
              value={coFee}
              onChange={(e) => setCoFee(Number(e.target.value))}
            />
            <Input
              label={t('lms.totalSessions')}
              type="number"
              min={1}
              value={coSessions}
              onChange={(e) => setCoSessions(Number(e.target.value))}
            />
          </div>
          <Textarea label={t('billing.description')} rows={2} value={coDesc} onChange={(e) => setCoDesc(e.target.value)} />
          <div className="flex justify-end gap-2 pt-2">
            <Button
              variant="secondary"
              onClick={() => {
                setCourseDialogOpen(false);
                setEditCourse(null);
              }}
            >
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createCourseMutation.isPending || updateCourseMutation.isPending}>
              {editCourse ? t('common.save') : t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Create / Edit Classroom Dialog */}
      <Dialog
        open={roomDialogOpen || Boolean(editRoom)}
        onOpenChange={(open) => {
          if (!open) {
            setRoomDialogOpen(false);
            setEditRoom(null);
          }
        }}
        title={editRoom ? t('catalog.editRoom') : t('lms.createClassroom')}
        size="sm"
      >
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            if (editRoom) updateRoomMutation.mutate();
            else createRoomMutation.mutate();
          }}
          className="space-y-3"
        >
          {!editRoom && (
            <Input label={t('lms.code')} required value={rmCode} onChange={(e) => setRmCode(e.target.value)} />
          )}
          <Input label={t('lms.name')} required value={rmName} onChange={(e) => setRmName(e.target.value)} />
          <Input
            label={t('lms.capacity')}
            type="number"
            min={1}
            value={rmCap}
            onChange={(e) => setRmCap(Number(e.target.value))}
          />
          <Input label={t('lms.location')} value={rmLocation} onChange={(e) => setRmLocation(e.target.value)} />
          <div className="flex justify-end gap-2 pt-2">
            <Button
              variant="secondary"
              onClick={() => {
                setRoomDialogOpen(false);
                setEditRoom(null);
              }}
            >
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createRoomMutation.isPending || updateRoomMutation.isPending}>
              {editRoom ? t('common.save') : t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>

      <ConfirmDialog
        open={Boolean(deleteCourse)}
        onOpenChange={(open) => !open && setDeleteCourse(null)}
        title={t('catalog.deleteCourseTitle')}
        description={t('catalog.deleteCourseDesc', { name: deleteCourse?.name ?? '' })}
        confirmLabel={t('common.delete')}
        cancelLabel={t('common.cancel')}
        destructive
        loading={deleteCourseMutation.isPending}
        onConfirm={() => {
          if (deleteCourse) deleteCourseMutation.mutate(deleteCourse.id);
        }}
      />

      <ConfirmDialog
        open={Boolean(deleteRoom)}
        onOpenChange={(open) => !open && setDeleteRoom(null)}
        title={t('catalog.deleteRoomTitle')}
        description={t('catalog.deleteRoomDesc', { name: deleteRoom?.name ?? '' })}
        confirmLabel={t('common.delete')}
        cancelLabel={t('common.cancel')}
        destructive
        loading={deleteRoomMutation.isPending}
        onConfirm={() => {
          if (deleteRoom) deleteRoomMutation.mutate(deleteRoom.id);
        }}
      />
    </>
  );
}
