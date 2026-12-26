import { useQuery } from '@tanstack/react-query';
import { BookOpen, CheckCircle2, ClipboardCheck, GraduationCap, MessageSquare, Receipt } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import {
  Avatar,
  Badge,
  Card,
  CardSkeleton,
  Drawer,
  EmptyState,
  ErrorState,
  Tabs,
  type BadgeTone,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type { InvoiceSummaryDto, PagedResult, StudentProfileSummaryDto } from '../../../lib/types';

function enrollmentTone(status: string): BadgeTone {
  switch (status) {
    case 'Active':
      return 'success';
    case 'OnHold':
    case 'Waitlisted':
      return 'warning';
    case 'Dropped':
      return 'danger';
    default:
      return 'info';
  }
}

interface StudentProfileDrawerProps {
  studentId: string | null;
  onClose: () => void;
  hideInvoices?: boolean;
}

export function StudentProfileDrawer({
  studentId,
  onClose,
  hideInvoices = false,
}: StudentProfileDrawerProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const profileQuery = useQuery({
    queryKey: ['student-profile-360', studentId],
    queryFn: async () => (await api.get<StudentProfileSummaryDto>(`/students/${studentId}/profile`)).data,
    enabled: Boolean(studentId),
  });

  const invoicesQuery = useQuery({
    queryKey: ['student-profile-invoices', studentId],
    queryFn: async () =>
      (await api.get<PagedResult<InvoiceSummaryDto>>(`/invoices?studentId=${studentId}&page=1&pageSize=15`)).data,
    enabled: Boolean(studentId) && !hideInvoices,
  });

  const profile = profileQuery.data;
  const invoices = invoicesQuery.data?.items ?? [];

  return (
    <Drawer
      open={Boolean(studentId)}
      onOpenChange={(open) => !open && onClose()}
      title={t('lms.enrollment.profile360Title')}
      side="right"
      className="sm:max-w-xl"
    >
      {profileQuery.isLoading ? (
        <CardSkeleton rows={4} />
      ) : profileQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(profileQuery.error)}
          onRetry={() => void profileQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : profile ? (
        <div className="space-y-5">
          {/* Student Header Summary */}
          <div className="flex items-center gap-3 rounded-control border border-border bg-surface/50 p-3.5">
            <Avatar name={profile.fullName} size="md" />
            <div className="min-w-0 flex-1">
              <div className="text-ds-base font-semibold text-fg truncate">{profile.fullName}</div>
              <div className="text-ds-xs text-fg-secondary truncate">{profile.email}</div>
            </div>
            <div className="text-right shrink-0">
              <div className="text-ds-lg font-bold tabular-nums text-fg">{profile.attendanceRatePercent}%</div>
              <div className="text-[11px] text-fg-secondary">
                {t('lms.enrollment.attendanceSummary', {
                  attended: profile.totalSessionsAttended,
                  total: profile.totalSessionsRecorded,
                })}
              </div>
            </div>
          </div>

          <Tabs
            items={[
              {
                value: 'classes',
                label: `${t('lms.tabs.classes')} (${profile.enrollments.length})`,
                icon: <GraduationCap className="h-4 w-4" />,
                content:
                  profile.enrollments.length === 0 ? (
                    <EmptyState icon={<BookOpen className="h-5 w-5" />} title={t('common.noData')} />
                  ) : (
                    <div className="space-y-2.5">
                      {profile.enrollments.map((en) => (
                        <Card key={en.enrollmentId} padding="sm" className="space-y-1">
                          <div className="flex items-center justify-between gap-2">
                            <div className="min-w-0">
                              <span className="font-mono text-ds-xs text-fg-secondary">{en.classCode}</span>
                              <div className="text-ds-sm font-semibold text-fg truncate">{en.className}</div>
                            </div>
                            <Badge tone={enrollmentTone(en.status)}>
                              {t(`lms.enrollment.status.${en.status}`, { defaultValue: en.status })}
                            </Badge>
                          </div>
                          {en.holdUntil && (
                            <p className="text-ds-xs text-warning">
                              {t('lms.enrollment.holdUntilLabel')}: {en.holdUntil}
                            </p>
                          )}
                          {en.statusReason && (
                            <p className="text-ds-xs text-fg-secondary">{en.statusReason}</p>
                          )}
                        </Card>
                      ))}
                    </div>
                  ),
              },
              {
                value: 'exams',
                label: `${t('nav.studentExams')} (${profile.recentAttempts.length})`,
                icon: <ClipboardCheck className="h-4 w-4" />,
                content:
                  profile.recentAttempts.length === 0 ? (
                    <EmptyState icon={<ClipboardCheck className="h-5 w-5" />} title={t('common.noData')} />
                  ) : (
                    <div className="space-y-2.5">
                      {profile.recentAttempts.map((att) => (
                        <Card key={att.attemptId} padding="sm" className="flex items-center justify-between gap-3">
                          <div className="min-w-0">
                            <div className="text-ds-sm font-medium text-fg truncate">{att.examTitle}</div>
                            {att.submittedAt && (
                              <div className="text-ds-xs text-fg-secondary">
                                {new Date(att.submittedAt).toLocaleString(intlLocale)}
                              </div>
                            )}
                          </div>
                          <div className="text-right shrink-0">
                            <div className="text-ds-sm font-semibold tabular-nums text-fg">
                              {att.score}/{att.maxScore}
                            </div>
                            <Badge tone={att.isPassed ? 'success' : 'danger'}>
                              {att.isPassed ? t('exams.passed') : t('exams.failed')}
                            </Badge>
                          </div>
                        </Card>
                      ))}
                    </div>
                  ),
              },
              {
                value: 'contactBook',
                label: `${t('lms.enrollment.contactBookTab')} (${profile.recentContactBookEntries.length})`,
                icon: <MessageSquare className="h-4 w-4" />,
                content:
                  profile.recentContactBookEntries.length === 0 ? (
                    <EmptyState icon={<MessageSquare className="h-5 w-5" />} title={t('common.noData')} />
                  ) : (
                    <div className="space-y-2.5">
                      {profile.recentContactBookEntries.map((cb) => (
                        <Card key={cb.id} padding="sm" className="space-y-1.5">
                          <div className="flex items-center justify-between gap-2 text-ds-xs">
                            <Badge tone="info">{cb.category}</Badge>
                            <span className="text-fg-secondary">
                              {new Date(cb.createdAt).toLocaleDateString(intlLocale)}
                            </span>
                          </div>
                          <p className="text-ds-sm text-fg">{cb.content}</p>
                          <div className="flex items-center justify-between text-[11px] text-fg-secondary">
                            <span>{cb.authorName}</span>
                            {cb.parentAcknowledgedAt ? (
                              <span className="inline-flex items-center gap-1 text-success font-medium">
                                <CheckCircle2 className="h-3.5 w-3.5" />
                                {t('lms.enrollment.parentRead')}
                              </span>
                            ) : (
                              <span>{t('lms.enrollment.parentUnread')}</span>
                            )}
                          </div>
                        </Card>
                      ))}
                    </div>
                  ),
              },
              ...(!hideInvoices
                ? [
                    {
                      value: 'invoices',
                      label: `${t('nav.admin.invoices')} (${invoices.length})`,
                      icon: <Receipt className="h-4 w-4" />,
                      content: invoicesQuery.isLoading ? (
                        <CardSkeleton rows={2} />
                      ) : invoices.length === 0 ? (
                        <EmptyState icon={<Receipt className="h-5 w-5" />} title={t('common.noData')} />
                      ) : (
                        <div className="space-y-2.5">
                          {invoices.map((inv) => (
                            <Card key={inv.id} padding="sm" className="flex items-center justify-between gap-3">
                              <div className="min-w-0">
                                <div className="font-mono text-ds-xs text-fg-secondary">{inv.invoiceCode}</div>
                                <div className="text-ds-sm font-medium text-fg truncate">{inv.description}</div>
                                <div className="text-ds-xs text-fg-secondary">{inv.dueDate}</div>
                              </div>
                              <div className="text-right shrink-0">
                                <div className="text-ds-sm font-semibold tabular-nums text-fg">
                                  {inv.netAmount.toLocaleString(intlLocale)} ₫
                                </div>
                                <Badge tone={inv.status === 'Paid' ? 'success' : inv.status === 'Overdue' ? 'danger' : 'warning'}>
                                  {t(`status.${inv.status}`, { defaultValue: inv.status })}
                                </Badge>
                              </div>
                            </Card>
                          ))}
                        </div>
                      ),
                    },
                  ]
                : []),
            ]}
          />
        </div>
      ) : null}
    </Drawer>
  );
}
