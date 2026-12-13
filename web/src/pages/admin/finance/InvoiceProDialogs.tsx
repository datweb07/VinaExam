import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, Printer, Tag, Users } from 'lucide-react';
import { FormEvent, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, Dialog, Input, Select, useToast } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type {
  CashPaymentMethod,
  CashPaymentReceiptDto,
  ClassEnrollmentDetailDto,
  ClassGroupDto,
  DiscountCouponDto,
  GenerateClassInvoicesResultDto,
  InvoiceDetailDto,
} from '../../../lib/types';

function makeIdempotencyKey(prefix: string): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return `${prefix}-${crypto.randomUUID()}`;
  }
  return `${prefix}-${Date.now()}-${Math.random().toString(36).slice(2, 10)}`;
}

interface BatchClassInvoicesDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  classes: ClassGroupDto[];
  onGenerated: () => void;
}

export function BatchClassInvoicesDialog({
  open,
  onOpenChange,
  classes,
  onGenerated,
}: BatchClassInvoicesDialogProps) {
  const { t } = useTranslation();
  const { toast } = useToast();

  const [classId, setClassId] = useState('');
  const [dueDate, setDueDate] = useState(() => {
    const d = new Date();
    d.setDate(d.getDate() + 14);
    return d.toISOString().slice(0, 10);
  });
  const [descOverride, setDescOverride] = useState('');

  const selectedClassId = classId || classes[0]?.id || '';

  const previewQuery = useQuery({
    queryKey: ['batch-invoice-preview', selectedClassId],
    queryFn: async () =>
      (await api.get<ClassEnrollmentDetailDto[]>(`/classes/${selectedClassId}/enrollments`)).data,
    enabled: open && Boolean(selectedClassId),
  });

  const activeStudents = (previewQuery.data ?? []).filter((e) => e.status === 'Active');

  const generateMutation = useMutation({
    mutationFn: async () => {
      if (!selectedClassId) throw new Error('Class is required.');
      return (
        await api.post<GenerateClassInvoicesResultDto>('/invoices/generate-for-class', {
          classGroupId: selectedClassId,
          dueDate,
          descriptionOverride: descOverride.trim() || null,
        })
      ).data;
    },
    onSuccess: (res) => {
      onOpenChange(false);
      setDescOverride('');
      toast({
        tone: 'success',
        title: t('finance.batchGeneratedTitle', {
          created: res.createdCount,
          skipped: res.skippedExistingCount,
        }),
      });
      onGenerated();
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <Dialog open={open} onOpenChange={onOpenChange} title={t('finance.batchGenerateTitle')} size="md">
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault();
          generateMutation.mutate();
        }}
        className="space-y-4"
      >
        <Select
          label={t('lms.classLabel')}
          value={selectedClassId}
          onValueChange={setClassId}
          options={classes.map((c) => ({
            value: c.id,
            label: `${c.code} - ${c.name} (${c.activeStudentCount} ${t('finance.activeStudentsShort')})`,
          }))}
        />
        <div className="grid gap-3 sm:grid-cols-2">
          <Input
            label={t('billing.dueDate')}
            type="date"
            required
            value={dueDate}
            onChange={(e) => setDueDate(e.target.value)}
          />
          <Input
            label={t('finance.descOverrideOptional')}
            value={descOverride}
            onChange={(e) => setDescOverride(e.target.value)}
          />
        </div>

        {/* Preview list of active students */}
        <Card padding="sm" className="bg-surface/60 space-y-2">
          <div className="flex items-center justify-between text-ds-xs font-semibold text-fg">
            <span className="inline-flex items-center gap-1.5">
              <Users className="h-3.5 w-3.5" />
              {t('finance.batchPreviewTitle', { count: activeStudents.length })}
            </span>
          </div>
          <p className="text-ds-xs text-fg-secondary">{t('finance.batchSkipHint')}</p>
          {activeStudents.length > 0 && (
            <div className="max-h-36 overflow-y-auto divide-y divide-border-subtle text-ds-xs">
              {activeStudents.map((s) => (
                <div key={s.id} className="py-1 flex items-center justify-between gap-2">
                  <span className="font-medium text-fg truncate">{s.studentName}</span>
                  <span className="text-fg-secondary truncate">{s.studentEmail}</span>
                </div>
              ))}
            </div>
          )}
        </Card>

        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={() => onOpenChange(false)}>
            {t('common.cancel')}
          </Button>
          <Button
            type="submit"
            loading={generateMutation.isPending}
            disabled={!selectedClassId || activeStudents.length === 0}
          >
            {t('finance.batchGenerateBtn')}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

interface ApplyCouponDialogProps {
  invoice: InvoiceDetailDto | null;
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onApplied: () => void;
}

export function ApplyCouponDialog({ invoice, open, onOpenChange, onApplied }: ApplyCouponDialogProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { toast } = useToast();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [couponCode, setCouponCode] = useState('');

  const couponsQuery = useQuery({
    queryKey: ['admin-coupons-active'],
    queryFn: async () => (await api.get<DiscountCouponDto[]>('/invoices/coupons')).data,
    enabled: open,
  });

  const activeCoupons = (couponsQuery.data ?? []).filter((c) => c.isActive);

  useEffect(() => {
    if (open) setCouponCode('');
  }, [open]);

  const applyMutation = useMutation({
    mutationFn: async () => {
      if (!invoice) return;
      return (
        await api.post<{ invoiceId: string; discountAmount: number }>(`/invoices/${invoice.id}/apply-coupon`, {
          couponCode: couponCode.trim().toUpperCase(),
        })
      ).data;
    },
    onSuccess: (res) => {
      onOpenChange(false);
      toast({
        tone: 'success',
        title: t('finance.couponApplied', {
          amount: (res?.discountAmount ?? 0).toLocaleString(intlLocale),
        }),
      });
      onApplied();
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <Dialog open={open} onOpenChange={onOpenChange} title={t('finance.applyCouponTitle')} size="sm">
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault();
          if (couponCode.trim()) applyMutation.mutate();
        }}
        className="space-y-3"
      >
        <Input
          label={t('finance.couponCode')}
          required
          placeholder="SCHOLARSHIP20"
          value={couponCode}
          onChange={(e) => setCouponCode(e.target.value)}
        />
        {activeCoupons.length > 0 && (
          <div className="space-y-1.5">
            <span className="text-ds-xs text-fg-secondary">{t('finance.quickSelectCoupon')}</span>
            <div className="flex flex-wrap gap-1.5">
              {activeCoupons.slice(0, 6).map((c) => (
                <button
                  key={c.id}
                  type="button"
                  onClick={() => setCouponCode(c.code)}
                  className="inline-flex items-center gap-1 rounded-pill border border-border bg-surface px-2.5 py-1 text-ds-xs font-mono font-medium text-fg hover:border-accent hover:text-accent transition-colors"
                >
                  <Tag className="h-3 w-3" />
                  {c.code}
                </button>
              ))}
            </div>
          </div>
        )}
        <div className="flex justify-end gap-2 pt-2">
          <Button variant="secondary" onClick={() => onOpenChange(false)}>
            {t('common.cancel')}
          </Button>
          <Button type="submit" loading={applyMutation.isPending} disabled={!couponCode.trim()}>
            {t('finance.applyCouponBtn')}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

interface CounterCashPaymentDialogProps {
  invoice: InvoiceDetailDto | null;
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onRecorded: () => void;
}

export function CounterCashPaymentDialog({
  invoice,
  open,
  onOpenChange,
  onRecorded,
}: CounterCashPaymentDialogProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const formatVnd = (n: number) => `${n.toLocaleString(intlLocale)} ₫`;

  const [amount, setAmount] = useState(0);
  const [method, setMethod] = useState<CashPaymentMethod>('Cash');
  const [note, setNote] = useState('');
  const [idempotencyKey, setIdempotencyKey] = useState('');
  const [receipt, setReceipt] = useState<CashPaymentReceiptDto | null>(null);

  useEffect(() => {
    if (open && invoice) {
      setAmount(invoice.balanceDue);
      setMethod('Cash');
      setNote('');
      setReceipt(null);
      setIdempotencyKey(makeIdempotencyKey('CASH'));
    }
  }, [open, invoice]);

  const mutation = useMutation({
    mutationFn: async () => {
      if (!invoice) return;
      const key = idempotencyKey || makeIdempotencyKey('CASH');
      const res = await api.post<CashPaymentReceiptDto>(
        `/invoices/${invoice.id}/cash-payment`,
        {
          amount,
          paymentMethod: method,
          note: note.trim() || null,
          idempotencyKey: key,
        },
        {
          headers: { 'Idempotency-Key': key },
        }
      );
      return res.data;
    },
    onSuccess: (data) => {
      if (data) setReceipt(data);
      toast({ tone: 'success', title: t('finance.cashPaymentRecorded') });
      void queryClient.invalidateQueries({ queryKey: ['admin-ledger'] });
      void queryClient.invalidateQueries({ queryKey: ['admin-aging-report'] });
      onRecorded();
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <Dialog open={open} onOpenChange={onOpenChange} title={t('finance.counterCashTitle')} size="sm">
      {receipt ? (
        <div className="space-y-4">
          <div className="rounded-control border border-success/40 bg-success-bg/60 p-4 space-y-2">
            <div className="flex items-center gap-2 text-success font-semibold text-ds-sm">
              <CheckCircle2 className="h-4 w-4" />
              {t('finance.receiptIssued')}
            </div>
            <div className="grid grid-cols-2 gap-1.5 text-ds-xs pt-1">
              <span className="text-fg-secondary">{t('finance.receiptNumber')}</span>
              <span className="font-mono font-bold text-fg text-right">{receipt.receiptNumber}</span>
              <span className="text-fg-secondary">{t('finance.invoiceCode')}</span>
              <span className="font-mono text-fg text-right">{receipt.invoiceCode}</span>
              <span className="text-fg-secondary">{t('finance.paymentMethod')}</span>
              <span className="text-fg text-right">{receipt.paymentMethod}</span>
              <span className="text-fg-secondary">{t('finance.amountPaid')}</span>
              <span className="font-semibold tabular-nums text-success text-right">{formatVnd(receipt.amountPaid)}</span>
              <span className="text-fg-secondary">{t('billing.balanceDue')}</span>
              <span className="tabular-nums text-fg text-right">{formatVnd(receipt.remainingBalance)}</span>
            </div>
          </div>

          <div className="flex justify-end gap-2">
            <Button variant="secondary" leftIcon={<Printer className="h-4 w-4" />} onClick={() => window.print()}>
              {t('finance.printReceipt')}
            </Button>
            <Button variant="primary" onClick={() => onOpenChange(false)}>
              {t('common.close')}
            </Button>
          </div>
        </div>
      ) : (
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            mutation.mutate();
          }}
          className="space-y-3"
        >
          <div className="flex items-center justify-between text-ds-xs text-fg-secondary">
            <span>{invoice?.invoiceCode}</span>
            <Badge tone="neutral">{formatVnd(invoice?.balanceDue ?? 0)}</Badge>
          </div>
          <Input
            label={t('finance.amount')}
            type="number"
            min={1000}
            max={invoice?.balanceDue}
            required
            value={amount}
            onChange={(e) => setAmount(Number(e.target.value))}
          />
          <Select
            label={t('finance.paymentMethod')}
            value={method}
            onValueChange={(v) => setMethod(v as CashPaymentMethod)}
            options={[
              { value: 'Cash', label: t('finance.methodCash') },
              { value: 'BankTransfer', label: t('finance.methodBank') },
              { value: 'Card', label: t('finance.methodCard') },
            ]}
          />
          <Input label={t('lms.attendanceNote')} value={note} onChange={(e) => setNote(e.target.value)} />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => onOpenChange(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={mutation.isPending} disabled={amount <= 0}>
              {t('finance.confirmCashPayment')}
            </Button>
          </div>
        </form>
      )}
    </Dialog>
  );
}
