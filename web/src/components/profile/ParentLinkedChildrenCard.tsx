import { useQuery } from '@tanstack/react-query';
import { ArrowRight, ShieldAlert, ShieldCheck, Users } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { useLocale } from '../../i18n/useLocale';
import { api } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import type { ChildOverviewDto } from '../../lib/types';
import { Badge, Card, CardHeader, CardSkeleton } from '../ui';

export function ParentLinkedChildrenCard() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const { user } = useAuth();
  const isParent = user?.role === 'Parent';

  const childrenQuery = useQuery({
    queryKey: ['parent', user?.id, 'children'],
    queryFn: async () => (await api.get<ChildOverviewDto[]>('/parents/me/children')).data,
    enabled: isParent && !!user?.id,
  });

  if (!isParent) return null;

  const list = childrenQuery.data ?? [];

  return (
    <Card className="space-y-4">
      <CardHeader
        title={t('parent.profile.linkedChildrenTitle')}
        description={t('parent.profile.linkedChildrenDesc')}
        action={
          <Link
            to={to('/parent/children')}
            className="inline-flex items-center gap-1 text-xs font-medium text-accent hover:underline"
          >
            {t('parent.dashboard.manageChildren')}
            <ArrowRight className="h-3.5 w-3.5" />
          </Link>
        }
      />

      {childrenQuery.isLoading ? (
        <CardSkeleton />
      ) : list.length === 0 ? (
        <div className="flex items-center gap-2 text-sm text-fg-muted">
          <Users className="h-4 w-4" />
          <span>{t('parent.children.emptyTitle')}</span>
        </div>
      ) : (
        <div className="divide-y divide-border-subtle">
          {list.map((child) => (
            <div key={child.studentId} className="py-3 space-y-2">
              <div className="flex items-center justify-between gap-2">
                <div>
                  <div className="font-medium text-sm text-fg">{child.studentName}</div>
                  <div className="text-xs text-fg-secondary">{child.studentEmail}</div>
                </div>
                <Badge tone="neutral">{child.relationship}</Badge>
              </div>
              <div className="flex flex-wrap gap-2 text-xs">
                {[
                  { label: t('parent.consent.gradesLabel'), ok: child.shareGradesConsent !== false },
                  { label: t('parent.consent.attendanceLabel'), ok: child.shareAttendanceConsent !== false },
                  { label: t('parent.consent.scheduleLabel'), ok: child.shareScheduleConsent !== false },
                ].map((perm) => (
                  <span
                    key={perm.label}
                    className={`inline-flex items-center gap-1 rounded-full px-2.5 py-0.5 ${
                      perm.ok ? 'bg-success/10 text-success' : 'bg-warning/15 text-warning'
                    }`}
                  >
                    {perm.ok ? <ShieldCheck className="h-3 w-3" /> : <ShieldAlert className="h-3 w-3" />}
                    {perm.label}: {perm.ok ? t('parent.consent.shared') : t('parent.consent.notShared')}
                  </span>
                ))}
              </div>
            </div>
          ))}
        </div>
      )}
    </Card>
  );
}
