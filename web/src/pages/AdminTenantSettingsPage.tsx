import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, CheckCircle2, Copy, CreditCard, Palette, Save } from 'lucide-react';
import { FormEvent, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, Input, Select, Tabs, useToast } from '../components/ui';
import { api, extractErrorMessage } from '../lib/api';
import { applyTenantAccentColor, evaluateAccentContrast } from '../lib/tenantBranding';

interface TenantSettings {
  id: string;
  name: string;
  slug: string;
  logoUrl?: string | null;
  accentColor?: string | null;
  timezone: string;
  defaultLocale: string;
  contactEmail?: string | null;
  contactPhone?: string | null;
  fromName?: string | null;
  vietQrBankCode?: string | null;
  vietQrAccountNumber?: string | null;
  vietQrAccountName?: string | null;
  vietQrTemplate?: string | null;
  hasSePayApiKey: boolean;
}

export function AdminTenantSettingsPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [name, setName] = useState('');
  const [logoUrl, setLogoUrl] = useState('');
  const [accentColor, setAccentColor] = useState('#1a73e8');
  const [timezone, setTimezone] = useState('Asia/Ho_Chi_Minh');
  const [defaultLocale, setDefaultLocale] = useState('vi');
  const [contactEmail, setContactEmail] = useState('');
  const [contactPhone, setContactPhone] = useState('');
  const [fromName, setFromName] = useState('');

  const [bankCode, setBankCode] = useState('MB');
  const [accountNumber, setAccountNumber] = useState('');
  const [accountName, setAccountName] = useState('');
  const [qrTemplate, setQrTemplate] = useState('compact2');
  const [sePayApiKey, setSePayApiKey] = useState('');

  const settingsQuery = useQuery({
    queryKey: ['tenant-settings'],
    queryFn: async () => (await api.get<TenantSettings>('/tenants/settings')).data,
  });

  useEffect(() => {
    const s = settingsQuery.data;
    if (!s) return;
    setName(s.name);
    setLogoUrl(s.logoUrl ?? '');
    setAccentColor(s.accentColor || '#1a73e8');
    setTimezone(s.timezone);
    setDefaultLocale(s.defaultLocale);
    setContactEmail(s.contactEmail ?? '');
    setContactPhone(s.contactPhone ?? '');
    setFromName(s.fromName ?? '');
    setBankCode(s.vietQrBankCode ?? 'MB');
    setAccountNumber(s.vietQrAccountNumber ?? '');
    setAccountName(s.vietQrAccountName ?? '');
    setQrTemplate(s.vietQrTemplate ?? 'compact2');
  }, [settingsQuery.data]);

  const contrast = evaluateAccentContrast(accentColor);

  const brandingMutation = useMutation({
    mutationFn: async () =>
      (await api.put<TenantSettings>('/tenants/settings/branding', {
        name: name.trim(),
        logoUrl: logoUrl.trim() || null,
        accentColor: accentColor.trim() || null,
        timezone: timezone.trim(),
        defaultLocale,
        contactEmail: contactEmail.trim() || null,
        contactPhone: contactPhone.trim() || null,
        fromName: fromName.trim() || null,
      })).data,
    onSuccess: (updated) => {
      applyTenantAccentColor(updated.accentColor);
      void queryClient.invalidateQueries({ queryKey: ['tenant-settings'] });
      void queryClient.invalidateQueries({ queryKey: ['public-tenant', updated.slug] });
      toast({ tone: 'success', title: isEn ? 'Branding updated.' : 'Đã lưu cấu hình thương hiệu.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const paymentMutation = useMutation({
    mutationFn: async () =>
      (await api.put<TenantSettings>('/tenants/settings/payment', {
        vietQrBankCode: bankCode.trim() || null,
        vietQrAccountNumber: accountNumber.trim() || null,
        vietQrAccountName: accountName.trim() || null,
        vietQrTemplate: qrTemplate.trim() || 'compact2',
        sePayApiKey: sePayApiKey.trim() || null,
      })).data,
    onSuccess: () => {
      setSePayApiKey('');
      void queryClient.invalidateQueries({ queryKey: ['tenant-settings'] });
      toast({ tone: 'success', title: isEn ? 'Payment settings saved (secret encrypted).' : 'Đã lưu cấu hình thanh toán (khóa đã được mã hóa).' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const slug = settingsQuery.data?.slug ?? 'default';
  const webhookUrl = `${window.location.origin}/api/v1/webhooks/sepay/${slug}`;

  function handleSaveBranding(e: FormEvent) {
    e.preventDefault();
    brandingMutation.mutate();
  }

  function handleSavePayment(e: FormEvent) {
    e.preventDefault();
    paymentMutation.mutate();
  }

  const brandingTab = (
    <Card className="max-w-2xl">
      <form onSubmit={handleSaveBranding} className="space-y-4">
        <Input
          label={isEn ? 'Organization Name' : 'Tên trung tâm / trường'}
          required
          value={name}
          onChange={(e) => setName(e.target.value)}
        />
        <Input
          label={isEn ? 'Logo URL' : 'Đường dẫn Logo (URL)'}
          value={logoUrl}
          onChange={(e) => setLogoUrl(e.target.value)}
          placeholder="https://..."
        />
        {logoUrl.trim() && (
          <div className="flex items-center gap-3 rounded-control border border-border bg-surface p-3">
            <img src={logoUrl} alt="Logo preview" className="h-10 max-w-[160px] object-contain" />
            <span className="text-ds-xs text-fg-secondary">{isEn ? 'Logo preview' : 'Xem trước logo'}</span>
          </div>
        )}

        <div className="space-y-2">
          <label className="block text-ds-sm font-medium text-fg">
            {isEn ? 'Accent Color (hex)' : 'Màu nhấn thương hiệu (hex)'}
          </label>
          <div className="flex items-center gap-3">
            <input
              type="color"
              value={contrast.validHex ? accentColor : '#1a73e8'}
              onChange={(e) => setAccentColor(e.target.value)}
              className="h-10 w-12 cursor-pointer rounded-control border border-border bg-bg p-1"
            />
            <Input value={accentColor} onChange={(e) => setAccentColor(e.target.value)} placeholder="#1a73e8" />
          </div>
          {contrast.validHex && (
            <div className="flex flex-wrap items-center gap-2 text-ds-xs">
              <Badge tone={contrast.passesLightAA ? 'success' : 'warning'}>
                {contrast.passesLightAA ? <CheckCircle2 className="h-3 w-3 mr-1 inline" /> : <AlertTriangle className="h-3 w-3 mr-1 inline" />}
                Light AA: {contrast.onLightBg}:1
              </Badge>
              <Badge tone={contrast.passesDarkAA ? 'success' : 'warning'}>
                {contrast.passesDarkAA ? <CheckCircle2 className="h-3 w-3 mr-1 inline" /> : <AlertTriangle className="h-3 w-3 mr-1 inline" />}
                Dark AA: {contrast.onDarkBg}:1
              </Badge>
              {(!contrast.passesLightAA || !contrast.passesDarkAA) && (
                <span className="text-warning">
                  {isEn
                    ? 'Contrast below WCAG AA (4.5:1) on one of the themes; consider a mid-tone color.'
                    : 'Độ tương phản thấp hơn chuẩn WCAG AA (4.5:1) ở 1 trong 2 giao diện sáng/tối.'}
                </span>
              )}
            </div>
          )}
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
          <Select
            label={isEn ? 'Default Language' : 'Ngôn ngữ mặc định'}
            value={defaultLocale}
            onValueChange={setDefaultLocale}
            options={[
              { value: 'vi', label: 'Tiếng Việt (vi)' },
              { value: 'en', label: 'English (en)' },
            ]}
          />
          <Input
            label={isEn ? 'Timezone' : 'Múi giờ'}
            value={timezone}
            onChange={(e) => setTimezone(e.target.value)}
            placeholder="Asia/Ho_Chi_Minh"
          />
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
          <Input
            label={isEn ? 'Contact Email' : 'Email liên hệ'}
            type="email"
            value={contactEmail}
            onChange={(e) => setContactEmail(e.target.value)}
          />
          <Input
            label={isEn ? 'Contact Phone' : 'Số điện thoại'}
            value={contactPhone}
            onChange={(e) => setContactPhone(e.target.value)}
          />
        </div>

        <Input
          label={isEn ? 'Email Sender Name (FromName)' : 'Tên người gửi Email (FromName)'}
          value={fromName}
          onChange={(e) => setFromName(e.target.value)}
          placeholder="Sunshine English Academy"
        />

        <Button type="submit" loading={brandingMutation.isPending} leftIcon={<Save className="h-4 w-4" />}>
          {isEn ? 'Save Branding' : 'Lưu thương hiệu'}
        </Button>
      </form>
    </Card>
  );

  const paymentTab = (
    <Card className="max-w-2xl space-y-5">
      <div className="rounded-control border border-border bg-surface p-3.5 space-y-1.5">
        <div className="flex items-center justify-between gap-2">
          <span className="text-ds-xs font-semibold text-fg">
            {isEn ? 'Dedicated SePay Webhook URL' : 'URL Webhook SePay riêng cho trung tâm'}
          </span>
          <Button
            size="sm"
            variant="secondary"
            leftIcon={<Copy className="h-3.5 w-3.5" />}
            onClick={() => {
              navigator.clipboard.writeText(webhookUrl);
              toast({ tone: 'success', title: isEn ? 'Copied webhook URL.' : 'Đã sao chép URL webhook.' });
            }}
          >
            {isEn ? 'Copy' : 'Sao chép'}
          </Button>
        </div>
        <p className="text-ds-xs font-mono text-fg-secondary break-all">{webhookUrl}</p>
      </div>

      <form onSubmit={handleSavePayment} className="space-y-4">
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
          <Input
            label={isEn ? 'VietQR Bank Code' : 'Mã ngân hàng (VietQR)'}
            value={bankCode}
            onChange={(e) => setBankCode(e.target.value.toUpperCase())}
            placeholder="MB, VCB, TCB, ACB..."
          />
          <Input
            label={isEn ? 'Account Number' : 'Số tài khoản nhận tiền'}
            value={accountNumber}
            onChange={(e) => setAccountNumber(e.target.value)}
            placeholder="0123456789"
          />
        </div>
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
          <Input
            label={isEn ? 'Account Holder Name' : 'Tên chủ tài khoản'}
            value={accountName}
            onChange={(e) => setAccountName(e.target.value)}
            placeholder="CONG TY TNHH GIAO DUC..."
          />
          <Input
            label={isEn ? 'QR Template' : 'Mẫu QR'}
            value={qrTemplate}
            onChange={(e) => setQrTemplate(e.target.value)}
            placeholder="compact2"
          />
        </div>

        <div className="space-y-1.5">
          <div className="flex items-center justify-between">
            <span className="text-ds-sm font-medium text-fg">SePay API Key</span>
            {settingsQuery.data?.hasSePayApiKey && (
              <Badge tone="success">{isEn ? 'Configured (encrypted)' : 'Đã cấu hình (mã hóa)'}</Badge>
            )}
          </div>
          <Input
            type="password"
            value={sePayApiKey}
            onChange={(e) => setSePayApiKey(e.target.value)}
            placeholder={
              settingsQuery.data?.hasSePayApiKey
                ? (isEn ? 'Leave blank to keep existing key' : 'Để trống nếu giữ nguyên khóa hiện tại')
                : 'Enter SePay Apikey secret'
            }
          />
        </div>

        <Button type="submit" loading={paymentMutation.isPending} leftIcon={<CreditCard className="h-4 w-4" />}>
          {isEn ? 'Save Payment Config' : 'Lưu cấu hình thanh toán'}
        </Button>
      </form>
    </Card>
  );

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-ds-xl font-semibold text-fg flex items-center gap-2">
          <Palette className="h-5 w-5" />
          {isEn ? 'Organization Branding & Payment' : 'Thương hiệu & Thanh toán Trung tâm'}
        </h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">
          {isEn
            ? 'Customize your center logo, accent color (with automatic WCAG AA checks), and dedicated VietQR/SePay credentials.'
            : 'Tùy chỉnh logo, màu nhấn (tự kiểm tra độ tương phản WCAG AA) và tài khoản nhận học phí VietQR/SePay riêng.'}
        </p>
      </div>

      <Tabs
        defaultValue="branding"
        items={[
          { value: 'branding', label: isEn ? 'White-Label Branding' : 'Thương hiệu (White-Label)', content: brandingTab },
          { value: 'payment', label: isEn ? 'VietQR & SePay Payment' : 'Thanh toán VietQR & SePay', content: paymentTab },
        ]}
      />
    </div>
  );
}
