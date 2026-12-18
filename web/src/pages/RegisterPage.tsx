import { AlertCircle, CheckCircle2, GraduationCap } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router-dom';
import { MaintenanceAuthGate, MaintenanceBanner, useActiveMaintenance } from '../components/MaintenanceBanner';
import { Button, Card, Input, Select } from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage, resolveTenantSlugFromLocation } from '../lib/api';

interface PublicTenantInfo {
  id: string;
  slug: string;
  name: string;
  status: string;
  logoUrl?: string | null;
  accentColor?: string | null;
  allowSelfRegistration: boolean;
}

export function RegisterPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();
  const { tenantSlug: routeSlug } = useParams<{ tenantSlug?: string }>();
  const slug = routeSlug?.toLowerCase() || resolveTenantSlugFromLocation();
  const [bypassMaintenanceGate, setBypassMaintenanceGate] = useState(false);
  const activeMaintenance = useActiveMaintenance();

  const tenantQuery = useQuery({
    queryKey: ['public-tenant', slug],
    queryFn: async () => (await api.get<PublicTenantInfo>(`/tenants/public/${slug}`)).data,
  });

  const [fullName, setFullName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [role, setRole] = useState('Student');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<{ message: string; verificationLink?: string | null } | null>(null);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setLoading(true);
    try {
      const { data } = await api.post<{ message: string; verificationLink?: string | null }>(
        '/registration/register',
        {
          email: email.trim(),
          fullName: fullName.trim(),
          password,
          role,
          tenantSlug: slug,
          publicBaseUrl: window.location.origin,
        },
        { headers: { 'X-Tenant-Slug': slug } }
      );
      setResult(data);
    } catch (err) {
      setError(extractErrorMessage(err));
    } finally {
      setLoading(false);
    }
  }

  const tenant = tenantQuery.data;

  return (
    <div className="min-h-screen flex items-center justify-center bg-surface/50 p-4 text-fg">
      <Card padding="lg" className="w-full max-w-[440px]">
        <div className="flex flex-col items-center text-center">
          <span className="flex h-11 w-11 items-center justify-center rounded-xl bg-primary text-primary-fg">
            <GraduationCap className="h-5 w-5" aria-hidden="true" />
          </span>
          <h1 className="mt-4 text-ds-xl font-semibold text-fg">
            {isEn ? 'Create Account' : 'Đăng ký tài khoản'}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {tenant ? tenant.name : slug}
          </p>
        </div>

        {activeMaintenance && !bypassMaintenanceGate ? (
          <MaintenanceAuthGate
            maintenance={activeMaintenance}
            continueLabel={isEn ? 'Continue to Register' : 'Tiếp tục đăng ký'}
            noteVi="Chức năng đăng ký tài khoản có thể tạm gián đoạn trong lúc hệ thống bảo trì."
            noteEn="Account registration may be temporarily unavailable while maintenance is in progress."
            onContinue={() => setBypassMaintenanceGate(true)}
          />
        ) : tenant && !tenant.allowSelfRegistration ? (
          <div className="mt-6 rounded-control bg-surface p-4 text-center text-ds-sm text-fg-secondary">
            {isEn
              ? 'Self-registration is currently disabled for this organization. Please ask your administrator for an invitation.'
              : 'Trung tâm hiện chưa mở tự đăng ký. Vui lòng liên hệ quản trị viên để nhận thư mời.'}
          </div>
        ) : result ? (
          <div className="mt-6 space-y-3 rounded-control border border-success/40 bg-success-bg/30 p-4 text-ds-sm">
            <p className="font-semibold text-fg flex items-center gap-2">
              <CheckCircle2 className="h-4 w-4 text-success shrink-0" />
              {isEn ? 'Check your email' : 'Kiểm tra email của bạn'}
            </p>
            <p className="text-fg-secondary">{result.message}</p>
            {result.verificationLink && (
              <p className="text-ds-xs font-mono break-all text-info">
                <a href={result.verificationLink} className="hover:underline">
                  {result.verificationLink}
                </a>
              </p>
            )}
          </div>
        ) : (
          <>
            <div className="mt-4">
              <MaintenanceBanner variant="card" />
            </div>
            <form onSubmit={handleSubmit} className="mt-4 space-y-4">
            <Input
              label={isEn ? 'Full name' : 'Họ và tên'}
              required
              value={fullName}
              onChange={(e) => setFullName(e.target.value)}
            />
            <Input
              label="Email"
              type="email"
              required
              value={email}
              onChange={(e) => setEmail(e.target.value)}
            />
            <Input
              label={isEn ? 'Password' : 'Mật khẩu'}
              type="password"
              required
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              hint={isEn ? 'Min 8 chars, upper, lower & digit' : 'Tối thiểu 8 ký tự, gồm chữ hoa, thường và số'}
            />
            <Select
              label={isEn ? 'Role' : 'Vai trò'}
              value={role}
              onValueChange={setRole}
              options={[
                { value: 'Student', label: isEn ? 'Student' : 'Học viên' },
                { value: 'Parent', label: isEn ? 'Parent' : 'Phụ huynh' },
              ]}
            />

            {error && (
              <div role="alert" className="rounded-control bg-danger-bg px-3.5 py-2.5 text-ds-sm text-danger flex items-start gap-2">
                <AlertCircle className="h-4 w-4 mt-0.5 shrink-0" />
                <span>{error}</span>
              </div>
            )}

            <Button type="submit" className="w-full" loading={loading}>
              {isEn ? 'Register' : 'Đăng ký'}
            </Button>
          </form>
          </>
        )}

        <div className="mt-4 text-center">
          <Link to={to('/login')} className="text-ds-sm text-info hover:underline">
            {isEn ? 'Already have an account? Sign in' : 'Đã có tài khoản? Đăng nhập'}
          </Link>
        </div>
      </Card>
    </div>
  );
}
