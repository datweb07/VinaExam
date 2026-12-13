import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Plus } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, CardHeader, Dialog, Input, useToast } from '../../../components/ui';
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
  const [roomDialogOpen, setRoomDialogOpen] = useState(false);

  const [coCode, setCoCode] = useState('');
  const [coName, setCoName] = useState('');
  const [coFee, setCoFee] = useState(3000000);
  const [coSessions, setCoSessions] = useState(24);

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
        description: null,
      });
    },
    onSuccess: () => {
      setCourseDialogOpen(false);
      setCoCode('');
      setCoName('');
      toast({ tone: 'success', title: t('lms.courseCreated') });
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
                onClick={() => setCourseDialogOpen(true)}
              >
                {t('lms.createCourse')}
              </Button>
            }
          />
          <div className="mt-4 divide-y divide-border-subtle">
            {courses.map((co) => (
              <div key={co.id} className="flex items-center justify-between gap-3 py-3 first:pt-0 last:pb-0">
                <div>
                  <div className="text-ds-sm font-medium text-fg">{co.name}</div>
                  <div className="text-ds-xs text-fg-secondary font-mono">
                    {co.code} · {co.totalSessions} {t('lms.ops.sessionsUnit')}
                  </div>
                </div>
                <span className="text-ds-sm font-semibold tabular-nums text-fg">
                  {co.tuitionFee.toLocaleString(intlLocale)} ₫
                </span>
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
                onClick={() => setRoomDialogOpen(true)}
              >
                {t('lms.createClassroom')}
              </Button>
            }
          />
          <div className="mt-4 divide-y divide-border-subtle">
            {classrooms.map((rm) => (
              <div key={rm.id} className="flex items-center justify-between gap-3 py-3 first:pt-0 last:pb-0">
                <div>
                  <div className="text-ds-sm font-medium text-fg">{rm.name}</div>
                  <div className="text-ds-xs text-fg-secondary">
                    {rm.code}
                    {rm.location ? ` · ${rm.location}` : ''}
                  </div>
                </div>
                <Badge tone="neutral">{rm.capacity}</Badge>
              </div>
            ))}
          </div>
        </Card>
      </div>

      {/* Create Course Dialog */}
      <Dialog open={courseDialogOpen} onOpenChange={setCourseDialogOpen} title={t('lms.createCourse')} size="sm">
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            createCourseMutation.mutate();
          }}
          className="space-y-3"
        >
          <Input label={t('lms.code')} required value={coCode} onChange={(e) => setCoCode(e.target.value)} />
          <Input label={t('lms.name')} required value={coName} onChange={(e) => setCoName(e.target.value)} />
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
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setCourseDialogOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createCourseMutation.isPending}>
              {t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Create Classroom Dialog */}
      <Dialog open={roomDialogOpen} onOpenChange={setRoomDialogOpen} title={t('lms.createClassroom')} size="sm">
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            createRoomMutation.mutate();
          }}
          className="space-y-3"
        >
          <Input label={t('lms.code')} required value={rmCode} onChange={(e) => setRmCode(e.target.value)} />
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
            <Button variant="secondary" onClick={() => setRoomDialogOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createRoomMutation.isPending}>
              {t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>
    </>
  );
}
