import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Building2, Search, ShieldCheck } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Badge, Button, Dialog, Input, Textarea, useToast } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';

interface BulkResult {
  requestedCount: number;
  succeededCount: number;
  warnings: string[];
}

export function BulkExtendTrialDialog({
  open,
  tenantIds,
  onClose,
  onCompleted,
}: {
  open: boolean;
  tenantIds: string[];
  onClose: () => void;
  onCompleted: () => void;
}) {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();
  const [days, setDays] = useState('14');
  const [reason, setReason] = useState('');

  const mutation = useMutation({
    mutationFn: async () =>
      (await api.post<BulkResult>('/platform/tenants/bulk/extend-trial', {
        tenantIds,
        extraDays: Number(days),
        reason: reason.trim(),
      })).data,
    onSuccess: (res) => {
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      onCompleted();
      onClose();
      toast({
        tone: 'success',
        title: isEn
          ? `Extended trial for ${res.succeededCount}/${res.requestedCount} organization(s).`
          : `Đã gia hạn dùng thử cho ${res.succeededCount}/${res.requestedCount} trung tâm.`,
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const parsedDays = Number(days);
  const valid = Number.isInteger(parsedDays) && parsedDays >= 1 && parsedDays <= 90 && reason.trim().length >= 3;

  return (
    <Dialog
      open={open}
      onOpenChange={(v) => !v && onClose()}
      title={isEn ? `Bulk Extend Trial (${tenantIds.length} selected)` : `Gia hạn Trial hàng loạt (${tenantIds.length} trung tâm)`}
    >
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault();
          if (valid) mutation.mutate();
        }}
        className="space-y-4"
      >
        <Input
          label={isEn ? 'Additional days (1–90)' : 'Số ngày gia hạn thêm (1–90)'}
          type="number"
          min={1}
          max={90}
          required
          value={days}
          onChange={(e) => setDays(e.target.value)}
        />
        <Input
          label={isEn ? 'Reason (required)' : 'Lý do (bắt buộc)'}
          required
          value={reason}
          onChange={(e) => setReason(e.target.value)}
          placeholder={isEn ? 'E.g. Holiday onboarding extension' : 'VD: Gia hạn hỗ trợ dịp lễ'}
        />
        <div className="flex justify-end gap-2">
          <Button type="button" variant="secondary" onClick={onClose}>
            {isEn ? 'Cancel' : 'Hủy'}
          </Button>
          <Button type="submit" loading={mutation.isPending} disabled={!valid}>
            {isEn ? 'Apply to Selected' : 'Áp dụng hàng loạt'}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

export function BulkTagDialog({
  open,
  tenantIds,
  onClose,
  onCompleted,
}: {
  open: boolean;
  tenantIds: string[];
  onClose: () => void;
  onCompleted: () => void;
}) {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();
  const [tag, setTag] = useState('');

  const mutation = useMutation({
    mutationFn: async () =>
      (await api.post<BulkResult>('/platform/tenants/bulk/tag', {
        tenantIds,
        tag: tag.trim(),
      })).data,
    onSuccess: (res) => {
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      onCompleted();
      onClose();
      setTag('');
      toast({
        tone: 'success',
        title: isEn
          ? `Added tag to ${res.succeededCount} organization(s).`
          : `Đã gắn thẻ cho ${res.succeededCount} trung tâm.`,
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  return (
    <Dialog
      open={open}
      onOpenChange={(v) => !v && onClose()}
      title={isEn ? `Bulk Tag (${tenantIds.length} selected)` : `Gắn thẻ hàng loạt (${tenantIds.length} trung tâm)`}
    >
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault();
          if (tag.trim()) mutation.mutate();
        }}
        className="space-y-4"
      >
        <Input
          label={isEn ? 'Internal tag name' : 'Tên thẻ nội bộ'}
          required
          value={tag}
          onChange={(e) => setTag(e.target.value)}
          placeholder="vip / ielts / q4-renewal"
        />
        <div className="flex justify-end gap-2">
          <Button type="button" variant="secondary" onClick={onClose}>
            {isEn ? 'Cancel' : 'Hủy'}
          </Button>
          <Button type="submit" loading={mutation.isPending} disabled={!tag.trim()}>
            {isEn ? 'Add Tag' : 'Gắn thẻ'}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

export function BulkNotifyDialog({
  open,
  tenantIds,
  onClose,
  onCompleted,
}: {
  open: boolean;
  tenantIds: string[];
  onClose: () => void;
  onCompleted: () => void;
}) {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { toast } = useToast();
  const [subject, setSubject] = useState('');
  const [message, setMessage] = useState('');

  const mutation = useMutation({
    mutationFn: async () =>
      (await api.post<BulkResult>('/platform/tenants/bulk/notify', {
        tenantIds,
        subject: subject.trim(),
        message: message.trim(),
      })).data,
    onSuccess: (res) => {
      onCompleted();
      onClose();
      setSubject('');
      setMessage('');
      toast({
        tone: 'success',
        title: isEn
          ? `Notification queued for ${res.succeededCount}/${res.requestedCount} organization(s).`
          : `Đã xếp hàng gửi thông báo cho ${res.succeededCount}/${res.requestedCount} trung tâm.`,
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  return (
    <Dialog
      open={open}
      onOpenChange={(v) => !v && onClose()}
      title={isEn ? `Bulk Notify Admins (${tenantIds.length} selected)` : `Gửi thông báo hàng loạt (${tenantIds.length} trung tâm)`}
    >
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault();
          if (subject.trim() && message.trim()) mutation.mutate();
        }}
        className="space-y-4"
      >
        <Input
          label={isEn ? 'Subject (required)' : 'Tiêu đề (bắt buộc)'}
          required
          value={subject}
          onChange={(e) => setSubject(e.target.value)}
        />
        <Textarea
          label={isEn ? 'Message (required)' : 'Nội dung (bắt buộc)'}
          required
          rows={4}
          value={message}
          onChange={(e) => setMessage(e.target.value)}
        />
        <div className="flex justify-end gap-2">
          <Button type="button" variant="secondary" onClick={onClose}>
            {isEn ? 'Cancel' : 'Hủy'}
          </Button>
          <Button type="submit" loading={mutation.isPending} disabled={!subject.trim() || !message.trim()}>
            {isEn ? 'Send Notifications' : 'Gửi thông báo'}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

interface LookupMatch {
  tenantId: string;
  tenantName: string;
  tenantSlug: string;
  tenantStatus: string;
  role: string;
  isActive: boolean;
}

export function CrossTenantEmailLookupDialog({
  open,
  onClose,
}: {
  open: boolean;
  onClose: () => void;
}) {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();
  const { toast } = useToast();

  const [email, setEmail] = useState('');
  const [results, setResults] = useState<LookupMatch[] | null>(null);

  const mutation = useMutation({
    mutationFn: async () =>
      (await api.get<LookupMatch[]>(`/platform/users/lookup?email=${encodeURIComponent(email.trim())}`)).data,
    onSuccess: (data) => setResults(data),
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  return (
    <Dialog
      open={open}
      onOpenChange={(v) => {
        if (!v) {
          onClose();
          setResults(null);
        }
      }}
      title={isEn ? 'Cross-Tenant Email Lookup' : 'Tra cứu người dùng xuyên trung tâm theo email'}
    >
      <div className="space-y-4">
        <div className="rounded-control bg-surface p-3 text-ds-xs text-fg-secondary flex items-start gap-2">
          <ShieldCheck className="h-4 w-4 shrink-0 text-accent mt-0.5" aria-hidden="true" />
          <span>
            {isEn
              ? 'Privacy by design: returns only the organization name, status, and role — never user profiles, grades, or personal data.'
              : 'Riêng tư theo thiết kế: chỉ trả về tên trung tâm, trạng thái và vai trò — tuyệt đối không trả hồ sơ cá nhân hay dữ liệu học tập.'}
          </span>
        </div>

        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            if (email.trim()) mutation.mutate();
          }}
          className="flex gap-2"
        >
          <Input
            type="email"
            required
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            placeholder="user@example.com"
            leftIcon={<Search className="h-4 w-4" />}
          />
          <Button type="submit" loading={mutation.isPending} disabled={!email.trim()}>
            {isEn ? 'Lookup' : 'Tra cứu'}
          </Button>
        </form>

        {results !== null && (
          results.length === 0 ? (
            <p className="text-ds-xs text-fg-secondary">
              {isEn ? 'No organization membership found for this email.' : 'Không tìm thấy trung tâm nào có email này.'}
            </p>
          ) : (
            <div className="divide-y divide-border rounded-control border border-border">
              {results.map((m, i) => (
                <div key={`${m.tenantId}-${i}`} className="flex items-center justify-between gap-2 px-3 py-2 text-ds-xs">
                  <div className="flex items-center gap-2 min-w-0">
                    <Building2 className="h-4 w-4 text-fg-secondary shrink-0" aria-hidden="true" />
                    <div className="min-w-0">
                      <Link
                        to={to(`/platform/tenants/${m.tenantId}`)}
                        onClick={onClose}
                        className="font-semibold text-fg hover:text-accent hover:underline"
                      >
                        {m.tenantName}
                      </Link>
                      <div className="font-mono text-fg-secondary">/t/{m.tenantSlug}</div>
                    </div>
                  </div>
                  <div className="flex items-center gap-1.5 shrink-0">
                    <Badge tone="neutral">{m.role}</Badge>
                    <Badge tone={m.isActive ? 'success' : 'danger'}>{m.isActive ? 'Active' : 'Inactive'}</Badge>
                  </div>
                </div>
              ))}
            </div>
          )
        )}
      </div>
    </Dialog>
  );
}
