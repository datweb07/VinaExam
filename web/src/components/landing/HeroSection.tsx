import { ArrowRight, ShieldCheck, Wrench } from 'lucide-react';
import { m, useScroll, useTransform } from 'motion/react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { LANDING_FACTS, LANDING_MEDIA } from '../../config/landingFacts';
import { cn } from '../../lib/cn';
import { useActiveMaintenance } from '../MaintenanceBanner';
import { Button } from '../ui';
import { LANDING_DURATION, LANDING_EASE } from './motion';
import { BackgroundImage } from './BackgroundImage';
import { useRef } from 'react';
import { useLandingReducedMotion } from './story/useStageMode';

interface HeroSectionProps {
  isEn: boolean;
  to: (path: string) => string;
}

export function HeroSection({ isEn, to }: HeroSectionProps) {
  const heroRef = useRef<HTMLElement>(null);
  const { scrollYProgress } = useScroll({ target: heroRef, offset: ['start start', 'end start'] });
  // The photo lags behind the page.
  const photoY = useTransform(scrollYProgress, [0, 1], ['0%', '14%']);
  const reduced = useLandingReducedMotion();
  const { t } = useTranslation();
  const activeMaintenance = useActiveMaintenance();

  return (
    <section ref={heroRef} className="landing-stage-light relative isolate overflow-hidden">
      <m.div aria-hidden="true" style={reduced ? undefined : { y: photoY }} className="absolute inset-0"><BackgroundImage src={LANDING_MEDIA.studentExam.src} alt={isEn ? LANDING_MEDIA.studentExam.altEn : LANDING_MEDIA.studentExam.altVi} width={LANDING_MEDIA.studentExam.width} height={LANDING_MEDIA.studentExam.height} priority className="absolute inset-0" imageClassName="object-[center_42%]" overlayClassName="landing-hero-overlay bg-[linear-gradient(90deg,rgba(255,255,255,.96)_0%,rgba(255,255,255,.88)_45%,rgba(255,255,255,.62)_100%),linear-gradient(0deg,#fff_0%,rgba(255,255,255,.1)_55%)]" /></m.div>
      <div className="relative">
      {/* Subtle academic dot-grid background (opacity <= 6%) */}
      <div
        aria-hidden="true"
        className="landing-dot-grid pointer-events-none absolute inset-0 text-fg opacity-[0.05] dark:opacity-[0.06]"
      />

      <div className="relative mx-auto max-w-6xl px-4 pt-28 pb-16 sm:px-6 sm:pt-36 sm:pb-24">
        <div className="max-w-3xl">
          <div className="space-y-6">
            {activeMaintenance ? (
              <Link
                to={to('/status')}
                className="inline-flex items-center gap-2 rounded-pill border border-border bg-bg/85 backdrop-blur-sm px-3.5 py-1.5 text-ds-xs font-medium text-fg shadow-sm hover:bg-surface transition-colors"
              >
                <Wrench className="h-3.5 w-3.5 shrink-0 text-warning" aria-hidden="true" />
                <span>
                  {isEn ? 'System Maintenance:' : 'Đang bảo trì hệ thống:'} {activeMaintenance.message}
                </span>
              </Link>
            ) : null}

            <h1 className="text-3xl/[1.3] font-semibold tracking-tight text-fg sm:text-4xl/[1.3] lg:text-[42px]/[1.28]">
              {(['line1', 'line2', 'line3'] as const).map((line, i) => (
                <span key={line} className="block overflow-clip">
                  <m.span
                    initial={reduced ? false : { y: '110%' }}
                    animate={{ y: '0%' }}
                    transition={{ duration: LANDING_DURATION.slow, delay: i * 0.08, ease: LANDING_EASE }}
                    className={cn('block pb-[.14em]', line === 'line3' && 'landing-gradient-text')}
                  >
                    {t(`landing.hero.${line}`)}{' '}
                  </m.span>
                </span>
              ))}
            </h1>

            <p className="text-ds-base text-fg-secondary leading-relaxed max-w-xl">
              {isEn
                ? 'Generate unique exams per student, track class attendance and grades, and match VietQR tuition transfers automatically. Each center operates in its own isolated workspace.'
                : 'Tạo đề riêng cho từng học viên, theo dõi điểm danh và sổ điểm lớp học, đồng thời đối soát học phí chuyển khoản VietQR tự động. Dữ liệu mỗi trung tâm được tách biệt riêng.'}
            </p>

            <div className="flex flex-wrap items-center gap-3 pt-1">
              <Link to={to('/signup')} className="group">
                <Button
                  size="lg"
                  variant="accent"
                  rightIcon={
                    <ArrowRight
                      className="h-4 w-4 transition-transform duration-200 group-hover:translate-x-1"
                      aria-hidden="true"
                    />
                  }
                >
                  {isEn
                    ? `Start ${LANDING_FACTS.trialDays}-Day Free Trial`
                    : `Dùng thử miễn phí ${LANDING_FACTS.trialDays} ngày`}
                </Button>
              </Link>
              <a href="#demo">
                <Button size="lg" variant="secondary">
                  {isEn ? 'Try a sample question' : 'Thử làm câu hỏi mẫu'}
                </Button>
              </a>
            </div>

            <p className="flex items-center gap-2 text-ds-xs text-fg-secondary">
              <ShieldCheck className="h-4 w-4 text-accent shrink-0" aria-hidden="true" />
              <span>
                {isEn
                  ? `No credit card required · Full ${LANDING_FACTS.trialDays}-day trial`
                  : `Không cần thẻ thanh toán - Dùng thử đầy đủ ${LANDING_FACTS.trialDays} ngày`}
              </span>
            </p>
          </div>
        </div>
      </div>
      </div>
    </section>
  );
}
