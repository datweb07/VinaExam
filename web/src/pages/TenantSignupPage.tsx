import { AlertCircle, CheckCircle2, Moon, Sun } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { MaintenanceAuthGate, MaintenanceBanner, useActiveMaintenance } from '../components/MaintenanceBanner';
import { Button, Card, IconButton, Input, Select } from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { useAction } from '../features/center/shared';
import { api, extractErrorMessage } from '../lib/api';
import { cn } from '../lib/cn';
import { useTheme } from '../lib/theme';

export function TenantSignupPage() {
  const { locale, to, switchLocale } = useLocale();
  const { resolvedTheme, toggleTheme } = useTheme();
  const { t } = useTranslation();
  const isEn = locale === 'en';

  const [centerName, setCenterName] = useState('');
  const [organizationType, setOrganizationType] = useState('LanguageCenter');
  const [expectedStudents, setExpectedStudents] = useState('100');
  const [province, setProvince] = useState('');
  const [website, setWebsite] = useState('');
  const [desiredSlug, setDesiredSlug] = useState('');
  const [representativeName, setRepresentativeName] = useState('');
  const [representativeEmail, setRepresentativeEmail] = useState('');
  const [representativePhone, setRepresentativePhone] = useState('');
  const [notes, setNotes] = useState('');
  const [acceptedTerms, setAcceptedTerms] = useState(false);
  const [honeypot, setHoneypot] = useState('');
  const [bypassMaintenanceGate, setBypassMaintenanceGate] = useState(false);
  const activeMaintenance = useActiveMaintenance();

  const resend = useAction(
    () => api.post('/signup/resend-verification', { referenceCode: result?.referenceCode, email: representativeEmail.trim(), publicBaseUrl: window.location.origin }),
    { success: t('center.emailResent') }
  );
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<{ referenceCode: string; message: string; verificationLink?: string | null } | null>(null);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    if (!acceptedTerms) {
      setError(isEn ? 'Please accept the Terms of Service and Privacy Policy.' : 'Vui lòng đồng ý Điều khoản & Chính sách quyền riêng tư.');
      return;
    }

    setError(null);
    setLoading(true);
    try {
      const { data } = await api.post<{ referenceCode: string; message: string; verificationLink?: string | null }>(
        '/signup',
        {
          centerName: centerName.trim(),
          organizationType,
          expectedStudents: Number(expectedStudents) || 100,
          province: province.trim(),
          website: website.trim() || null,
          desiredSlug: desiredSlug.trim().toLowerCase(),
          representativeName: representativeName.trim(),
          representativeEmail: representativeEmail.trim(),
          representativePhone: representativePhone.trim(),
          notes: notes.trim() || null,
          acceptedTerms: true,
          termsVersion: 'v1.0',
          preferredLocale: locale,
          honeypot: honeypot || null,
          publicBaseUrl: window.location.origin,
        }
      );
      setResult(data);
    } catch (err) {
      setError(extractErrorMessage(err));
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="min-h-screen flex flex-col bg-surface/50 text-fg">
      <header className="flex items-center justify-between px-4 py-3 sm:px-6">
        <Link to={to('/login')} className="text-ds-sm font-medium text-info hover:underline">
          ← {isEn ? 'Back to Sign In' : 'Quay lại Đăng nhập'}
        </Link>
        <div className="flex items-center gap-2">
          <div className="inline-flex items-center rounded-pill border border-border bg-bg p-0.5 text-ds-xs">
            {(['vi', 'en'] as const).map((code) => (
              <button
                key={code}
                type="button"
                onClick={() => switchLocale(code)}
                className={cn(
                  'rounded-pill px-2.5 py-1 font-medium uppercase transition-colors',
                  locale === code ? 'bg-primary text-primary-fg' : 'text-fg-secondary hover:text-fg'
                )}
              >
                {code}
              </button>
            ))}
          </div>
          <IconButton
            aria-label={resolvedTheme === 'dark' ? t('common.lightMode') : t('common.darkMode')}
            variant="bordered"
            onClick={toggleTheme}
          >
            {resolvedTheme === 'dark' ? <Sun className="h-4 w-4" /> : <Moon className="h-4 w-4" />}
          </IconButton>
        </div>
      </header>

      <main className="flex-1 flex items-center justify-center p-4">
        <Card padding="lg" className="w-full max-w-2xl">
          <div className="flex flex-col items-center text-center">
            <img src="/logo/logo-2-icon.png" alt="VinaExam" width="44" height="44" className="h-11 w-11 rounded-xl object-contain p-1" />
            <h1 className="mt-4 text-ds-xl font-semibold text-fg">
              {isEn ? 'Register Your Center / School' : 'Đăng ký Trung tâm / Trường học mới'}
            </h1>
            <p className="mt-1 text-ds-sm text-fg-secondary">
              {isEn
                ? 'Launch an isolated VinaExam workspace for your organization. No password needed until approved.'
                : 'Khởi tạo không gian VinaExam độc lập cho trung tâm của bạn. Bạn sẽ đặt mật khẩu qua thư mời sau khi được duyệt.'}
            </p>
          </div>

          {activeMaintenance && !bypassMaintenanceGate ? (
            <MaintenanceAuthGate
              maintenance={activeMaintenance}
              continueLabel={isEn ? 'Continue to Sign Up' : 'Tiếp tục đăng ký'}
              noteVi="Chức năng đăng ký trung tâm mới có thể tạm gián đoạn trong lúc hệ thống bảo trì."
              noteEn="New organization signup may be temporarily unavailable while maintenance is in progress."
              onContinue={() => setBypassMaintenanceGate(true)}
            />
          ) : result ? (
            <div className="mt-6 space-y-3 rounded-control border border-success/40 bg-success-bg/30 p-5 text-ds-sm">
              <p className="font-semibold text-fg flex items-center gap-2">
                <CheckCircle2 className="h-4 w-4 text-success shrink-0" />
                {isEn ? 'Verification Email Sent!' : 'Đã gửi email xác thực!'} ({result.referenceCode})
              </p>
              <p className="text-fg-secondary">{result.message}</p>
              <Button type="button" size="sm" variant="secondary" loading={resend.isPending} onClick={() => resend.mutate()}>{t('center.resendEmail')}</Button>
              {result.verificationLink && (
                <div className="pt-2">
                  <p className="text-ds-xs text-fg-secondary mb-1">
                    {isEn ? 'Quick dev verification link:' : 'Link xác thực nhanh (Dev/Demo):'}
                  </p>
                  <a href={result.verificationLink} className="text-ds-xs font-mono text-info break-all hover:underline">
                    {result.verificationLink}
                  </a>
                </div>
              )}
            </div>
          ) : (
            <>
              <div className="mt-4">
                <MaintenanceBanner variant="card" />
              </div>
              <form onSubmit={handleSubmit} className="mt-4 space-y-4">
              {/* Hidden honeypot field to catch bots */}
              <input
                type="text"
                name="company_fax"
                tabIndex={-1}
                autoComplete="off"
                value={honeypot}
                onChange={(e) => setHoneypot(e.target.value)}
                className="hidden"
                aria-hidden="true"
              />

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                <Input
                  label={isEn ? 'Center / School Name' : 'Tên trung tâm / trường'}
                  required
                  value={centerName}
                  onChange={(e) => setCenterName(e.target.value)}
                  placeholder="Bright Future Academy"
                />
                <Select
                  label={isEn ? 'Organization Type' : 'Loại hình'}
                  value={organizationType}
                  onValueChange={setOrganizationType}
                  options={[
                    { value: 'LanguageCenter', label: isEn ? 'Language Center' : 'Trung tâm ngoại ngữ' },
                    { value: 'TutoringCenter', label: isEn ? 'Tutoring Center' : 'Trung tâm gia sư / luyện thi' },
                    { value: 'School', label: isEn ? 'School / University' : 'Trường học' },
                    { value: 'Other', label: isEn ? 'Other' : 'Khác' },
                  ]}
                />
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
                <Input
                  label={isEn ? 'Desired Slug' : 'Mã trung tâm (slug)'}
                  required
                  value={desiredSlug}
                  onChange={(e) => setDesiredSlug(e.target.value.toLowerCase().replace(/[^a-z0-9-]/g, ''))}
                  placeholder="bright-future"
                  hint={`/t/${desiredSlug || 'your-slug'}`}
                />
                <Input
                  label={isEn ? 'Expected Students' : 'Quy mô (số học viên)'}
                  type="number"
                  min={1}
                  required
                  value={expectedStudents}
                  onChange={(e) => setExpectedStudents(e.target.value)}
                />
                <Input
                  label={isEn ? 'Province / City' : 'Tỉnh / Thành phố'}
                  required
                  value={province}
                  onChange={(e) => setProvince(e.target.value)}
                  placeholder="TP. Hồ Chí Minh"
                />
              </div>

              <Input
                label={isEn ? 'Website (optional)' : 'Website (tùy chọn)'}
                value={website}
                onChange={(e) => setWebsite(e.target.value)}
                placeholder="https://..."
              />

              <div className="border-t border-border pt-4 grid grid-cols-1 sm:grid-cols-3 gap-4">
                <Input
                  label={isEn ? 'Representative Full Name' : 'Họ tên người đại diện'}
                  required
                  value={representativeName}
                  onChange={(e) => setRepresentativeName(e.target.value)}
                />
                <Input
                  label={isEn ? 'Work Email (First Admin)' : 'Email đại diện (Admin đầu tiên)'}
                  type="email"
                  required
                  value={representativeEmail}
                  onChange={(e) => setRepresentativeEmail(e.target.value)}
                />
                <Input
                  label={isEn ? 'Phone Number' : 'Số điện thoại'}
                  required
                  value={representativePhone}
                  onChange={(e) => setRepresentativePhone(e.target.value)}
                />
              </div>

              <Input
                label={isEn ? 'Notes / Reason (optional)' : 'Ghi chú / Nhu cầu sử dụng (tùy chọn)'}
                value={notes}
                onChange={(e) => setNotes(e.target.value)}
              />

              <label className="flex items-start gap-2.5 text-ds-xs text-fg-secondary cursor-pointer">
                <input
                  type="checkbox"
                  checked={acceptedTerms}
                  onChange={(e) => setAcceptedTerms(e.target.checked)}
                  className="mt-0.5"
                />
                <span>
                  {isEn ? (
                    <>
                      I agree to the{' '}
                      <Link to={to('/terms')} target="_blank" className="text-info hover:underline">
                        Terms of Service
                      </Link>
                      ,{' '}
                      <Link to={to('/privacy')} target="_blank" className="text-info hover:underline">
                        Privacy Policy
                      </Link>
                      , and{' '}
                      <Link to={to('/dpa')} target="_blank" className="text-info hover:underline">
                        DPA
                      </Link>{' '}
                      (v1.0).
                    </>
                  ) : (
                    <>
                      Tôi đồng ý với{' '}
                      <Link to={to('/terms')} target="_blank" className="text-info hover:underline">
                        Điều khoản sử dụng
                      </Link>
                      ,{' '}
                      <Link to={to('/privacy')} target="_blank" className="text-info hover:underline">
                        Chính sách bảo mật
                      </Link>{' '}
                      và{' '}
                      <Link to={to('/dpa')} target="_blank" className="text-info hover:underline">
                        Thỏa thuận xử lý dữ liệu (DPA)
                      </Link>{' '}
                      (v1.0).
                    </>
                  )}
                </span>
              </label>

              {error && (
                <div role="alert" className="rounded-control bg-danger-bg px-3.5 py-2.5 text-ds-sm text-danger flex items-start gap-2">
                  <AlertCircle className="h-4 w-4 mt-0.5 shrink-0" />
                  <span>{error}</span>
                </div>
              )}

              <Button type="submit" className="w-full" loading={loading}>
                {isEn ? 'Submit Organization Application' : 'Gửi đăng ký trung tâm'}
              </Button>
            </form>
            </>
          )}
        </Card>
      </main>
    </div>
  );
}
