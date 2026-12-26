import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Mail, Megaphone, RefreshCw, Send } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Checkbox,
  EmptyState,
  Input,
  Select,
  Tabs,
  Textarea,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type { ClassGroupDto, UserRole } from '../../../lib/types';

interface OutboxEmailItem {
  id: string;
  toEmail: string;
  subject: string;
  status: 'Sent' | 'Pending' | 'Failed';
  attempts: number;
  occurredAt: string;
  processedAt?: string | null;
  lastError?: string | null;
}

export function AdminAnnouncementsPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [audience, setAudience] = useState<'All' | 'ByRole' | 'ByClass' | 'OverdueDebtors'>('All');
  const [targetRole, setTargetRole] = useState<UserRole>('Student');
  const [classGroupId, setClassGroupId] = useState('');
  const [title, setTitle] = useState('');
  const [body, setBody] = useState('');
  const [sendEmail, setSendEmail] = useState(false);

  const [emailStatusFilter, setEmailStatusFilter] = useState('__all__');

  const classesQuery = useQuery({
    queryKey: ['broadcast-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const emailsQuery = useQuery({
    queryKey: ['admin-email-outbox', emailStatusFilter],
    queryFn: async () => {
      const qs = emailStatusFilter === '__all__' ? '' : `?status=${emailStatusFilter}`;
      return (await api.get<OutboxEmailItem[]>(`/admin/emails/outbox${qs}`)).data;
    },
  });

  const broadcastMutation = useMutation({
    mutationFn: async () =>
      (
        await api.post<{ recipientCount: number }>('/admin/announcements/broadcast', {
          audience,
          targetRole: audience === 'ByRole' ? targetRole : null,
          classGroupId: audience === 'ByClass' ? classGroupId || classesQuery.data?.[0]?.id : null,
          title: title.trim(),
          body: body.trim(),
          sendEmail,
        })
      ).data,
    onSuccess: (res) => {
      setTitle('');
      setBody('');
      toast({ tone: 'success', title: t('comms.broadcastSent', { count: res.recipientCount }) });
      void queryClient.invalidateQueries({ queryKey: ['admin-email-outbox'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const retryEmailMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/admin/emails/outbox/${id}/retry`);
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('comms.emailRetried') });
      void queryClient.invalidateQueries({ queryKey: ['admin-email-outbox'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <div className="space-y-6">
      <div>
        <Breadcrumb
          items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('nav.admin.announcements') }]}
        />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('nav.admin.announcements')}</h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">{t('comms.subtitle')}</p>
      </div>

      <Tabs
        items={[
          {
            value: 'broadcast',
            label: t('comms.broadcastTab'),
            icon: <Megaphone className="h-4 w-4" />,
            content: (
              <Card className="max-w-2xl">
                <CardHeader title={t('comms.composeTitle')} description={t('comms.templateVarHint')} />
                <form
                  onSubmit={(e: FormEvent) => {
                    e.preventDefault();
                    if (title.trim() && body.trim()) broadcastMutation.mutate();
                  }}
                  className="mt-4 space-y-4"
                >
                  <Select
                    label={t('comms.audienceLabel')}
                    value={audience}
                    onValueChange={(v) => setAudience(v as typeof audience)}
                    options={[
                      { value: 'All', label: t('comms.audienceAll') },
                      { value: 'ByRole', label: t('comms.audienceByRole') },
                      { value: 'ByClass', label: t('comms.audienceByClass') },
                      { value: 'OverdueDebtors', label: t('comms.audienceOverdue') },
                    ]}
                  />

                  {audience === 'ByRole' && (
                    <Select
                      label={t('users.role')}
                      value={targetRole}
                      onValueChange={(v) => setTargetRole(v as UserRole)}
                      options={[
                        { value: 'Student', label: t('roles.Student') },
                        { value: 'Teacher', label: t('roles.Teacher') },
                        { value: 'Parent', label: t('roles.Parent') },
                        { value: 'Admin', label: t('roles.Admin') },
                      ]}
                    />
                  )}

                  {audience === 'ByClass' && (
                    <Select
                      label={t('lms.classLabel')}
                      value={classGroupId || classesQuery.data?.[0]?.id || ''}
                      onValueChange={setClassGroupId}
                      options={(classesQuery.data ?? []).map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
                    />
                  )}

                  <Input label={t('comms.titleLabel')} required value={title} onChange={(e) => setTitle(e.target.value)} />
                  <Textarea
                    label={t('comms.bodyLabel')}
                    required
                    rows={4}
                    placeholder={t('comms.bodyPlaceholder')}
                    value={body}
                    onChange={(e) => setBody(e.target.value)}
                  />
                  <Checkbox
                    checked={sendEmail}
                    onCheckedChange={(v) => setSendEmail(Boolean(v))}
                    label={t('comms.alsoSendEmail')}
                  />
                  <Button
                    type="submit"
                    variant="accent"
                    leftIcon={<Send className="h-4 w-4" />}
                    loading={broadcastMutation.isPending}
                    disabled={!title.trim() || !body.trim()}
                  >
                    {t('comms.sendBroadcastBtn')}
                  </Button>
                </form>
              </Card>
            ),
          },
          {
            value: 'emails',
            label: `${t('comms.emailLogsTab')} (${emailsQuery.data?.length ?? 0})`,
            icon: <Mail className="h-4 w-4" />,
            content: (
              <div className="space-y-4">
                <div className="flex items-center justify-between gap-3">
                  <div className="w-48">
                    <Select
                      value={emailStatusFilter}
                      onValueChange={setEmailStatusFilter}
                      options={[
                        { value: '__all__', label: t('common.all') },
                        { value: 'Failed', label: 'Failed' },
                        { value: 'Pending', label: 'Pending' },
                        { value: 'Sent', label: 'Sent' },
                      ]}
                    />
                  </div>
                  <Button size="sm" variant="secondary" leftIcon={<RefreshCw className="h-3.5 w-3.5" />} onClick={() => void emailsQuery.refetch()}>
                    {t('common.refresh')}
                  </Button>
                </div>

                {emailsQuery.isLoading ? (
                  <CardSkeleton rows={4} />
                ) : (emailsQuery.data?.length ?? 0) === 0 ? (
                  <Card>
                    <EmptyState icon={<Mail className="h-5 w-5" />} title={t('common.noData')} />
                  </Card>
                ) : (
                  <Card padding="none" className="overflow-x-auto">
                    <table className="w-full text-left text-ds-sm">
                      <thead className="border-b border-border bg-surface text-ds-xs font-semibold uppercase text-fg-secondary">
                        <tr>
                          <th className="px-4 py-3">{t('auth.email')}</th>
                          <th className="px-4 py-3">{t('comms.titleLabel')}</th>
                          <th className="px-4 py-3">{t('common.status')}</th>
                          <th className="px-4 py-3">{t('finance.occurredAt')}</th>
                          <th className="px-4 py-3 text-right">{t('common.actions')}</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-border-subtle">
                        {emailsQuery.data!.map((m) => (
                          <tr key={m.id}>
                            <td className="px-4 py-2.5 font-mono text-ds-xs text-fg">{m.toEmail}</td>
                            <td className="px-4 py-2.5">
                              <div className="text-fg truncate max-w-xs">{m.subject}</div>
                              {m.lastError && <div className="text-[11px] text-danger truncate max-w-xs">{m.lastError}</div>}
                            </td>
                            <td className="px-4 py-2.5">
                              <Badge tone={m.status === 'Sent' ? 'success' : m.status === 'Failed' ? 'danger' : 'warning'}>
                                {t(`status.${m.status}`, { defaultValue: m.status })} ({m.attempts})
                              </Badge>
                            </td>
                            <td className="px-4 py-2.5 text-ds-xs font-mono text-fg-secondary whitespace-nowrap">
                              {new Date(m.occurredAt).toLocaleString(intlLocale)}
                            </td>
                            <td className="px-4 py-2.5 text-right">
                              {m.status === 'Failed' && (
                                <Button
                                  size="sm"
                                  variant="secondary"
                                  loading={retryEmailMutation.isPending}
                                  onClick={() => retryEmailMutation.mutate(m.id)}
                                >
                                  {t('common.retry')}
                                </Button>
                              )}
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </Card>
                )}
              </div>
            ),
          },
        ]}
      />
    </div>
  );
}
