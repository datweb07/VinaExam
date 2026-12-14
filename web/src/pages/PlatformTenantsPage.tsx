import { useQuery } from '@tanstack/react-query';
import { CheckCircle2, Copy, Plus } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Card, Tabs, useToast } from '../components/ui';
import { api } from '../lib/api';
import { PlatformAuditLogsSection } from './platform/audit/PlatformAuditLogsSection';
import { PlatformBillingSection } from './platform/billing/PlatformBillingSection';
import { PlatformSignupsSection } from './platform/signups/PlatformSignupsSection';
import { CreateTenantDialog } from './platform/tenants/CreateTenantDialog';
import { PlatformTenantsSection } from './platform/tenants/PlatformTenantsSection';

export interface PlatformTenantsPageProps {
  initialTab?: 'tenants' | 'signups' | 'billing' | 'audit';
}

export function PlatformTenantsPage({ initialTab = 'tenants' }: PlatformTenantsPageProps = {}) {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { toast } = useToast();

  const [createOpen, setCreateOpen] = useState(false);
  const [lastInviteLink, setLastInviteLink] = useState<string | null>(null);

  const badgesQuery = useQuery({
    queryKey: ['platform-nav-badges'],
    queryFn: async () =>
      (
        await api.get<{
          pendingSignupsCount: number;
          pendingInvoicesCount: number;
        }>('/platform/nav-badges')
      ).data,
    staleTime: 30_000,
  });

  const pendingSignups = badgesQuery.data?.pendingSignupsCount ?? 0;
  const pendingInvoices = badgesQuery.data?.pendingInvoicesCount ?? 0;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg">
            {isEn ? 'Platform Operations Console' : 'Quản trị Nền tảng (SuperAdmin)'}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {isEn
              ? 'Manage organizations, quotas, subscription plans, signup approvals, SaaS invoices, and platform audit logs.'
              : 'Quản lý trung tâm, giới hạn tài nguyên, gói dịch vụ, phê duyệt đăng ký, hóa đơn SaaS và nhật ký nền tảng.'}
          </p>
        </div>
        <Button onClick={() => setCreateOpen(true)} leftIcon={<Plus className="h-4 w-4" />}>
          {isEn ? 'New Organization' : 'Tạo trung tâm mới'}
        </Button>
      </div>

      {lastInviteLink && (
        <Card className="border-success/40 bg-success-bg/30 flex flex-wrap items-center justify-between gap-3">
          <div className="space-y-1 min-w-0">
            <p className="text-ds-sm font-semibold text-fg flex items-center gap-2">
              <CheckCircle2 className="h-4 w-4 text-success shrink-0" aria-hidden="true" />
              {isEn
                ? 'Initial Admin Invite Link (also queued to Outbox email):'
                : 'Link mời Admin đầu tiên (đã gửi qua Outbox email):'}
            </p>
            <p className="text-ds-xs text-fg-secondary break-all font-mono">{lastInviteLink}</p>
          </div>
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<Copy className="h-3.5 w-3.5" />}
            onClick={() => {
              void navigator.clipboard.writeText(lastInviteLink);
              toast({ tone: 'success', title: isEn ? 'Copied invite link.' : 'Đã sao chép link mời.' });
            }}
          >
            {isEn ? 'Copy' : 'Sao chép'}
          </Button>
        </Card>
      )}

      <Tabs
        key={initialTab}
        defaultValue={initialTab}
        items={[
          {
            value: 'tenants',
            label: isEn ? 'Organizations' : 'Danh sách trung tâm',
            content: <PlatformTenantsSection />,
          },
          {
            value: 'signups',
            label: `${isEn ? 'Signup Requests' : 'Yêu cầu đăng ký'} (${pendingSignups})`,
            content: <PlatformSignupsSection onInviteGenerated={(link) => setLastInviteLink(link)} />,
          },
          {
            value: 'billing',
            label: `${isEn ? 'SaaS Billing' : 'Hóa đơn SaaS'} (${pendingInvoices})`,
            content: <PlatformBillingSection />,
          },
          {
            value: 'audit',
            label: isEn ? 'Platform Audit Logs' : 'Nhật ký nền tảng',
            content: <PlatformAuditLogsSection />,
          },
        ]}
      />

      <CreateTenantDialog
        open={createOpen}
        onOpenChange={setCreateOpen}
        onCreated={(link) => {
          if (link) setLastInviteLink(link);
        }}
      />
    </div>
  );
}
