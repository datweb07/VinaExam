import { useQuery } from '@tanstack/react-query';
import { Users } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Badge, Card } from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api } from '../../lib/api';
import type { StudentAssignmentItemDto, StudentStudyGroupDto } from '../../lib/types';

/** Groups the teacher put the student in, with teammates and group work. Shows nothing when there are none. */
export function StudyGroups() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const groups = useQuery({
    queryKey: ['student-study-groups'],
    queryFn: async () => (await api.get<StudentStudyGroupDto[]>('/students/me/study-groups')).data,
  });
  const work = useQuery({
    queryKey: ['student-group-work'],
    queryFn: async () => (await api.get<StudentAssignmentItemDto[]>('/students/me/assignments')).data,
    enabled: Boolean(groups.data?.length),
  });
  if (!groups.data?.length) return null;
  return (
    <section className="space-y-3">
      <h2 className="text-ds-lg font-semibold text-fg">{t('studyGroups.title')}</h2>
      <div className="grid gap-4 md:grid-cols-2">
        {groups.data.map((g) => {
          const items = (work.data ?? []).filter((a) => a.isGroupAssignment && a.studyGroupId === g.studyGroupId);
          return (
            <Card key={g.studyGroupId} className="space-y-3">
              <div>
                <h3 className="flex items-center gap-2 text-ds-base font-semibold text-fg">
                  <Users className="h-4 w-4 text-fg-secondary" aria-hidden="true" />{g.groupName}
                </h3>
                <Link to={to(`/classes/${g.classGroupId}`)} className="text-ds-sm text-accent hover:underline">{g.className}</Link>
                {g.description && <p className="mt-1 text-ds-sm text-fg-secondary">{g.description}</p>}
              </div>
              <ul className="space-y-1 text-ds-sm text-fg">
                {g.members.map((m, i) => (
                  <li key={i} className="flex items-center gap-2">
                    {m.fullName}
                    {m.isMe && <span className="text-ds-xs text-fg-secondary">({t('studyGroups.me')})</span>}
                    {m.isLeader && <Badge tone="accent">{t('studyGroups.leader')}</Badge>}
                  </li>
                ))}
              </ul>
              {items.length > 0 && (
                <div className="border-t border-border-subtle pt-3">
                  <p className="text-ds-xs font-medium text-fg-secondary">{t('studyGroups.work')}</p>
                  <ul className="mt-1 space-y-1">
                    {items.map((a) => (
                      <li key={a.assignmentId}>
                        <Link to={to(`/student/assignments?assignmentId=${a.assignmentId}`)} className="text-ds-sm text-accent hover:underline">{a.title}</Link>
                      </li>
                    ))}
                  </ul>
                </div>
              )}
            </Card>
          );
        })}
      </div>
    </section>
  );
}
