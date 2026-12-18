import { ArrowRight, ShieldCheck, Wrench } from 'lucide-react';
import { m, useReducedMotion, useScroll, useTransform } from 'motion/react';
import { Link } from 'react-router-dom';
import { LANDING_FACTS, LANDING_MEDIA } from '../../config/landingFacts';
import { useActiveMaintenance } from '../MaintenanceBanner';
import { Button } from '../ui';
import { LANDING_DURATION, LANDING_EASE } from './motion';
import { BackgroundImage } from './BackgroundImage';
import { useRef } from 'react';

interface HeroSectionProps {
  isEn: boolean;
  to: (path: string) => string;
}

export function HeroSection({ isEn, to }: HeroSectionProps) {
  const heroRef = useRef<HTMLElement>(null);
  const { scrollYProgress } = useScroll({ target: heroRef, offset: ['start start', 'end start'] });
  const heroScale = useTransform(scrollYProgress, [0, 1], [1, 0.94]);
  const heroOpacity = useTransform(scrollYProgress, [0, 0.9], [1, 0.45]);
  const reduced = useReducedMotion();
  const activeMaintenance = useActiveMaintenance();

  return (
    <section ref={heroRef} className="landing-stage-light relative isolate overflow-hidden">
      <BackgroundImage src={LANDING_MEDIA.studentExam.src} alt={isEn ? LANDING_MEDIA.studentExam.altEn : LANDING_MEDIA.studentExam.altVi} width={LANDING_MEDIA.studentExam.width} height={LANDING_MEDIA.studentExam.height} priority className="absolute inset-0" imageClassName="object-[center_42%]" overlayClassName="landing-hero-overlay bg-[linear-gradient(90deg,rgba(255,255,255,.96)_0%,rgba(255,255,255,.88)_45%,rgba(255,255,255,.62)_100%),linear-gradient(0deg,#fff_0%,rgba(255,255,255,.1)_55%)]" />
      <m.div style={reduced ? undefined : { scale: heroScale, opacity: heroOpacity }} className="relative">
      {/* Subtle academic dot-grid background (opacity <= 6%) */}
      <div
        aria-hidden="true"
        className="landing-dot-grid pointer-events-none absolute inset-0 text-fg opacity-[0.05] dark:opacity-[0.06]"
      />

      <div className="relative mx-auto max-w-6xl px-4 pt-28 pb-16 sm:px-6 sm:pt-36 sm:pb-24">
        <div className="max-w-3xl">
          {/* Left Column: Staggered Editorial Copy */}
          <div className="space-y-6">
            {activeMaintenance ? (
              <Link
                to={to('/status')}
                className="inline-flex items-center gap-2 rounded-pill border border-amber-400/80 bg-amber-100/90 px-3.5 py-1.5 text-ds-xs font-semibold text-amber-950 shadow-sm hover:bg-amber-200/80 dark:border-amber-600/80 dark:bg-amber-950/75 dark:text-amber-100 transition-colors"
              >
                <Wrench className="h-3.5 w-3.5 text-amber-700 dark:text-amber-300" aria-hidden="true" />
                <span>
                  {isEn ? 'System Maintenance:' : 'Đang bảo trì hệ thống:'} {activeMaintenance.message}
                </span>
              </Link>
            ) : (
              <m.p
                initial={reduced ? false : { opacity: 0, y: 12 }}
                animate={{ opacity: 1, y: 0 }}
                transition={{ duration: LANDING_DURATION.base, ease: LANDING_EASE }}
                className="text-ds-xs font-semibold uppercase tracking-[0.14em] text-accent"
              >
                {/* {isEn ? 'Exam · Classroom · Tuition' : 'Khảo thí · Lớp học · Học phí'} */}
              </m.p>
            )}

            <m.h1
              initial={reduced ? false : { opacity: 0, y: 16 }}
              animate={{ opacity: 1, y: 0 }}
              transition={{ duration: LANDING_DURATION.base, delay: 0.07, ease: LANDING_EASE }}
              className="text-3xl/[1.35] sm:text-4xl/[1.35] lg:text-[44px]/[1.32] font-semibold tracking-tight text-fg"
            >
              {isEn ? (
                <>
                  Run online exams and manage your center in{' '}
                  <span className="landing-gradient-text">one calm workspace</span>
                </>
              ) : (
                <>
                  Tổ chức thi trực tuyến và quản lý trung tâm trên{' '}
                  <span className="landing-gradient-text">một không gian gọn gàng</span>
                </>
              )}
            </m.h1>

            <m.p
              initial={reduced ? false : { opacity: 0, y: 16 }}
              animate={{ opacity: 1, y: 0 }}
              transition={{ duration: LANDING_DURATION.base, delay: 0.14, ease: LANDING_EASE }}
              className="text-ds-base text-fg-secondary leading-relaxed max-w-xl"
            >
              {isEn
                ? 'Generate unique exams per student, track class attendance and grades, and match VietQR tuition transfers automatically. Each center operates in its own isolated workspace.'
                : 'Tạo đề riêng cho từng học viên, theo dõi điểm danh và sổ điểm lớp học, đồng thời đối soát học phí chuyển khoản VietQR tự động. Dữ liệu mỗi trung tâm được tách biệt riêng.'}
            </m.p>

            <m.div
              initial={reduced ? false : { opacity: 0, y: 16 }}
              animate={{ opacity: 1, y: 0 }}
              transition={{ duration: LANDING_DURATION.base, delay: 0.21, ease: LANDING_EASE }}
              className="flex flex-wrap items-center gap-3 pt-1"
            >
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
            </m.div>

            <m.p
              initial={reduced ? false : { opacity: 0, y: 10 }}
              animate={{ opacity: 1, y: 0 }}
              transition={{ duration: LANDING_DURATION.base, delay: 0.28, ease: LANDING_EASE }}
              className="flex items-center gap-2 text-ds-xs text-fg-secondary"
            >
              <ShieldCheck className="h-4 w-4 text-accent shrink-0" aria-hidden="true" />
              <span>
                {isEn
                  ? `No credit card required · Full ${LANDING_FACTS.trialDays}-day trial`
                  : `Không cần thẻ thanh toán - Dùng thử đầy đủ ${LANDING_FACTS.trialDays} ngày`}
              </span>
            </m.p>
          </div>
        </div>
      </div>
      </m.div>
    </section>
  );
}
