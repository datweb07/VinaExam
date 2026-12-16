import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ShieldCheck, Users } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Badge, Card, CardHeader, EmptyState, Switch, useToast } from '../ui';
import { api, extractErrorMessage } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import type { StudentParentConsentDto } from '../../lib/types';

export function ParentConsentSettingsCard() {
  const { user } = useAuth();
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const isStudent = user?.role === 'Student';

  const consentsQuery = useQuery({
    queryKey: ['student-parent-consents'],
    queryFn: async () => (await api.get<StudentParentConsentDto[]>('/students/me/parent-consents')).data,
    enabled: isStudent,
  });

  const updateMutation = useMutation({
    mutationFn: async (payload: {
      linkId: string;
      shareGradesConsent: boolean;
      shareAttendanceConsent: boolean;
      shareScheduleConsent: boolean;
    }) =>
      (
        await api.put<StudentParentConsentDto>(`/students/me/parent-consents/${payload.linkId}`, {
          shareGradesConsent: payload.shareGradesConsent,
          shareAttendanceConsent: payload.shareAttendanceConsent,
          shareScheduleConsent: payload.shareScheduleConsent,
        })
      ).data,
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['student-parent-consents'] });
      toast({ tone: 'success', title: t('studentPhase9.parentConsentSaved') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  if (!isStudent) return null;

  const links = consentsQuery.data ?? [];

  return (
    <Card>
      <CardHeader
        title={t('studentPhase9.parentConsentTitle')}
        description={t('studentPhase9.parentConsentDesc')}
      />
      {consentsQuery.isLoading ? (
        <p className="text-ds-sm text-fg-secondary">{t('common.loading')}</p>
      ) : links.length === 0 ? (
        <EmptyState
          icon={<Users className="h-6 w-6" />}
          title={t('studentPhase9.noLinkedParentsTitle')}
          description={t('studentPhase9.noLinkedParentsDesc')}
        />
      ) : (
        <div className="space-y-4">
          {links.map((link) => (
            <div
              key={link.linkId}
              className="rounded-ds-md border border-border-subtle bg-surface-subtle p-4 space-y-3"
            >
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div className="flex items-center gap-2">
                  <ShieldCheck className="h-4 w-4 text-accent-fg" aria-hidden="true" />
                  <span className="font-semibold text-ds-sm text-fg-primary">{link.parentFullName}</span>
                </div>
                <Badge tone="neutral">{link.relationship}</Badge>
              </div>
              <div className="grid grid-cols-1 gap-2 sm:grid-cols-3">
                <Switch
                  label={t('studentPhase9.consentGrades')}
                  checked={link.shareGradesConsent}
                  disabled={updateMutation.isPending}
                  onCheckedChange={(checked) =>
                    updateMutation.mutate({
                      linkId: link.linkId,
                      shareGradesConsent: checked,
                      shareAttendanceConsent: link.shareAttendanceConsent,
                      shareScheduleConsent: link.shareScheduleConsent,
                    })
                  }
                />
                <Switch
                  label={t('studentPhase9.consentAttendance')}
                  checked={link.shareAttendanceConsent}
                  disabled={updateMutation.isPending}
                  onCheckedChange={(checked) =>
                    updateMutation.mutate({
                      linkId: link.linkId,
                      shareGradesConsent: link.shareGradesConsent,
                      shareAttendanceConsent: checked,
                      shareScheduleConsent: link.shareScheduleConsent,
                    })
                  }
                />
                <Switch
                  label={t('studentPhase9.consentSchedule')}
                  checked={link.shareScheduleConsent}
                  disabled={updateMutation.isPending}
                  onCheckedChange={(checked) =>
                    updateMutation.mutate({
                      linkId: link.linkId,
                      shareGradesConsent: link.shareGradesConsent,
                      shareAttendanceConsent: link.shareAttendanceConsent,
                      shareScheduleConsent: checked,
                    })
                  }
                />
              </div>
            </div>
          ))}
        </div>
      )}
    </Card>
  );
}
