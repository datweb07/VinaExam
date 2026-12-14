import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, FileText, Plus, XCircle } from 'lucide-react';
import { FormEvent, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Badge, Button, Card, Dialog, EmptyState, Input, Select, Skeleton, Textarea, useToast } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { formatDateTime, formatShortDate } from '../shared/types';

type LegalDocType = 'Terms' | 'Privacy' | 'Billing' | 'Dpa' | 'Cookie';

interface LegalDocumentVersionDto {
  id: string;
  docType: LegalDocType;
  version: string;
  summary: string;
  effectiveAt: string;
  requiresReconsent: boolean;
  isActive: boolean;
  createdByEmail: string;
  createdAt: string;
  acceptedTenantCount: number;
}

interface TenantLegalComplianceRowDto {
  tenantId: string;
  tenantName: string;
  tenantSlug: string;
  docType: LegalDocType;
  latestVersion: string;
  hasAcceptedLatest: boolean;
  acceptedAt?: string | null;
  acceptedByEmail?: string | null;
}

const DOC_TYPES: LegalDocType[] = ['Terms', 'Privacy', 'Billing', 'Dpa', 'Cookie'];

export function PlatformLegalConsentPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [publishOpen, setPublishOpen] = useState(false);
  const [docType, setDocType] = useState<LegalDocType>('Terms');
  const [version, setVersion] = useState('');
  const [effectiveDate, setEffectiveDate] = useState(() => new Date().toISOString().slice(0, 10));
  const [summary, setSummary] = useState('');
  const [requiresReconsent, setRequiresReconsent] = useState(true);
  const [complianceFilter, setComplianceFilter] = useState<'all' | 'pending' | 'accepted'>('all');

  const versionsQuery = useQuery({
    queryKey: ['platform-legal-versions'],
    queryFn: async () => (await api.get<LegalDocumentVersionDto[]>('/platform/security/legal/versions')).data,
  });

  const complianceQuery = useQuery({
    queryKey: ['platform-legal-compliance'],
    queryFn: async () => (await api.get<TenantLegalComplianceRowDto[]>('/platform/security/legal/compliance')).data,
  });

  const publishMutation = useMutation({
    mutationFn: async () => {
      await api.post('/platform/security/legal/versions', {
        docType,
        version: version.trim(),
        summary: summary.trim(),
        effectiveAt: new Date(`${effectiveDate}T00:00:00Z`).toISOString(),
        requiresReconsent,
      });
    },
    onSuccess: () => {
      setPublishOpen(false);
      setVersion('');
      setSummary('');
      void queryClient.invalidateQueries({ queryKey: ['platform-legal-versions'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-legal-compliance'] });
      toast({
        tone: 'success',
        title: isEn ? 'Legal document version published.' : 'Đã phát hành phiên bản tài liệu pháp lý.',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  function handlePublish(e: FormEvent) {
    e.preventDefault();
    if (!version.trim() || !summary.trim()) return;
    publishMutation.mutate();
  }

  const versions = versionsQuery.data ?? [];
  const complianceRows = complianceQuery.data ?? [];

  const filteredCompliance = useMemo(() => {
    if (complianceFilter === 'pending') return complianceRows.filter((r) => !r.hasAcceptedLatest);
    if (complianceFilter === 'accepted') return complianceRows.filter((r) => r.hasAcceptedLatest);
    return complianceRows;
  }, [complianceRows, complianceFilter]);

  const pendingCount = complianceRows.filter((r) => !r.hasAcceptedLatest).length;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg flex items-center gap-2">
            <FileText className="h-5 w-5 text-accent" aria-hidden="true" />
            {isEn ? 'Legal Documents & Tenant Consents' : 'Điều khoản pháp lý & Đồng ý trung tâm'}
          </h1>
          <p className="text-ds-sm text-fg-secondary">
            {isEn
              ? 'Version Terms of Service, Privacy Policy, Billing Terms, DPA, and Cookie Policy, and track tenant Admin acceptance.'
              : 'Phiên bản hóa Điều khoản dịch vụ, Chính sách riêng tư, Điều khoản thanh toán, DPA, Cookie và theo dõi đồng ý của Admin trung tâm.'}
          </p>
        </div>
        <Button leftIcon={<Plus className="h-4 w-4" />} onClick={() => setPublishOpen(true)}>
          {isEn ? 'Publish New Version' : 'Phát hành phiên bản mới'}
        </Button>
      </div>

      {/* Document Versions */}
      <Card className="space-y-4">
        <div className="flex items-center justify-between gap-2">
          <h2 className="text-ds-base font-semibold text-fg">
            {isEn ? 'Published Legal Versions' : 'Danh sách phiên bản tài liệu'}
          </h2>
          <Badge tone="neutral">{versions.length}</Badge>
        </div>

        {versionsQuery.isLoading ? (
          <Skeleton className="h-24 w-full" />
        ) : versionsQuery.isError ? (
          <p className="text-ds-sm text-danger">{extractErrorMessage(versionsQuery.error)}</p>
        ) : versions.length === 0 ? (
          <EmptyState
            title={isEn ? 'No legal versions published yet' : 'Chưa có phiên bản tài liệu pháp lý nào'}
            description={
              isEn
                ? 'Publish your first Terms of Service or Privacy Policy version to start tracking tenant compliance.'
                : 'Phát hành phiên bản đầu tiên của Điều khoản hoặc Chính sách riêng tư để bắt đầu theo dõi tuân thủ.'
            }
          />
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-ds-sm">
              <thead>
                <tr className="border-b border-border text-ds-xs text-fg-secondary">
                  <th className="py-2 pr-3">{isEn ? 'Document' : 'Tài liệu'}</th>
                  <th className="py-2 pr-3">{isEn ? 'Version' : 'Phiên bản'}</th>
                  <th className="py-2 pr-3">{isEn ? 'Summary' : 'Tóm tắt thay đổi'}</th>
                  <th className="py-2 pr-3">{isEn ? 'Effective Date' : 'Ngày hiệu lực'}</th>
                  <th className="py-2 pr-3">{isEn ? 'Status' : 'Trạng thái'}</th>
                  <th className="py-2 text-right">{isEn ? 'Accepted Tenants' : 'Trung tâm đã đồng ý'}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {versions.map((v) => (
                  <tr key={v.id}>
                    <td className="py-2.5 pr-3 font-medium text-fg">{v.docType}</td>
                    <td className="py-2.5 pr-3 font-mono text-ds-xs text-fg">{v.version}</td>
                    <td className="py-2.5 pr-3 text-ds-xs text-fg-secondary max-w-md">{v.summary}</td>
                    <td className="py-2.5 pr-3 text-ds-xs text-fg-secondary">{formatShortDate(v.effectiveAt)}</td>
                    <td className="py-2.5 pr-3">
                      <div className="flex flex-wrap gap-1">
                        <Badge tone={v.isActive ? 'success' : 'neutral'}>
                          {v.isActive ? (isEn ? 'Active' : 'Đang hiệu lực') : isEn ? 'Archived' : 'Lưu trữ'}
                        </Badge>
                        {v.requiresReconsent && (
                          <Badge tone="warning">{isEn ? 'Re-consent required' : 'Yêu cầu đồng ý lại'}</Badge>
                        )}
                      </div>
                    </td>
                    <td className="py-2.5 text-right font-semibold text-fg">{v.acceptedTenantCount}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>

      {/* Tenant Compliance Report */}
      <Card className="space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div>
            <h2 className="text-ds-base font-semibold text-fg">
              {isEn ? 'Tenant Consent Compliance Report' : 'Báo cáo tuân thủ đồng ý theo trung tâm'}
            </h2>
            <p className="text-ds-xs text-fg-secondary">
              {isEn
                ? `${pendingCount} pending consent(s) across active legal documents.`
                : `Còn ${pendingCount} lượt trung tâm chưa đồng ý phiên bản mới nhất.`}
            </p>
          </div>
          <div className="w-48">
            <Select
              aria-label={isEn ? 'Filter compliance status' : 'Lọc trạng thái tuân thủ'}
              value={complianceFilter}
              onValueChange={(v) => setComplianceFilter(v as 'all' | 'pending' | 'accepted')}
              options={[
                { value: 'all', label: isEn ? 'All rows' : 'Tất cả' },
                { value: 'pending', label: isEn ? 'Pending consent' : 'Chưa đồng ý' },
                { value: 'accepted', label: isEn ? 'Accepted' : 'Đã đồng ý' },
              ]}
            />
          </div>
        </div>

        {complianceQuery.isLoading ? (
          <Skeleton className="h-24 w-full" />
        ) : filteredCompliance.length === 0 ? (
          <EmptyState
            title={isEn ? 'No matching compliance rows' : 'Không có dữ liệu phù hợp'}
            description={
              isEn
                ? 'Publish an active legal document version or adjust the filter above.'
                : 'Phát hành ít nhất một tài liệu đang hiệu lực hoặc đổi bộ lọc ở trên.'
            }
          />
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-ds-sm">
              <thead>
                <tr className="border-b border-border text-ds-xs text-fg-secondary">
                  <th className="py-2 pr-3">{isEn ? 'Organization' : 'Trung tâm'}</th>
                  <th className="py-2 pr-3">{isEn ? 'Document' : 'Tài liệu'}</th>
                  <th className="py-2 pr-3">{isEn ? 'Latest Version' : 'Phiên bản mới nhất'}</th>
                  <th className="py-2 pr-3">{isEn ? 'Status' : 'Trạng thái'}</th>
                  <th className="py-2">{isEn ? 'Accepted By / At' : 'Người & Thời điểm đồng ý'}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {filteredCompliance.map((row) => (
                  <tr key={`${row.tenantId}-${row.docType}`}>
                    <td className="py-2.5 pr-3">
                      <Link
                        to={to(`/platform/tenants/${row.tenantId}`)}
                        className="font-medium text-fg hover:text-accent hover:underline"
                      >
                        {row.tenantName}
                      </Link>
                      <div className="text-ds-xs font-mono text-fg-secondary">/t/{row.tenantSlug}</div>
                    </td>
                    <td className="py-2.5 pr-3 text-fg">{row.docType}</td>
                    <td className="py-2.5 pr-3 font-mono text-ds-xs text-fg">{row.latestVersion}</td>
                    <td className="py-2.5 pr-3">
                      {row.hasAcceptedLatest ? (
                        <span className="inline-flex items-center gap-1 text-ds-xs font-medium text-success">
                          <CheckCircle2 className="h-3.5 w-3.5" aria-hidden="true" />
                          {isEn ? 'Accepted' : 'Đã đồng ý'}
                        </span>
                      ) : (
                        <span className="inline-flex items-center gap-1 text-ds-xs font-medium text-warning">
                          <XCircle className="h-3.5 w-3.5" aria-hidden="true" />
                          {isEn ? 'Pending' : 'Chưa đồng ý'}
                        </span>
                      )}
                    </td>
                    <td className="py-2.5 text-ds-xs text-fg-secondary">
                      {row.hasAcceptedLatest
                        ? `${row.acceptedByEmail ?? '-'} · ${formatDateTime(row.acceptedAt)}`
                        : '-'}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>

      {/* Publish New Version Dialog */}
      <Dialog
        open={publishOpen}
        onOpenChange={setPublishOpen}
        title={isEn ? 'Publish Legal Document Version' : 'Phát hành phiên bản tài liệu pháp lý'}
        description={
          isEn
            ? 'Publishing a new version automatically archives previous active versions of the same document type.'
            : 'Phát hành phiên bản mới sẽ tự động lưu trữ phiên bản đang hiệu lực trước đó của cùng loại tài liệu.'
        }
      >
        <form onSubmit={handlePublish} className="space-y-4">
          <Select
            label={isEn ? 'Document Type' : 'Loại tài liệu'}
            value={docType}
            onValueChange={(v) => setDocType(v as LegalDocType)}
            options={DOC_TYPES.map((t) => ({ value: t, label: t }))}
          />
          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              label={isEn ? 'Version' : 'Số phiên bản'}
              value={version}
              onChange={(e) => setVersion(e.target.value)}
              required
              placeholder="2026.1"
            />
            <Input
              label={isEn ? 'Effective Date' : 'Ngày hiệu lực'}
              type="date"
              value={effectiveDate}
              onChange={(e) => setEffectiveDate(e.target.value)}
              required
            />
          </div>
          <Textarea
            label={isEn ? 'Change Summary' : 'Tóm tắt thay đổi'}
            value={summary}
            onChange={(e) => setSummary(e.target.value)}
            required
            rows={3}
            placeholder={isEn ? 'Key clauses updated for Decree 13/2023 compliance...' : 'Các điều khoản cập nhật theo Nghị định 13/2023...'}
          />
          <label className="flex items-center gap-2 text-ds-sm text-fg cursor-pointer">
            <input
              type="checkbox"
              checked={requiresReconsent}
              onChange={(e) => setRequiresReconsent(e.target.checked)}
              className="h-4 w-4 rounded border-border"
            />
            <span>
              {isEn
                ? 'Require tenant Admins to re-accept this major version'
                : 'Yêu cầu Admin trung tâm đồng ý lại phiên bản quan trọng này'}
            </span>
          </label>
          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={() => setPublishOpen(false)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" loading={publishMutation.isPending}>
              {isEn ? 'Publish' : 'Phát hành'}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
