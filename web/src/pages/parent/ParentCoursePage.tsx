import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { useParams } from 'react-router-dom';
import { useParentChild } from '../../components/parent/ParentChildContext';
import { Breadcrumb } from '../../components/ui';
import { CourseContentTab } from '../../features/course/CourseContentTab';
import type { CourseCard } from '../../features/course/types';
import { useLocale } from '../../i18n/useLocale';
import { api } from '../../lib/api';

/** The child's course page, read only. */
export function ParentCoursePage() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const { studentId = '', classId = '' } = useParams();
  const { children } = useParentChild();
  const courses = useQuery({
    queryKey: ['my-courses', studentId],
    queryFn: async () => (await api.get<CourseCard[]>('/my-courses', { params: { studentId } })).data,
    enabled: Boolean(studentId),
  });
  const course = courses.data?.find((c) => c.classGroupId === classId);
  const child = children.find((c) => c.studentId === studentId);
  return (
    <div className="space-y-6">
      <div>
        <Breadcrumb items={[{ label: t('nav.parent.learning'), to: to('/parent/learning?tab=courses') }, { label: course?.classCode ?? t('course.tab') }]} />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">{course?.className ?? t('course.tab')}</h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">{[child?.studentName, course?.teacherName].filter(Boolean).join(' · ')}</p>
      </div>
      <CourseContentTab classId={classId} role="parent" studentId={studentId} />
    </div>
  );
}
