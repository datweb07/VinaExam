import { useQuery } from '@tanstack/react-query';
import {
  ChevronDown,
  Mail,
  Menu,
  Moon,
  Phone,
  Sun,
} from 'lucide-react';
import { domAnimation, LazyMotion, MotionConfig } from 'motion/react';
import { lazy, Suspense, useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { useHeaderTone } from '../components/landing/story/useHeaderTone';
import { FaqSection } from '../components/landing/FaqSection';
import { FeatureTabs } from '../components/landing/FeatureTabs';
import { FloatingActions } from '../components/landing/FloatingActions';
import { HeroSection } from '../components/landing/HeroSection';
import { HowItWorks } from '../components/landing/HowItWorks';
import { PricingSection } from '../components/landing/PricingSection';
import { ScrollProgressBar } from '../components/landing/ScrollProgressBar';
import { SecuritySection } from '../components/landing/SecuritySection';
import { OfficeMap } from '../components/OfficeMap';
import { defaultRouteForRole } from '../components/RoleGuard';
import { Button, CardSkeleton, Drawer, DropdownMenu, IconButton } from '../components/ui';
import { legalEntity, mergeLivePlans, type PublicPlanDto } from '../config/legalEntity';
import { useLocale } from '../i18n/useLocale';
import { api } from '../lib/api';
import { useAuth } from '../lib/auth';
import { cn } from '../lib/cn';
import { useTheme } from '../lib/theme';

const QuestionDemo = lazy(() => import('../components/landing/QuestionDemo'));
const ProductShowcase = lazy(() => import('../components/landing/ShowcaseSections').then((m) => ({ default: m.ProductShowcase })));
const RoleShowcase = lazy(() => import('../components/landing/ShowcaseSections').then((m) => ({ default: m.RoleShowcase })));
const FinalCta = lazy(() => import('../components/landing/ShowcaseSections').then((m) => ({ default: m.FinalCta })));
const FounderSection = lazy(() => import('../components/landing/ShowcaseSections').then((m) => ({ default: m.FounderSection })));
// const EcosystemSection = lazy(() => import('../components/landing/EcosystemSection').then((m) => ({ default: m.EcosystemSection })));

const ChapterWipe = lazy(() => import('../components/landing/story').then((m) => ({ default: m.ChapterWipe })));
const ExamDayScene = lazy(() => import('../components/landing/story').then((m) => ({ default: m.ExamDayScene })));
const CourseBuildScene = lazy(() => import('../components/landing/story').then((m) => ({ default: m.CourseBuildScene })));
const TuitionFlowScene = lazy(() => import('../components/landing/story').then((m) => ({ default: m.TuitionFlowScene })));

export function LandingPage() {
  const { locale, to, switchLocale } = useLocale();
  const { resolvedTheme, toggleTheme } = useTheme();
  const { user } = useAuth();
  const isEn = locale === 'en';
  const { t } = useTranslation();
  const headerTone = useHeaderTone();
  const wipe = (key: string, index: string) => ({
    closing: { lead: t(`landing.story.${key}.closing.lead`), title: t(`landing.story.${key}.closing.title`) },
    opening: { index, lead: t(`landing.story.${key}.opening.lead`), title: t(`landing.story.${key}.opening.title`) },
  });

  const [billingCycle, setBillingCycle] = useState<'monthly' | 'yearly'>('monthly');
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const [openFaq, setOpenFaq] = useState<number | null>(0);
  const [activeSection, setActiveSection] = useState<string>('features');
  const [scrolled, setScrolled] = useState(false);

  const plansQuery = useQuery({
    queryKey: ['public-plans'],
    queryFn: async () => (await api.get<PublicPlanDto[]>('/plans')).data,
    staleTime: 5 * 60 * 1000,
    retry: 0,
  });

  const displayPlans = useMemo(() => mergeLivePlans(plansQuery.data), [plansQuery.data]);

  useEffect(() => {
    const onScroll = () => setScrolled(window.scrollY > 50);
    onScroll();
    window.addEventListener('scroll', onScroll, { passive: true });
    return () => window.removeEventListener('scroll', onScroll);
  }, []);

  useEffect(() => {
    const ids = ['features', 'demo', 'pricing', 'security', 'faq', 'contact'];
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

  const legalDropdownItems = [
    { label: isEn ? 'Terms of Service' : 'Điều khoản sử dụng', to: to('/terms') },
    { label: isEn ? 'Privacy Policy' : 'Chính sách bảo mật', to: to('/privacy') },
    { label: isEn ? 'Billing & Refunds' : 'Thanh toán & Hoàn tiền', to: to('/billing-terms') },
    { label: isEn ? 'Data Processing (DPA)' : 'Xử lý dữ liệu (DPA)', to: to('/dpa') },
    { label: isEn ? 'Cookie Policy' : 'Chính sách Cookie', to: to('/cookies') },
  ];

  return (
    <MotionConfig reducedMotion="user">
      <LazyMotion features={domAnimation}>
        <div id="top-anchor" tabIndex={-1} className="min-h-screen bg-bg text-fg scroll-smooth overflow-x-clip outline-none">
          {/* Floating Pill -> Full-Width Frosted Glass Header */}
          <div className="fixed inset-x-0 top-0 z-40 flex justify-center pointer-events-none">
            <header
              className={cn(
                'landing-navbar pointer-events-auto relative overflow-hidden',
                scrolled && 'landing-navbar-scrolled',
                headerTone === 'dark' && 'dark text-fg'
              )}
            >
              <div className="mx-auto flex h-14 sm:h-16 max-w-6xl items-center justify-between gap-4 px-4 sm:px-6">
              <Link to={to('/')} className="flex items-center gap-2.5 font-semibold text-fg">
                {/* Previous logo kept for easy rollback: <img src="/logo/vinaexam-icon.png" alt="" aria-hidden="true" className="h-8 w-8 object-contain" /> */}
                <img src="/logo/logo-2-icon.png" alt="" aria-hidden="true" className="h-8 w-8 object-contain" />
                <span className="text-ds-base tracking-tight">VinaExam</span>
              </Link>

              {/* Desktop Navigation */}
              <nav aria-label={isEn ? 'Primary' : 'Điều hướng chính'} className="hidden md:flex items-center gap-6 text-ds-sm">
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
                  href="#demo"
                  className={cn(
                    'transition-colors hover:text-fg',
                    activeSection === 'demo' ? 'font-semibold text-fg' : 'text-fg-secondary'
                  )}
                >
                  {isEn ? 'Try Demo' : 'Thử câu hỏi'}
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
                  aria-label={isEn ? 'Open menu' : 'Mở menu'}
                  variant="bordered"
                  size="sm"
                  className="md:hidden"
                  onClick={() => setMobileMenuOpen(true)}
                >
                  <Menu className="h-4 w-4" />
                </IconButton>
              </div>
              </div>
              {scrolled && <ScrollProgressBar />}
            </header>
          </div>

          <Drawer
            open={mobileMenuOpen}
            onOpenChange={setMobileMenuOpen}
            title="VinaExam"
          >
            <div className="flex flex-col gap-3 text-ds-sm">
              <div className="inline-flex items-center rounded-pill border border-border bg-bg p-0.5 text-ds-xs self-start">
                {(['vi', 'en'] as const).map((code) => (
                  <button
                    key={code}
                    type="button"
                    onClick={() => switchLocale(code)}
                    className={cn(
                      'rounded-pill px-2.5 py-0.5 font-medium uppercase transition-colors',
                      locale === code ? 'bg-primary text-primary-fg' : 'text-fg-secondary hover:text-fg'
                    )}
                  >
                    {code}
                  </button>
                ))}
              </div>
              <a href="#features" onClick={() => setMobileMenuOpen(false)} className="py-1.5 text-fg hover:text-accent">
                {isEn ? 'Features' : 'Tính năng'}
              </a>
              <a href="#demo" onClick={() => setMobileMenuOpen(false)} className="py-1.5 text-fg hover:text-accent">
                {isEn ? 'Try Demo' : 'Thử câu hỏi'}
              </a>
              <a href="#pricing" onClick={() => setMobileMenuOpen(false)} className="py-1.5 text-fg hover:text-accent">
                {isEn ? 'Pricing' : 'Gói dịch vụ'}
              </a>
              <a href="#security" onClick={() => setMobileMenuOpen(false)} className="py-1.5 text-fg hover:text-accent">
                {isEn ? 'Security' : 'Bảo mật'}
              </a>
              <a href="#contact" onClick={() => setMobileMenuOpen(false)} className="py-1.5 text-fg hover:text-accent">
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

          <main>
            <HeroSection isEn={isEn} to={to} />
            <Suspense fallback={<div className="h-screen bg-bg" />}><ProductShowcase isEn={isEn} /></Suspense>

            <Suspense fallback={<div className="h-screen bg-bg" />}>
              <ChapterWipe from="light" to="dark" enters="right" {...wipe('wipeExam', '1')} />
              <ExamDayScene />
              <ChapterWipe from="dark" to="light" enters="left" {...wipe('wipeClass', '2')} />
              <CourseBuildScene />
            </Suspense>
            <FeatureTabs isEn={isEn} />
            <Suspense
              fallback={
                <div className="border-y border-border bg-surface py-20">
                  <div className="mx-auto max-w-6xl px-4 sm:px-6">
                    <CardSkeleton rows={5} />
                  </div>
                </div>
              }
            >
              <QuestionDemo isEn={isEn} />
            </Suspense>

            <Suspense fallback={<div className="h-screen bg-bg" />}>
              <ChapterWipe from="light" to="dark" enters="right" {...wipe('wipeTuition', '3')} />
              <TuitionFlowScene />
            </Suspense>

            <HowItWorks isEn={isEn} />
            <Suspense fallback={<div className="h-screen bg-bg" />}><RoleShowcase isEn={isEn} to={to} /></Suspense>
            <PricingSection
              isEn={isEn}
              locale={locale}
              to={to}
              userRole={user?.role}
              billingCycle={billingCycle}
              onBillingCycleChange={setBillingCycle}
              isLoading={plansQuery.isLoading}
              plans={displayPlans}
            />
            <SecuritySection isEn={isEn} />
            <FaqSection
              isEn={isEn}
              openFaq={openFaq}
              onToggleFaq={(idx) => setOpenFaq(openFaq === idx ? null : idx)}
            />
            <Suspense fallback={<div className="h-[420px] bg-bg" />}><FounderSection isEn={isEn} /></Suspense>
            {/* <Suspense fallback={<div className="h-[540px] bg-surface" />}><EcosystemSection isEn={isEn} /></Suspense> */}

            <Suspense fallback={<div className="h-[380px] bg-[#0A070A]" />}><FinalCta isEn={isEn} to={to} /></Suspense>
          </main>

          {/* Footer + Lazy-Loaded Office Map (mapcn / MapLibre GL) */}
          <footer id="contact" className="border-t border-border bg-bg pt-14 pb-8">
            <div className="mx-auto max-w-6xl px-4 sm:px-6 space-y-10">
              <div className="grid gap-8 md:grid-cols-2 lg:grid-cols-4">
                <div className="space-y-2.5">
                  <div className="flex items-center gap-2 font-semibold text-fg">
                    {/* Previous logo kept for easy rollback: <img src="/logo/vinaexam-icon.png" alt="" aria-hidden="true" className="h-7 w-7 object-contain" /> */}
                    <img src="/logo/logo-2-icon.png" alt="" aria-hidden="true" className="h-7 w-7 object-contain" />
                    <span>VinaExam</span>
                  </div>
                  <p className="text-ds-xs text-fg-secondary leading-relaxed">
                    {isEn
                      ? 'Online exams, classroom management, and VietQR tuition tracking in one dedicated workspace for schools and training centers.'
                      : 'Nền tảng thi trực tuyến, quản lý lớp học và đối soát học phí VietQR dành cho trường học và trung tâm đào tạo.'}
                  </p>
                </div>

                <div className="space-y-2">
                  <p className="text-ds-xs font-semibold uppercase tracking-wide text-fg">
                    {isEn ? 'Product' : 'Sản phẩm'}
                  </p>
                  <ul className="space-y-1.5 text-ds-xs text-fg-secondary">
                    <li><a href="#features" className="hover:text-fg">{isEn ? 'Features' : 'Tính năng'}</a></li>
                    <li><a href="#demo" className="hover:text-fg">{isEn ? 'Try Demo' : 'Thử câu hỏi'}</a></li>
                    <li><a href="#pricing" className="hover:text-fg">{isEn ? 'Pricing' : 'Bảng giá'}</a></li>
                    <li><a href="#security" className="hover:text-fg">{isEn ? 'Security' : 'Bảo mật'}</a></li>
                    {/* <li><a href="#ecosystem" className="hover:text-fg">{isEn ? 'Ecosystem' : 'Hệ sinh thái'}</a></li> */}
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
                      <Mail className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                      <a href={`mailto:${legalEntity.email}`} className="hover:text-fg">{legalEntity.email}</a>
                    </p>
                    <p className="flex items-center gap-1.5">
                      <Phone className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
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

          {/* Floating Quick Actions: Back-to-top, Contact Form, Zalo, Public AI Assistant */}
          <FloatingActions isEn={isEn} locale={locale} to={to} />
        </div>
      </LazyMotion>
    </MotionConfig>
  );
}
