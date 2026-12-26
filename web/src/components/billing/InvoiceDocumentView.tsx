import { CheckCircle2, Copy, Download, Printer, QrCode } from 'lucide-react';
import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { useLocale } from '../../i18n/useLocale';
import { cn } from '../../lib/cn';
import type { InvoiceDetailDto, InvoiceInstallmentDto } from '../../lib/types';
import { Badge, Button, Card, IconButton, useToast, type BadgeTone } from '../ui';
import { ReceiptButton } from '../../features/finance/ReceiptButton';

export function invoiceStatusTone(status: string): BadgeTone {
  switch (status) {
    case 'Paid':
      return 'success';
    case 'PartiallyPaid':
      return 'warning';
    case 'Overdue':
    case 'Cancelled':
    case 'Refunded':
      return 'danger';
    default:
      return 'info';
  }
}

interface InvoiceDocumentViewProps {
  detail: InvoiceDetailDto;
  installments?: InvoiceInstallmentDto[];
  actions?: ReactNode;
  showStudentMeta?: boolean;
}

export function InvoiceDocumentView({
  detail,
  installments,
  actions,
  showStudentMeta = true,
}: InvoiceDocumentViewProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { toast } = useToast();

  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const formatVnd = (amount: number) => `${amount.toLocaleString(intlLocale)} ₫`;

  function copyText(value: string) {
    void navigator.clipboard?.writeText(value);
    toast({ tone: 'info', title: t('common.copied'), description: value });
  }

  async function handleDownloadQr() {
    if (!detail.vietQr?.qrImageUrl) return;
    try {
      const response = await fetch(detail.vietQr.qrImageUrl);
      if (!response.ok) throw new Error('QR fetch failed');
      const blob = await response.blob();
      const url = URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = url;
      link.download = `VietQR-${detail.invoiceCode}.png`;
      document.body.appendChild(link);
      link.click();
      link.remove();
      URL.revokeObjectURL(url);
    } catch {
      window.open(detail.vietQr.qrImageUrl, '_blank', 'noopener,noreferrer');
    }
  }

  return (
    <Card padding="lg" className="space-y-6">
      {/* Header */}
      <div className="flex flex-wrap items-start justify-between gap-4 pb-4 border-b border-border-subtle">
        <div className="min-w-0">
          <div className="text-ds-xs font-medium uppercase tracking-wide text-fg-secondary">
            {t('billing.invoiceCode')}
          </div>
          <h2 className="mt-0.5 font-mono text-ds-lg font-semibold text-fg break-all">
            {detail.invoiceCode}
          </h2>
          {showStudentMeta && (
            <div className="mt-1 text-ds-sm text-fg truncate">{detail.studentName}</div>
          )}
          <div className="text-ds-xs text-fg-secondary break-words">
            {showStudentMeta ? `${detail.studentEmail} · ` : ''}
            {t('billing.dueDate')}: {detail.dueDate}
          </div>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<Printer className="h-3.5 w-3.5" />}
            onClick={() => window.print()}
            className="print:hidden"
          >
            {t('billing.printPdf')}
          </Button>
          <Badge
            tone={invoiceStatusTone(detail.status)}
            icon={detail.status === 'Paid' ? <CheckCircle2 className="h-3 w-3" /> : undefined}
          >
            {t(`status.${detail.status}`, { defaultValue: detail.status })}
          </Badge>
        </div>
      </div>

      {/* Financial Breakdown */}
      <div className="rounded-control border border-border bg-surface/50 p-4 space-y-2 text-ds-sm tabular-nums">
        <div className="text-ds-sm font-medium text-fg pb-2 border-b border-border-subtle break-words">
          {detail.description}
        </div>
        <div className="flex justify-between gap-3 text-fg-secondary">
          <span>{t('billing.originalAmount')}</span>
          <span className="shrink-0">{formatVnd(detail.originalAmount)}</span>
        </div>
        {detail.discountAmount > 0 && (
          <div className="flex justify-between gap-3 text-success">
            <span>{t('billing.discountAmount')}</span>
            <span className="shrink-0">-{formatVnd(detail.discountAmount)}</span>
          </div>
        )}
        <div className="flex justify-between gap-3 font-semibold text-fg pt-1 border-t border-border-subtle">
          <span>{t('billing.netAmount')}</span>
          <span className="shrink-0">{formatVnd(detail.netAmount)}</span>
        </div>
        <div className="flex justify-between gap-3 text-fg-secondary">
          <span>{t('billing.paidAmount')}</span>
          <span className="shrink-0">{formatVnd(detail.paidAmount)}</span>
        </div>
        {detail.refundedAmount > 0 && (
          <div className="flex justify-between gap-3 text-warning">
            <span>{t('billing.refundedAmount')}</span>
            <span className="shrink-0">{formatVnd(detail.refundedAmount)}</span>
          </div>
        )}
        <div className="flex justify-between gap-3 text-ds-base font-bold pt-2 border-t border-border-subtle">
          <span>{t('billing.balanceDue')}</span>
          <span className={cn('shrink-0', detail.balanceDue > 0 ? 'text-danger' : 'text-success')}>
            {formatVnd(detail.balanceDue)}
          </span>
        </div>
      </div>

      {/* Optional Role-Specific Actions Slot (Admin only) */}
      {actions}

      {/* VietQR Block */}
      {detail.vietQr && (
        <div className="rounded-card border border-border bg-surface/40 p-4 space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex items-center gap-2 text-ds-sm font-semibold text-fg">
              <QrCode className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
              {t('billing.vietQrTitle')}
            </div>
            <Button
              variant="secondary"
              size="sm"
              leftIcon={<Download className="h-3.5 w-3.5" />}
              onClick={() => void handleDownloadQr()}
              className="print:hidden"
            >
              {t('studentInvoices.saveQrImage')}
            </Button>
          </div>
          <div className="flex flex-col sm:flex-row items-center gap-4">
            {/* Intentional pure-white quiet zone so banking apps can scan VietQR reliably in dark mode. */}
            <img
              src={detail.vietQr.qrImageUrl}
              alt={`VietQR ${detail.invoiceCode}`}
              className="h-48 w-48 sm:h-44 sm:w-44 rounded-control border border-border bg-white p-1.5 object-contain shrink-0"
            />
            <dl className="flex-1 w-full space-y-2 text-ds-xs">
              <div className="flex justify-between gap-2">
                <dt className="text-fg-secondary">{t('billing.bank')}</dt>
                <dd className="font-semibold text-fg text-right">{detail.vietQr.bankCode}</dd>
              </div>
              <div className="flex justify-between items-center gap-2">
                <dt className="text-fg-secondary">{t('billing.accountNumber')}</dt>
                <dd className="inline-flex items-center gap-1 font-mono font-semibold text-fg">
                  <span>{detail.vietQr.accountNumber}</span>
                  <IconButton
                    aria-label={t('studentInvoices.copyAccountNumber')}
                    size="sm"
                    onClick={() => copyText(detail.vietQr!.accountNumber)}
                  >
                    <Copy className="h-3.5 w-3.5" />
                  </IconButton>
                </dd>
              </div>
              <div className="flex justify-between gap-2">
                <dt className="text-fg-secondary">{t('billing.accountName')}</dt>
                <dd className="font-semibold text-fg text-right">{detail.vietQr.accountName}</dd>
              </div>
              <div className="flex justify-between gap-2">
                <dt className="text-fg-secondary">{t('billing.amount')}</dt>
                <dd className="font-semibold tabular-nums text-fg text-right">
                  {formatVnd(detail.vietQr.amount)}
                </dd>
              </div>
              <div className="flex justify-between items-center gap-2 pt-1.5 border-t border-border-subtle">
                <dt className="text-fg-secondary">{t('billing.transferContent')}</dt>
                <dd className="inline-flex items-center gap-1 font-mono font-semibold text-accent">
                  <span className="break-all text-right">{detail.vietQr.transferContent}</span>
                  <IconButton
                    aria-label={t('studentInvoices.copyTransferContent')}
                    size="sm"
                    onClick={() => copyText(detail.vietQr!.transferContent)}
                  >
                    <Copy className="h-3.5 w-3.5" />
                  </IconButton>
                </dd>
              </div>
            </dl>
          </div>
          <p className="text-[11px] text-fg-secondary">{t('billing.autoRefreshNote')}</p>
        </div>
      )}

      {/* Installment Plan */}
      {installments && installments.length > 0 && (
        <div>
          <h3 className="text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary mb-2.5">
            {t('billing.installmentsTitle')}
          </h3>
          <div className="divide-y divide-border-subtle rounded-control border border-border text-ds-xs">
            {installments.map((inst) => (
              <div key={inst.id} className="flex flex-wrap items-center justify-between gap-2 px-3.5 py-2.5">
                <div>
                  <span className="font-semibold text-fg">#{inst.installmentNumber}</span>
                  <span className="text-fg-secondary ml-2">{inst.dueDate}</span>
                </div>
                <div className="flex items-center gap-2">
                  <span className="font-mono font-semibold tabular-nums text-fg">
                    {formatVnd(inst.amount)}
                  </span>
                  <Badge
                    tone={
                      inst.status === 'Paid'
                        ? 'success'
                        : inst.status === 'Overdue'
                          ? 'danger'
                          : 'neutral'
                    }
                  >
                    {t(`status.${inst.status}`, { defaultValue: inst.status })}
                  </Badge>
                </div>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* Immutable Ledger */}
      <div>
        <h3 className="text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary mb-2.5">
          {t('billing.ledgerTitle')}
        </h3>
        <div className="divide-y divide-border-subtle rounded-control border border-border text-ds-xs">
          {detail.ledgerEntries.map((entry) => (
            <div key={entry.id} className="flex items-start justify-between gap-3 px-3.5 py-2.5">
              <div className="min-w-0">
                <div className="font-medium text-fg">
                  {t(`billing.ledgerTypes.${entry.type}`, { defaultValue: entry.type })}
                </div>
                {entry.note && <div className="text-fg-secondary break-words">{entry.note}</div>}
                <div className="text-[11px] text-fg-disabled tabular-nums mt-0.5">
                  {new Date(entry.occurredAt).toLocaleString(intlLocale)}
                </div>
                {entry.type === 'Payment' && <ReceiptButton invoiceId={detail.id} entryId={entry.id} invoiceCode={detail.invoiceCode} />}
              </div>
              <span
                className={cn(
                  'font-mono font-semibold tabular-nums shrink-0',
                  entry.signedAmount < 0 ? 'text-success' : 'text-fg'
                )}
              >
                {entry.signedAmount > 0
                  ? `+${formatVnd(entry.signedAmount)}`
                  : formatVnd(entry.signedAmount)}
              </span>
            </div>
          ))}
        </div>
      </div>
    </Card>
  );
}
