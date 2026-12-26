import { useQuery } from '@tanstack/react-query';
import { Award, CheckCircle2, Copy, Download, ExternalLink, QrCode } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  Dialog,
  EmptyState,
  ErrorState,
  useToast,
} from '../../components/ui';
import { MyCourseCertificates } from '../../features/center/ClassCertificates';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import type { StudentCertificateDto } from '../../lib/types';

export function StudentCertificatesPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();

  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const [downloadingId, setDownloadingId] = useState<string | null>(null);
  const [qrTarget, setQrTarget] = useState<StudentCertificateDto | null>(null);

  const certsQuery = useQuery({
    queryKey: ['student-certificates'],
    queryFn: async () => (await api.get<StudentCertificateDto[]>('/students/me/certificates')).data,
  });

  const certs = certsQuery.data ?? [];

  function buildVerifyUrl(code: string) {
    return `${window.location.origin}/verify/${encodeURIComponent(code)}`;
  }

  async function handleDownloadPdf(cert: StudentCertificateDto) {
    setDownloadingId(cert.attemptId);
    try {
      const res = await api.get<Blob>(`/attempts/${cert.attemptId}/certificate.pdf`, {
        responseType: 'blob',
      });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = `certificate-${cert.verificationCode ?? cert.attemptId}.pdf`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
      void certsQuery.refetch();
    } catch (err) {
      toast({
        tone: 'danger',
        title: t('common.somethingWentWrong'),
        description: extractErrorMessage(err),
      });
    } finally {
      setDownloadingId(null);
    }
  }

  function copyVerifyLink(code: string) {
    const url = buildVerifyUrl(code);
    void navigator.clipboard?.writeText(url);
    toast({ tone: 'info', title: t('common.copied'), description: url });
  }

  return (
    <div className="space-y-6">
      <div>
        <Breadcrumb
          items={[
            { label: t('nav.dashboard'), to: to('/student') },
            { label: t('nav.student.certificates') },
          ]}
        />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">
          {t('studentPortal.modules.certificates.title')}
        </h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">
          {t('studentPortal.modules.certificates.description')}
        </p>
      </div>

      <MyCourseCertificates />

      <h2 className="text-ds-lg font-semibold text-fg">{t('center.certificate.examTitle')}</h2>
      {certsQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(certsQuery.error)}
          onRetry={() => void certsQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : certsQuery.isLoading ? (
        <div className="grid gap-4 md:grid-cols-2">
          <CardSkeleton rows={3} />
          <CardSkeleton rows={3} />
        </div>
      ) : certs.length === 0 ? (
        <Card>
          <EmptyState
            icon={<Award className="h-5 w-5" />}
            title={t('studentCertificates.emptyTitle')}
            description={t('studentCertificates.emptyDescription')}
            action={
              <Link to={to('/student/exams')}>
                <Button variant="secondary" size="sm">
                  {t('nav.student.exams')}
                </Button>
              </Link>
            }
          />
        </Card>
      ) : (
        <div className="grid gap-4 md:grid-cols-2">
          {certs.map((cert) => (
            <Card key={cert.attemptId} className="flex flex-col justify-between gap-4">
              <div className="space-y-2.5">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <Badge tone="info">{cert.subjectName}</Badge>
                  <Badge tone="success" icon={<CheckCircle2 className="h-3 w-3" />}>
                    {t('exams.result.passed')}
                  </Badge>
                </div>

                <h2 className="text-ds-base font-semibold text-fg">{cert.examTitle}</h2>

                <div className="flex flex-wrap gap-x-4 gap-y-1 text-ds-xs text-fg-secondary tabular-nums">
                  <span>
                    {t('studentResults.colScore')}:{' '}
                    <strong className="text-fg">
                      {cert.score}/{cert.maxScore} ({cert.percentage}%)
                    </strong>
                  </span>
                  <span>
                    {t('studentCertificates.issuedDate')}:{' '}
                    {new Date(cert.submittedAt).toLocaleDateString(intlLocale)}
                  </span>
                </div>

                {cert.verificationCode && (
                  <div className="rounded-control border border-border-subtle bg-surface/60 px-3 py-1.5 font-mono text-ds-xs text-fg-secondary">
                    {t('studentCertificates.verifyCodeLabel')}:{' '}
                    <strong className="text-fg">{cert.verificationCode}</strong>
                  </div>
                )}
              </div>

              <div className="flex flex-wrap items-center gap-2">
                <Button
                  size="sm"
                  loading={downloadingId === cert.attemptId}
                  leftIcon={<Download className="h-3.5 w-3.5" />}
                  onClick={() => void handleDownloadPdf(cert)}
                >
                  {t('phase22.downloadPdf')}
                </Button>

                {cert.verificationCode && (
                  <>
                    <Button
                      variant="secondary"
                      size="sm"
                      leftIcon={<Copy className="h-3.5 w-3.5" />}
                      onClick={() => copyVerifyLink(cert.verificationCode!)}
                    >
                      {t('studentCertificates.copyVerifyLink')}
                    </Button>
                    <Button
                      variant="secondary"
                      size="sm"
                      leftIcon={<QrCode className="h-3.5 w-3.5" />}
                      onClick={() => setQrTarget(cert)}
                    >
                      QR
                    </Button>
                  </>
                )}
              </div>
            </Card>
          ))}
        </div>
      )}

      {/* Verification QR Dialog */}
      <Dialog
        open={Boolean(qrTarget)}
        onOpenChange={(open) => !open && setQrTarget(null)}
        title={t('studentCertificates.qrDialogTitle')}
        description={qrTarget?.examTitle}
        size="sm"
      >
        {qrTarget?.verificationCode && (
          <div className="space-y-4 text-center">
            <div className="mx-auto inline-flex rounded-card border border-border bg-white p-3">
              <img
                src={`https://api.qrserver.com/v1/create-qr-code/?size=200x200&data=${encodeURIComponent(
                  buildVerifyUrl(qrTarget.verificationCode)
                )}`}
                alt={`QR ${qrTarget.verificationCode}`}
                className="h-44 w-44 object-contain"
              />
            </div>
            <div className="rounded-control border border-border bg-surface p-2.5 font-mono text-ds-xs text-fg break-all">
              {buildVerifyUrl(qrTarget.verificationCode)}
            </div>
            <div className="flex justify-center gap-2">
              <Button
                variant="secondary"
                size="sm"
                leftIcon={<Copy className="h-3.5 w-3.5" />}
                onClick={() => copyVerifyLink(qrTarget.verificationCode!)}
              >
                {t('common.copy')}
              </Button>
              <a
                href={buildVerifyUrl(qrTarget.verificationCode)}
                target="_blank"
                rel="noopener noreferrer"
              >
                <Button variant="secondary" size="sm" rightIcon={<ExternalLink className="h-3.5 w-3.5" />}>
                  {t('studentCertificates.openVerifyPage')}
                </Button>
              </a>
            </div>
          </div>
        )}
      </Dialog>
    </div>
  );
}
