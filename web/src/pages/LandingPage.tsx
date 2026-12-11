import {
  ArrowRight,
  BookOpen,
  Check,
  ChevronDown,
  ClipboardCheck,
  GraduationCap,
  Mail,
  Menu,
  Moon,
  Phone,
  Sparkles,
  Sun,
} from 'lucide-react';
import { useQuery } from '@tanstack/react-query';
import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { OfficeMap } from '../components/OfficeMap';
import { defaultRouteForRole } from '../components/RoleGuard';
import { Badge, Button, Card, CardSkeleton, Drawer, DropdownMenu, IconButton } from '../components/ui';
import { formatPlanPrice, legalEntity, mergeLivePlans, type PublicPlanDto } from '../config/legalEntity';
import { useLocale } from '../i18n/useLocale';
import { api } from '../lib/api';
import { useAuth } from '../lib/auth';
import { cn } from '../lib/cn';
import { useTheme } from '../lib/theme';

export function LandingPage() {
  const { locale, to, switchLocale } = useLocale();
  const { resolvedTheme, toggleTheme } = useTheme();
  const { user } = useAuth();
  const isEn = locale === 'en';

  const [billingCycle, setBillingCycle] = useState<'monthly' | 'yearly'>('monthly');
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const [openFaq, setOpenFaq] = useState<number | null>(0);
  const [activeSection, setActiveSection] = useState<string>('features');

  const plansQuery = useQuery({
    queryKey: ['public-plans'],
    queryFn: async () => (await api.get<PublicPlanDto[]>('/plans')).data,
    staleTime: 5 * 60 * 1000,
    retry: 0,
  });

  const displayPlans = useMemo(() => mergeLivePlans(plansQuery.data), [plansQuery.data]);

  useEffect(() => {
    const ids = ['features', 'pricing', 'security', 'faq', 'contact'];
    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            setActiveSection(entry.target.id);
          }
        }
      },
      { rootMargin: '-30% 0px -60% 0px' }
    );
    for (const id of ids) {
      const el = document.getElementById(id);
      if (el) observer.observe(el);
    }
    return () => observer.disconnect();
  }, []);

  const examFeatures = isEn
    ? [
      'Matrix-based exam paper generator (Fisher-Yates seeded per attempt)',
      '7 question types: Single/Multi-choice, True/False, Fill-in-the-blank, Matching, Ordering, Essay',
      'Authoritative server-side timer & auto-submit worker with optimistic concurrency',
      'Weighted anti-cheat suspicion score, event timeline & Focus Mode',
      'Manual essay grading, audited grade appeals & Kelley 27% Item Analysis',
    ]
    : [
      'Sinh đề theo ma trận ngẫu nhiên có seed (chống quay cóp, mỗi học viên 1 đề)',
      '7 dạng câu hỏi: Trắc nghiệm đơn/nhiều đáp án, Đúng/Sai, Điền khuyết, Nối, Sắp xếp, Tự luận',
      'Đồng hồ đếm ngược chuẩn server + Worker tự nộp bài khi hết giờ, an toàn đồng thời',
      'Chấm điểm nghi ngờ chống gian lận theo trọng số, dòng thời gian sự kiện & Focus Mode',
      'Chấm tay tự luận, quy trình phúc khảo có kiểm toán & Item Analysis 27% Cao/Thấp',
    ];

  const lmsFeatures = isEn
    ? [
      'Course, classroom & class group management with automatic schedule conflict detection',
      'Class workspace: announcements, chapter materials, assignments & submissions',
      'Weighted Gradebook with CSV export & RFC 5545 iCal (.ics) calendar sync',
      'Waitlist management, attendance tracking & dedicated Parent Portal',
      'Append-only tuition ledger, installment plans, VietQR & dedicated SePay webhook',
      'Multi-tenant isolation, email invitations, bulk CSV onboarding & White-label branding',
    ]
    : [
      'Quản lý khóa học, phòng học, lớp & lịch học có kiểm tra trùng phòng/giáo viên tự động',
      'Không gian lớp học: thông báo, tài liệu theo chương, giao & nộp bài tập',
      'Sổ điểm tổng hợp theo trọng số (Gradebook), xuất CSV & đồng bộ lịch iCal (.ics)',
      'Danh sách chờ (Waitlist), điểm danh buổi học & Cổng phụ huynh theo dõi con',
      'Sổ cái học phí bất biến (Append-only Ledger), kế hoạch trả góp, VietQR & SePay riêng',
      'Đa trung tâm cô lập tuyệt đối, thư mời email, import CSV & White-label thương hiệu',
    ];

  const faqs = isEn
    ? [
      {
        q: 'How does the 7-day free trial work?',
        a: 'Every newly approved center receives 7 days of full access to all core Exam and LMS features with no credit card required.',
      },
      {
        q: 'What happens when my 7-day trial expires?',
        a: 'Operational access pauses (Locked state). Your Center Administrator can still sign in to upgrade to Pro/Max, export data, or contact support. Payment unlocks the workspace immediately.',
      },
      {
        q: 'How long is our data kept if an account is locked?',
        a: 'Locked tenant data is retained for 30 days with advance email reminders before permanent deletion or anonymization.',
      },
      {
        q: 'How do we pay for Pro or Max?',
        a: 'Select a plan inside your Admin billing page to generate a VietQR code and unique transfer reference. All official payments are settled in VND via bank transfer and confirmed automatically via SePay.',
      },
      {
        q: 'Can we cancel or request a refund?',
        a: 'There is no auto-debit or stored card. Because a full 7-day trial is provided beforehand, activated subscriptions are non-refundable except for duplicate transfers or verified billing errors.',
      },
      {
        q: 'How do we contact support?',
        a: `Email ${legalEntity.email} or call ${legalEntity.phone} during ${legalEntity.supportHours}.`,
      },
    ]
    : [
      {
        q: 'Gói dùng thử 7 ngày hoạt động như thế nào?',
        a: 'Mỗi trung tâm mới được duyệt sẽ nhận 7 ngày trải nghiệm đầy đủ toàn bộ tính năng Thi online, LMS và Sổ cái học phí mà không cần thẻ thanh toán.',
      },
      {
        q: 'Hết hạn dùng thử 7 ngày mà chưa nâng cấp thì sao?',
        a: 'Trung tâm sẽ chuyển sang trạng thái tạm khóa (Locked). Học viên/giáo viên tạm ngưng truy cập, nhưng Quản trị viên trung tâm vẫn đăng nhập được vào vùng hẹp để thanh toán nâng cấp, xuất dữ liệu hoặc liên hệ hỗ trợ. Thanh toán xong hệ thống mở khóa ngay.',
      },
      {
        q: 'Dữ liệu được lưu giữ bao lâu sau khi bị khóa?',
        a: 'Dữ liệu của trung tâm bị khóa được lưu giữ trong 30 ngày (kèm email cảnh báo trước khi xóa) trước khi xóa vĩnh viễn hoặc ẩn danh hóa.',
      },
      {
        q: 'Thanh toán gói Pro/Max như thế nào?',
        a: 'Quản trị viên chọn gói ngay trong hệ thống để nhận mã VietQR + mã thanh toán duy nhất. Mọi giao dịch đều thực hiện bằng VND qua chuyển khoản ngân hàng và kích hoạt tự động qua SePay.',
      },
      {
        q: 'Chính sách hủy và hoàn tiền ra sao?',
        a: 'Hệ thống không tự động trừ tiền định kỳ. Vì trung tâm đã có 7 ngày dùng thử đầy đủ trước khi trả phí, gói đã kích hoạt không hoàn tiền ngoại trừ trường hợp chuyển trùng hoặc lỗi tính phí.',
      },
      {
        q: 'Làm sao để liên hệ hỗ trợ kỹ thuật?',
        a: `Gửi email về ${legalEntity.email} hoặc gọi ${legalEntity.phone} trong khung giờ ${legalEntity.supportHours}.`,
      },
    ];

  const legalDropdownItems = [
    { label: isEn ? 'Terms of Service' : 'Điều khoản sử dụng', to: to('/terms') },
    { label: isEn ? 'Privacy Policy' : 'Chính sách bảo mật', to: to('/privacy') },
    { label: isEn ? 'Billing & Refunds' : 'Thanh toán & Hoàn tiền', to: to('/billing-terms') },
    { label: isEn ? 'Data Processing (DPA)' : 'Xử lý dữ liệu (DPA)', to: to('/dpa') },
    { label: isEn ? 'Cookie Policy' : 'Chính sách Cookie', to: to('/cookies') },
  ];

  return (
    <div className="min-h-screen bg-bg text-fg scroll-smooth">
      {/* Sticky Minimal Header */}
      <header className="sticky top-0 z-40 border-b border-border bg-bg/95 backdrop-blur-sm">
        <div className="mx-auto flex h-16 max-w-6xl items-center justify-between gap-4 px-4 sm:px-6">
          <Link to={to('/')} className="flex items-center gap-2.5 font-semibold text-fg">
            <span className="flex h-8 w-8 items-center justify-center rounded-lg bg-primary text-primary-fg">
              <GraduationCap className="h-4 w-4" aria-hidden="true" />
            </span>
            <span className="text-ds-base tracking-tight">VinaExam</span>
          </Link>

          {/* Desktop Navigation */}
          <nav className="hidden md:flex items-center gap-6 text-ds-sm">
            <a
              href="#features"
              className={cn(
                'transition-colors hover:text-fg',
                activeSection === 'features' ? 'font-semibold text-fg' : 'text-fg-secondary'
              )}
            >
              {isEn ? 'Features' : 'Tính năng'}
            </a>
            <a
              href="#pricing"
              className={cn(
                'transition-colors hover:text-fg',
                activeSection === 'pricing' ? 'font-semibold text-fg' : 'text-fg-secondary'
              )}
            >
              {isEn ? 'Pricing' : 'Gói dịch vụ'}
            </a>

            <DropdownMenu
              trigger={
                <button
                  type="button"
                  className="inline-flex items-center gap-1 text-ds-sm text-fg-secondary hover:text-fg transition-colors"
                >
                  <span>{isEn ? 'Legal' : 'Điều khoản'}</span>
                  <ChevronDown className="h-3.5 w-3.5" aria-hidden="true" />
                </button>
              }
              items={legalDropdownItems.map((item) => ({
                label: item.label,
                onSelect: () => {
                  window.location.href = item.to;
                },
              }))}
            />

            <a
              href="#contact"
              className={cn(
                'transition-colors hover:text-fg',
                activeSection === 'contact' ? 'font-semibold text-fg' : 'text-fg-secondary'
              )}
            >
              {isEn ? 'Contact' : 'Liên hệ'}
            </a>
          </nav>

          {/* Right Actions */}
          <div className="flex items-center gap-2">
            <div className="hidden sm:inline-flex items-center rounded-pill border border-border bg-bg p-0.5 text-ds-xs">
              {(['vi', 'en'] as const).map((code) => (
                <button
                  key={code}
                  type="button"
                  onClick={() => switchLocale(code)}
                  className={cn(
                    'rounded-pill px-2 py-0.5 font-medium uppercase transition-colors',
                    locale === code ? 'bg-primary text-primary-fg' : 'text-fg-secondary hover:text-fg'
                  )}
                >
                  {code}
                </button>
              ))}
            </div>

            <IconButton
              aria-label={resolvedTheme === 'dark' ? 'Switch to light mode' : 'Switch to dark mode'}
              variant="bordered"
              size="sm"
              onClick={toggleTheme}
            >
              {resolvedTheme === 'dark' ? <Sun className="h-4 w-4" /> : <Moon className="h-4 w-4" />}
            </IconButton>

            <div className="hidden sm:flex items-center gap-2">
              {user ? (
                <Link to={to(defaultRouteForRole(user.role))}>
                  <Button size="sm">{isEn ? 'Dashboard' : 'Vào ứng dụng'}</Button>
                </Link>
              ) : (
                <>
                  <Link to={to('/login')}>
                    <Button size="sm" variant="secondary">
                      {isEn ? 'Sign In' : 'Đăng nhập'}
                    </Button>
                  </Link>
                  <Link to={to('/signup')}>
                    <Button size="sm" variant="primary">
                      {isEn ? 'Sign Up' : 'Đăng ký'}
                    </Button>
                  </Link>
                </>
              )}
            </div>

            <IconButton
              aria-label="Open menu"
              variant="bordered"
              size="sm"
              className="md:hidden"
              onClick={() => setMobileMenuOpen(true)}
            >
              <Menu className="h-4 w-4" />
            </IconButton>
          </div>
        </div>
      </header>

      <Drawer
        open={mobileMenuOpen}
        onOpenChange={setMobileMenuOpen}
        title="VinaExam"
      >
        <div className="flex flex-col gap-3 text-ds-sm">
          <a href="#features" onClick={() => setMobileMenuOpen(false)} className="py-1.5 text-fg hover:text-info">
            {isEn ? 'Features' : 'Tính năng'}
          </a>
          <a href="#pricing" onClick={() => setMobileMenuOpen(false)} className="py-1.5 text-fg hover:text-info">
            {isEn ? 'Pricing' : 'Gói dịch vụ'}
          </a>
          <a href="#contact" onClick={() => setMobileMenuOpen(false)} className="py-1.5 text-fg hover:text-info">
            {isEn ? 'Contact' : 'Liên hệ'}
          </a>
          <div className="border-t border-border pt-3 space-y-2">
            {legalDropdownItems.map((item) => (
              <Link
                key={item.to}
                to={item.to}
                onClick={() => setMobileMenuOpen(false)}
                className="block text-ds-xs text-fg-secondary hover:text-fg"
              >
                {item.label}
              </Link>
            ))}
          </div>
          <div className="border-t border-border pt-3 flex flex-col gap-2">
            <Link to={to('/login')} onClick={() => setMobileMenuOpen(false)}>
              <Button variant="secondary" className="w-full">
                {isEn ? 'Sign In' : 'Đăng nhập'}
              </Button>
            </Link>
            <Link to={to('/signup')} onClick={() => setMobileMenuOpen(false)}>
              <Button variant="primary" className="w-full">
                {isEn ? 'Register Center' : 'Đăng ký trung tâm'}
              </Button>
            </Link>
          </div>
        </div>
      </Drawer>

      {/* 1. Hero Section */}
      <section className="mx-auto max-w-6xl px-4 pt-16 pb-16 sm:px-6 sm:pt-20">
        <div className="grid gap-12 lg:grid-cols-2 lg:items-center">
          <div className="space-y-6">
            {/* <div className="inline-flex items-center gap-2 rounded-pill bg-accent-bg px-3 py-1 text-ds-xs font-medium text-accent">
              <span className="h-1.5 w-1.5 rounded-full bg-accent-solid" aria-hidden="true" />
              {isEn ? 'Multi-Tenant B2B SaaS · Exam + LMS + VietQR' : 'SaaS Đa Trung Tâm · Khảo thí + LMS + VietQR'}
            </div> */}
            <h1 className="text-3xl sm:text-4xl lg:text-[42px] font-semibold leading-tight tracking-tight text-fg">
              {isEn ? (
                <>
                  Online Exams &amp; Center Management in{' '}
                  <span className="text-accent">One Isolated Workspace</span>
                </>
              ) : (
                <>
                  Thi trực tuyến an toàn &amp; Quản lý trung tâm trong{' '}
                  <span className="text-accent">một nền tảng duy nhất</span>
                </>
              )}
            </h1>
            <p className="text-ds-base text-fg-secondary leading-relaxed max-w-xl">
              {isEn
                ? 'Run concurrent matrix exams with anti-cheat telemetry, manage classes, weighted gradebooks, and reconcile tuition automatically via VietQR & SePay - isolated per center.'
                : 'Tổ chức kỳ thi theo ma trận có chống gian lận, quản lý lớp học, lịch dạy, sổ điểm Gradebook và đối soát học phí tự động bằng VietQR/SePay - cô lập dữ liệu tuyệt đối cho từng trung tâm.'}
            </p>
            <div className="flex flex-wrap items-center gap-3 pt-1">
              <Link to={to('/signup')}>
                <Button size="lg" variant="accent" rightIcon={<ArrowRight className="h-4 w-4" />}>
                  {isEn ? 'Start 7-Day Free Trial' : 'Dùng thử miễn phí 7 ngày'}
                </Button>
              </Link>
              <a href="#pricing">
                <Button size="lg" variant="secondary">
                  {isEn ? 'View Pricing' : 'Xem bảng giá'}
                </Button>
              </a>
            </div>
            {/* <p className="text-ds-xs text-fg-secondary">
              {isEn
                ? 'No credit card required · Full Exam + LMS + Tuition features during 7-day trial.'
                : 'Không cần thẻ thanh toán · Mở đầy đủ tính năng Exam, LMS & Học phí trong 7 ngày dùng thử.'}
            </p> */}
          </div>

          {/* Real Design-System UI Preview Card */}
          <Card padding="lg" className="space-y-4 bg-surface/40">
            <div className="flex items-center justify-between border-b border-border pb-3">
              <div className="flex items-center gap-2">
                <span className="h-2.5 w-2.5 rounded-full bg-danger/70" />
                <span className="h-2.5 w-2.5 rounded-full bg-warning/70" />
                <span className="h-2.5 w-2.5 rounded-full bg-success/70" />
                <span className="ml-2 font-mono text-ds-xs text-fg-secondary">
                  vinaexam / t / sunshine-academy
                </span>
              </div>
              <Badge tone="success">Active · Multi-Tenant</Badge>
            </div>
            <div className="grid grid-cols-3 gap-3">
              <div className="rounded-control border border-border bg-bg p-3">
                <p className="text-ds-xs text-fg-secondary">{isEn ? 'Exam Attempts' : 'Bài thi đã nộp'}</p>
                <p className="mt-1 text-ds-lg font-semibold text-fg">1,248</p>
                <p className="text-[11px] text-success">p95 &lt; 400ms</p>
              </div>
              <div className="rounded-control border border-border bg-bg p-3">
                <p className="text-ds-xs text-fg-secondary">{isEn ? 'Classes Active' : 'Lớp đang học'}</p>
                <p className="mt-1 text-ds-lg font-semibold text-fg">24</p>
                <p className="text-[11px] text-fg-secondary">iCal synced</p>
              </div>
              <div className="rounded-control border border-border bg-bg p-3">
                <p className="text-ds-xs text-fg-secondary">{isEn ? 'VietQR Paid' : 'Học phí đã thu'}</p>
                <p className="mt-1 text-ds-lg font-semibold text-fg">98.4%</p>
                <p className="text-[11px] text-info">SePay Auto</p>
              </div>
            </div>
            <div className="rounded-control border border-border bg-bg p-3.5 space-y-2">
              <div className="flex items-center justify-between text-ds-xs">
                <span className="font-medium text-fg">IELTS Foundation - Mid-term Matrix Exam</span>
                <Badge tone="neutral">Focus Mode</Badge>
              </div>
              <div className="h-1.5 w-full rounded-full bg-surface overflow-hidden">
                <div className="h-full w-4/5 bg-accent-solid" />
              </div>
              <div className="flex items-center justify-between text-[11px] text-fg-secondary">
                <span>Server Timer · Auto-submit Worker</span>
                <span>0 Cross-tenant leaks (CI Verified)</span>
              </div>
            </div>
          </Card>
        </div>
      </section>


      {/* 3. Features Grouped by Exam & LMS */}
      <section id="features" className="scroll-mt-20 mx-auto max-w-6xl px-4 py-16 sm:px-6">
        <div className="max-w-2xl mb-10">
          <h2 className="text-ds-xl font-semibold text-fg">
            {isEn ? 'Built-In Capabilities Ready on Day One' : 'Tính năng thực tế sẵn sàng sử dụng ngay'}
          </h2>
          <p className="mt-2 text-ds-sm text-fg-secondary">
            {isEn
              ? 'Every capability listed below is live in production today across Exam, LMS, and Tuition modules.'
              : 'Mọi tính năng dưới đây đều đã được triển khai hoàn chỉnh trong hệ thống Exam, LMS và Tài chính.'}
          </p>
        </div>

        <div className="grid gap-6 lg:grid-cols-2">
          <Card padding="lg" className="space-y-4">
            <div className="flex items-center gap-2.5">
              <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-accent-bg text-accent">
                <ClipboardCheck className="h-5 w-5" />
              </span>
              <div>
                <h3 className="text-ds-base font-semibold text-fg">
                  {isEn ? 'Online Examination & Grading' : 'Khảo thí Trực tuyến & Chấm điểm'}
                </h3>
                <p className="text-ds-xs text-fg-secondary">Exam Engine · Anti-Cheat · Item Analysis</p>
              </div>
            </div>
            <ul className="space-y-2.5 text-ds-sm text-fg-secondary">
              {examFeatures.map((f, idx) => (
                <li key={idx} className="flex items-start gap-2.5">
                  <Check className="h-4 w-4 text-success shrink-0 mt-0.5" />
                  <span>{f}</span>
                </li>
              ))}
            </ul>
          </Card>

          <Card padding="lg" className="space-y-4">
            <div className="flex items-center gap-2.5">
              <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-accent-bg text-accent">
                <BookOpen className="h-5 w-5" />
              </span>
              <div>
                <h3 className="text-ds-base font-semibold text-fg">
                  {isEn ? 'Mini LMS, Tuition & Multi-Tenant' : 'Quản lý Lớp học, Học phí & Đa Trung Tâm'}
                </h3>
                <p className="text-ds-xs text-fg-secondary">LMS · Gradebook · VietQR/SePay · White-Label</p>
              </div>
            </div>
            <ul className="space-y-2.5 text-ds-sm text-fg-secondary">
              {lmsFeatures.map((f, idx) => (
                <li key={idx} className="flex items-start gap-2.5">
                  <Check className="h-4 w-4 text-success shrink-0 mt-0.5" />
                  <span>{f}</span>
                </li>
              ))}
            </ul>
          </Card>
        </div>
      </section>

      {/* 4. How It Works (3 Steps) */}
      <section className="border-y border-border bg-surface/40 py-14">
        <div className="mx-auto max-w-6xl px-4 sm:px-6">
          <h2 className="text-ds-xl font-semibold text-fg mb-8">
            {isEn ? 'Go Live in 3 Simple Steps' : 'Vận hành trung tâm chỉ trong 3 bước'}
          </h2>
          <div className="grid gap-5 md:grid-cols-3">
            {[
              {
                step: '01',
                title: isEn ? 'Register Your Center' : 'Đăng ký trung tâm',
                desc: isEn
                  ? 'Submit your center name, preferred slug, and representative email at /signup and verify your email.'
                  : 'Điền tên trung tâm, mã định danh (slug) và email đại diện tại /signup, sau đó xác thực email.',
              },
              {
                step: '02',
                title: isEn ? 'Instant Approval & Provisioning' : 'Duyệt & Khởi tạo tự động',
                desc: isEn
                  ? 'Once approved, your isolated workspace is provisioned with a 7-day full trial and one-time Admin password setup link.'
                  : 'Sau khi duyệt, hệ thống tự khởi tạo không gian dữ liệu cô lập kèm 7 ngày dùng thử và gửi link đặt mật khẩu Admin.',
              },
              {
                step: '03',
                title: isEn ? 'Invite Teachers & Students' : 'Mời giáo viên & học viên',
                desc: isEn
                  ? 'Onboard via email invitations, bulk CSV import, shareable class join codes, or optional self-registration.'
                  : 'Thêm người dùng bằng thư mời email, import CSV hàng loạt, mã tham gia lớp hoặc mở tự đăng ký có duyệt.',
              },
            ].map((item) => (
              <Card key={item.step} className="space-y-2">
                <span className="font-mono text-ds-xs font-semibold text-accent">STEP {item.step}</span>
                <h3 className="text-ds-base font-semibold text-fg">{item.title}</h3>
                <p className="text-ds-sm text-fg-secondary">{item.desc}</p>
              </Card>
            ))}
          </div>
        </div>
      </section>

      {/* 5. Pricing Section */}
      <section id="pricing" className="scroll-mt-20 mx-auto max-w-6xl px-4 py-16 sm:px-6">
        <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-4 mb-10">
          <div>
            <h2 className="text-ds-xl font-semibold text-fg">
              {isEn ? 'Simple, Transparent Plans' : 'Bảng giá rõ ràng, minh bạch'}
            </h2>
            <p className="mt-1.5 text-ds-sm text-fg-secondary">
              {isEn
                ? 'Start with a 7-day full-featured Free Trial. Upgrade any time via VietQR bank transfer.'
                : 'Bắt đầu với 7 ngày dùng thử miễn phí đầy đủ tính năng. Nâng cấp bất cứ lúc nào qua chuyển khoản VietQR.'}
            </p>
          </div>

          {/* Monthly / Yearly Toggle */}
          <div className="inline-flex items-center rounded-pill border border-border bg-surface p-1 text-ds-xs self-start">
            <button
              type="button"
              onClick={() => setBillingCycle('monthly')}
              className={cn(
                'rounded-pill px-3.5 py-1.5 font-medium transition-colors',
                billingCycle === 'monthly' ? 'bg-primary text-primary-fg' : 'text-fg-secondary hover:text-fg'
              )}
            >
              {isEn ? 'Monthly' : 'Hàng tháng'}
            </button>
            <button
              type="button"
              onClick={() => setBillingCycle('yearly')}
              className={cn(
                'rounded-pill px-3.5 py-1.5 font-medium transition-colors flex items-center gap-1.5',
                billingCycle === 'yearly' ? 'bg-primary text-primary-fg' : 'text-fg-secondary hover:text-fg'
              )}
            >
              <span>{isEn ? 'Yearly' : 'Hàng năm'}</span>
              <span className="rounded-pill bg-success/20 px-1.5 py-0.5 text-[10px] font-semibold text-success">
                -20%
              </span>
            </button>
          </div>
        </div>

        <div className="grid gap-6 lg:grid-cols-3">
          {plansQuery.isLoading ? (
            <>
              <CardSkeleton rows={6} />
              <CardSkeleton rows={6} />
              <CardSkeleton rows={6} />
            </>
          ) : (
            displayPlans.map((plan) => {
              const features = isEn ? plan.featuresEn : plan.featuresVi;
              const ctaPath =
                plan.code === 'free'
                  ? to('/signup')
                  : user?.role === 'Admin'
                    ? to('/admin/billing')
                    : `${to('/signup')}?plan=${plan.code}`;

              return (
                <Card
                  key={plan.code}
                  padding="lg"
                  className={cn(
                    'flex flex-col justify-between space-y-6',
                    plan.popular && 'border-2 border-accent'
                  )}
                >
                  <div className="space-y-4">
                    <div className="flex items-center justify-between">
                      <h3 className="text-ds-lg font-semibold text-fg flex items-center gap-1.5">
                        {plan.code === 'max' && <Sparkles className="h-4 w-4 text-accent" />}
                        {plan.name}
                      </h3>
                      {plan.popular && (
                        <Badge tone="accent">{isEn ? plan.badgeEn : plan.badgeVi}</Badge>
                      )}
                    </div>

                    <div>
                      <div className="flex items-baseline gap-1">
                        <span className="text-3xl font-semibold text-fg">
                          {formatPlanPrice(plan, billingCycle, locale)}
                        </span>
                        {plan.monthlyVnd > 0 && (
                          <span className="text-ds-xs text-fg-secondary">
                            /{isEn ? 'month' : 'tháng'}
                          </span>
                        )}
                      </div>
                      {billingCycle === 'yearly' && plan.monthlyVnd > 0 && (
                        <p className="mt-1 text-ds-xs text-success">
                          {isEn
                            ? 'Billed annually (Save 20%)'
                            : `Thanh toán theo năm (Tiết kiệm 20%)`}
                        </p>
                      )}
                    </div>

                    <p className="text-ds-sm text-fg-secondary">
                      {isEn ? plan.descEn : plan.descVi}
                    </p>

                    <ul className="space-y-2.5 pt-2 border-t border-border text-ds-sm text-fg">
                      {features.map((f, i) => (
                        <li key={i} className="flex items-start gap-2">
                          <Check className="h-4 w-4 text-success shrink-0 mt-0.5" />
                          <span className="text-ds-xs leading-relaxed text-fg-secondary">{f}</span>
                        </li>
                      ))}
                    </ul>
                  </div>

                  <Link to={ctaPath}>
                    <Button
                      variant={plan.popular ? 'primary' : 'secondary'}
                      className="w-full"
                    >
                      {isEn ? plan.ctaEn : plan.ctaVi}
                    </Button>
                  </Link>
                </Card>
              );
            })
          )}
        </div>

        {isEn && (
          <p className="mt-4 text-center text-ds-xs text-fg-secondary">
            Note: USD prices above are indicative reference figures only. All official subscription payments are settled in Vietnamese Dong (VND) via VietQR bank transfer.
          </p>
        )}
      </section>

      {/* 7. FAQ Accordion */}
      <section id="faq" className="scroll-mt-20 mx-auto max-w-4xl px-4 py-16 sm:px-6">
        <h2 className="text-ds-xl font-semibold text-fg text-center mb-8">
          {isEn ? 'Frequently Asked Questions' : 'Câu hỏi thường gặp'}
        </h2>
        <div className="divide-y divide-border rounded-card border border-border bg-bg">
          {faqs.map((item, idx) => {
            const isOpen = openFaq === idx;
            return (
              <div key={idx}>
                <button
                  type="button"
                  onClick={() => setOpenFaq(isOpen ? null : idx)}
                  className="flex w-full items-center justify-between gap-4 px-5 py-4 text-left text-ds-sm font-medium text-fg hover:bg-surface/50 transition-colors"
                >
                  <span>{item.q}</span>
                  <ChevronDown
                    className={cn('h-4 w-4 shrink-0 text-fg-secondary transition-transform', isOpen && 'rotate-180')}
                  />
                </button>
                {isOpen && (
                  <div className="px-5 pb-4 text-ds-sm text-fg-secondary leading-relaxed">
                    {item.a}
                  </div>
                )}
              </div>
            );
          })}
        </div>
      </section>

      {/* Footer + Lazy-Loaded Office Map (mapcn / MapLibre GL) */}
      <footer id="contact" className="border-t border-border bg-surface/40 pt-12 pb-8">
        <div className="mx-auto max-w-6xl px-4 sm:px-6 space-y-10">
          <div className="grid gap-8 md:grid-cols-2 lg:grid-cols-4">
            <div className="space-y-2.5">
              <div className="flex items-center gap-2 font-semibold text-fg">
                <span className="flex h-7 w-7 items-center justify-center rounded-lg bg-primary text-primary-fg">
                  <GraduationCap className="h-4 w-4" />
                </span>
                <span>VinaExam</span>
              </div>
              <p className="text-ds-xs text-fg-secondary leading-relaxed">
                {isEn
                  ? 'Multi-tenant Online Examination, Mini LMS & Tuition Ledger platform for education centers and schools.'
                  : 'Nền tảng Thi trực tuyến, Mini LMS & Sổ cái học phí đa trung tâm dành cho trường học và trung tâm đào tạo.'}
              </p>
            </div>

            <div className="space-y-2">
              <p className="text-ds-xs font-semibold uppercase tracking-wide text-fg">
                {isEn ? 'Product' : 'Sản phẩm'}
              </p>
              <ul className="space-y-1.5 text-ds-xs text-fg-secondary">
                <li><a href="#features" className="hover:text-fg">{isEn ? 'Features' : 'Tính năng'}</a></li>
                <li><a href="#pricing" className="hover:text-fg">{isEn ? 'Pricing' : 'Bảng giá'}</a></li>
                <li><a href="#security" className="hover:text-fg">{isEn ? 'Security' : 'Bảo mật'}</a></li>
                <li><Link to={to('/signup')} className="hover:text-fg">{isEn ? 'Register Center' : 'Đăng ký trung tâm'}</Link></li>
              </ul>
            </div>

            <div className="space-y-2">
              <p className="text-ds-xs font-semibold uppercase tracking-wide text-fg">
                {isEn ? 'Legal' : 'Pháp lý'}
              </p>
              <ul className="space-y-1.5 text-ds-xs text-fg-secondary">
                {legalDropdownItems.map((item) => (
                  <li key={item.to}>
                    <Link to={item.to} className="hover:text-fg">{item.label}</Link>
                  </li>
                ))}
              </ul>
            </div>

            <div className="space-y-2">
              <p className="text-ds-xs font-semibold uppercase tracking-wide text-fg">
                {isEn ? 'Operating Entity & Contact' : 'Đơn vị vận hành & Liên hệ'}
              </p>
              <div className="space-y-1.5 text-ds-xs text-fg-secondary">
                <p className="font-medium text-fg">{legalEntity.name}</p>
                <p>{isEn ? 'Tax ID' : 'MST/ĐKKD'}: {legalEntity.taxId}</p>
                <p className="flex items-center gap-1.5">
                  <Mail className="h-3.5 w-3.5 shrink-0" />
                  <a href={`mailto:${legalEntity.email}`} className="hover:text-fg">{legalEntity.email}</a>
                </p>
                <p className="flex items-center gap-1.5">
                  <Phone className="h-3.5 w-3.5 shrink-0" />
                  <span>{legalEntity.phone}</span>
                </p>
              </div>
            </div>
          </div>

          {/* Interactive mapcn / MapLibre GL Footer Map (Lazy-loaded via IntersectionObserver) */}
          <div className="space-y-2">
            <p className="text-ds-xs font-medium text-fg-secondary">
              {isEn ? 'Office Location' : 'Địa chỉ trụ sở'} - {legalEntity.address}
            </p>
            <OfficeMap isEn={isEn} />
          </div>

          <div className="border-t border-border pt-6 flex flex-wrap items-center justify-between gap-2 text-ds-xs text-fg-secondary">
            <span>© {new Date().getFullYear()} {legalEntity.name}. All rights reserved.</span>
            <span>Map data © OpenStreetMap contributors © CARTO</span>
          </div>
        </div>
      </footer>
    </div>
  );
}
