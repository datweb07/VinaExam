import { useQuery } from '@tanstack/react-query';
import { Award, CheckCircle2 } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { useParams } from 'react-router-dom';
import { Badge, Card, CardSkeleton, ErrorState } from '../components/ui';
import { api, extractErrorMessage } from '../lib/api';
import type { PublicCertificateVerificationDto } from '../lib/types';

export function VerifyCertificatePage() {
  const { code } = useParams<{ code: string }>();
  const { t } = useTranslation();

  const query = useQuery({
    queryKey: ['public-verify-cert', code],
    queryFn: async () => (await api.get<PublicCertificateVerificationDto>(`/verify/${encodeURIComponent(code ?? '')}`)).data,
    enabled: Boolean(code),
    retry: false,
  });

  return (
    <div className="min-h-screen bg-bg flex items-center justify-center p-4">
      <div className="w-full max-w-xl space-y-4">
        <div className="flex items-center gap-2.5 text-primary">
          <Award className="h-6 w-6" aria-hidden="true" />
          <h1 className="text-ds-xl font-semibold text-fg">{t('phase22.verifyTitle')}</h1>
        </div>

        {query.isLoading ? (
          <CardSkeleton rows={5} />
        ) : query.isError || !query.data ? (
          <ErrorState
            title={t('phase22.verifyInvalid')}
            description={extractErrorMessage(query.error)}
          />
        ) : (
          <Card padding="lg" className="space-y-5">
            <div className="flex items-center justify-between gap-3 border-b border-border-subtle pb-4">
              <div className="flex items-center gap-2 text-success font-medium text-ds-sm">
                <CheckCircle2 className="h-5 w-5" aria-hidden="true" />
                <span>{t('phase22.verifyValid')}</span>
              </div>
              <Badge tone={query.data.isPassed ? 'success' : 'danger'}>
                {query.data.isPassed ? t('exams.result.passed') : t('exams.result.notPassed')}
              </Badge>
            </div>

            <dl className="grid grid-cols-1 sm:grid-cols-2 gap-4 text-ds-sm">
              <div>
                <dt className="text-ds-xs text-fg-secondary">{t('phase22.verifyCodeLabel')}</dt>
                <dd className="font-mono font-semibold text-primary mt-0.5">{query.data.verificationCode}</dd>
              </div>
              <div>
                <dt className="text-ds-xs text-fg-secondary">{t('phase22.verifyTenant')}</dt>
                <dd className="font-medium text-fg mt-0.5">{query.data.tenantName}</dd>
              </div>
              <div>
                <dt className="text-ds-xs text-fg-secondary">{t('phase22.verifyStudent')}</dt>
                <dd className="font-semibold text-fg mt-0.5">{query.data.studentName}</dd>
              </div>
              <div>
                <dt className="text-ds-xs text-fg-secondary">{t('phase22.verifyExam')}</dt>
                <dd className="font-medium text-fg mt-0.5">
                  {query.data.examTitle} ({query.data.subjectName})
                </dd>
              </div>
              <div>
                <dt className="text-ds-xs text-fg-secondary">{t('phase22.verifyScore')}</dt>
                <dd className="font-semibold text-fg mt-0.5">
                  {query.data.score} / {query.data.maxScore} ({query.data.scaledScore10}/10 · {query.data.percentage}%)
                </dd>
              </div>
              <div>
                <dt className="text-ds-xs text-fg-secondary">{t('phase22.verifyDate')}</dt>
                <dd className="text-fg mt-0.5">{new Date(query.data.submittedAtUtc).toLocaleString()}</dd>
              </div>
            </dl>
          </Card>
        )}
      </div>
    </div>
  );
}
