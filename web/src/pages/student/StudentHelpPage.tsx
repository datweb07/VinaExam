import { useQuery } from '@tanstack/react-query';
import {
  Building2,
  CalendarOff,
  ChevronDown,
  ClipboardCheck,
  CreditCard,
  Globe,
  HelpCircle,
  Mail,
  MapPin,
  Phone,
  Scale,
  WifiOff,
} from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import {
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
} from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api } from '../../lib/api';
import type { StudentOnboardingStatusDto } from '../../lib/types';

interface HelpTopic {
  id: string;
  icon: JSX.Element;
  titleKey: string;
  bodyKey: string;
  actionTo?: string;
  actionLabelKey?: string;
}

export function StudentHelpPage() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const [openTopicId, setOpenTopicId] = useState<string>('taking-exams');

  const onboardingQuery = useQuery({
    queryKey: ['student-help-center-contact'],
    queryFn: async () => (await api.get<StudentOnboardingStatusDto>('/students/me/onboarding')).data,
    staleTime: 300_000,
  });

  const topics: HelpTopic[] = [
    {
      id: 'taking-exams',
      icon: <ClipboardCheck className="h-4 w-4 text-accent" aria-hidden="true" />,
      titleKey: 'studentHelp.topics.takingExams.title',
      bodyKey: 'studentHelp.topics.takingExams.body',
      actionTo: to('/student/exams'),
      actionLabelKey: 'studentHelp.topics.takingExams.cta',
    },
    {
      id: 'offline-recovery',
      icon: <WifiOff className="h-4 w-4 text-accent" aria-hidden="true" />,
      titleKey: 'studentHelp.topics.offlineRecovery.title',
      bodyKey: 'studentHelp.topics.offlineRecovery.body',
    },
    {
      id: 'grade-appeals',
      icon: <Scale className="h-4 w-4 text-accent" aria-hidden="true" />,
      titleKey: 'studentHelp.topics.gradeAppeals.title',
      bodyKey: 'studentHelp.topics.gradeAppeals.body',
      actionTo: to('/student/results'),
      actionLabelKey: 'studentHelp.topics.gradeAppeals.cta',
    },
    {
      id: 'tuition-vietqr',
      icon: <CreditCard className="h-4 w-4 text-accent" aria-hidden="true" />,
      titleKey: 'studentHelp.topics.tuitionVietQr.title',
      bodyKey: 'studentHelp.topics.tuitionVietQr.body',
      actionTo: to('/student/invoices'),
      actionLabelKey: 'studentHelp.topics.tuitionVietQr.cta',
    },
    {
      id: 'leave-requests',
      icon: <CalendarOff className="h-4 w-4 text-accent" aria-hidden="true" />,
      titleKey: 'studentHelp.topics.leaveRequests.title',
      bodyKey: 'studentHelp.topics.leaveRequests.body',
      actionTo: to('/classes/workspace'),
      actionLabelKey: 'studentHelp.topics.leaveRequests.cta',
    },
  ];

  const contact = onboardingQuery.data?.centerContact;

  return (
    <div className="space-y-6">
      <div>
        <Breadcrumb
          items={[
            { label: t('nav.dashboard'), to: to('/student') },
            { label: t('studentHelp.title') },
          ]}
        />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('studentHelp.title')}</h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">{t('studentHelp.subtitle')}</p>
      </div>

      <div className="grid gap-6 lg:grid-cols-3">
        {/* FAQ / Real Product Behavior Guides */}
        <div className="space-y-3 lg:col-span-2">
          {topics.map((topic) => {
            const isOpen = openTopicId === topic.id;
            return (
              <Card key={topic.id} padding="none" className="overflow-hidden">
                <button
                  type="button"
                  aria-expanded={isOpen}
                  onClick={() => setOpenTopicId(isOpen ? '' : topic.id)}
                  className="flex w-full items-center justify-between gap-3 px-4 py-3.5 text-left hover:bg-surface/50 transition-colors"
                >
                  <span className="flex items-center gap-2.5 text-ds-sm font-semibold text-fg">
                    {topic.icon}
                    <span>{t(topic.titleKey)}</span>
                  </span>
                  <ChevronDown
                    className={`h-4 w-4 shrink-0 text-fg-secondary transition-transform ${isOpen ? 'rotate-180' : ''}`}
                    aria-hidden="true"
                  />
                </button>
                {isOpen && (
                  <div className="border-t border-border-subtle px-4 py-3.5 space-y-3 text-ds-sm text-fg-secondary">
                    <p className="whitespace-pre-line leading-relaxed">{t(topic.bodyKey)}</p>
                    {topic.actionTo && topic.actionLabelKey && (
                      <div>
                        <Link to={topic.actionTo}>
                          <Button variant="secondary" size="sm">
                            {t(topic.actionLabelKey)}
                          </Button>
                        </Link>
                      </div>
                    )}
                  </div>
                )}
              </Card>
            );
          })}
        </div>

        {/* Center Contact Info Card */}
        <div className="space-y-4">
          <Card padding="md">
            <CardHeader
              title={t('studentHelp.contactCenterTitle')}
              description={t('studentHelp.contactCenterDesc')}
              action={<HelpCircle className="h-5 w-5 text-accent" aria-hidden="true" />}
            />

            <div className="mt-4">
              {onboardingQuery.isLoading ? (
                <CardSkeleton rows={3} />
              ) : (
                <dl className="space-y-3 text-ds-xs">
                  <div className="flex items-start gap-2.5">
                    <Building2 className="mt-0.5 h-4 w-4 shrink-0 text-accent" aria-hidden="true" />
                    <div className="min-w-0">
                      <dt className="text-fg-secondary">{t('studentHelp.centerNameLabel')}</dt>
                      <dd className="font-semibold text-fg break-words">
                        {contact?.centerName || 'VinaExam'}
                      </dd>
                    </div>
                  </div>

                  {contact?.contactEmail && (
                    <div className="flex items-start gap-2.5">
                      <Mail className="mt-0.5 h-4 w-4 shrink-0 text-accent" aria-hidden="true" />
                      <div className="min-w-0">
                        <dt className="text-fg-secondary">{t('studentHelp.emailLabel')}</dt>
                        <dd>
                          <a
                            href={`mailto:${contact.contactEmail}`}
                            className="font-medium text-accent hover:underline break-all"
                          >
                            {contact.contactEmail}
                          </a>
                        </dd>
                      </div>
                    </div>
                  )}

                  {contact?.contactPhone && (
                    <div className="flex items-start gap-2.5">
                      <Phone className="mt-0.5 h-4 w-4 shrink-0 text-accent" aria-hidden="true" />
                      <div className="min-w-0">
                        <dt className="text-fg-secondary">{t('studentHelp.phoneLabel')}</dt>
                        <dd>
                          <a
                            href={`tel:${contact.contactPhone}`}
                            className="font-medium text-accent hover:underline"
                          >
                            {contact.contactPhone}
                          </a>
                        </dd>
                      </div>
                    </div>
                  )}

                  {contact?.address && (
                    <div className="flex items-start gap-2.5">
                      <MapPin className="mt-0.5 h-4 w-4 shrink-0 text-accent" aria-hidden="true" />
                      <div className="min-w-0">
                        <dt className="text-fg-secondary">{t('studentHelp.addressLabel')}</dt>
                        <dd className="text-fg break-words">{contact.address}</dd>
                      </div>
                    </div>
                  )}

                  {contact?.website && (
                    <div className="flex items-start gap-2.5">
                      <Globe className="mt-0.5 h-4 w-4 shrink-0 text-accent" aria-hidden="true" />
                      <div className="min-w-0">
                        <dt className="text-fg-secondary">{t('studentHelp.websiteLabel')}</dt>
                        <dd>
                          <a
                            href={contact.website.startsWith('http') ? contact.website : `https://${contact.website}`}
                            target="_blank"
                            rel="noopener noreferrer"
                            className="font-medium text-accent hover:underline break-all"
                          >
                            {contact.website}
                          </a>
                        </dd>
                      </div>
                    </div>
                  )}

                  {!contact?.contactEmail && !contact?.contactPhone && !contact?.address && (
                    <p className="text-fg-secondary">{t('studentHelp.noContactDetailsYet')}</p>
                  )}
                </dl>
              )}
            </div>
          </Card>
        </div>
      </div>
    </div>
  );
}
