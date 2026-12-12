import { ArrowRight, CheckCircle2, Clock, GraduationCap, ShieldCheck } from 'lucide-react';
import { m, useReducedMotion } from 'motion/react';
import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { LANDING_FACTS, LANDING_MEDIA, LANDING_SAMPLE_DATA } from '../../config/landingFacts';
import { Badge, Button, Card, Progress } from '../ui';
import { MediaFrame } from './MediaFrame';
import { LANDING_DURATION, LANDING_EASE } from './motion';

interface HeroSectionProps {
  isEn: boolean;
  to: (path: string) => string;
}

function formatTimer(totalSeconds: number): string {
  const mins = Math.floor(totalSeconds / 60);
  const secs = totalSeconds % 60;
  return `${String(mins).padStart(2, '0')}:${String(secs).padStart(2, '0')}`;
}

export function HeroSection({ isEn, to }: HeroSectionProps) {
  const reduced = useReducedMotion();
  const sample = LANDING_SAMPLE_DATA.hero;
  const media = LANDING_MEDIA.heroTeacher;

  const [secondsLeft, setSecondsLeft] = useState<number>(sample.initialRemainingSeconds);

  useEffect(() => {
    const id = window.setInterval(() => {
      setSecondsLeft((prev) => (prev > 1 ? prev - 1 : sample.initialRemainingSeconds));
    }, 1000);
    return () => window.clearInterval(id);
  }, [sample.initialRemainingSeconds]);

  const progressValue = Math.round((sample.submittedStudents / sample.totalStudents) * 100);

  return (
    <section className="relative overflow-hidden bg-bg">
      {/* Subtle academic dot-grid background (opacity <= 6%) */}
      <div
        aria-hidden="true"
        className="landing-dot-grid pointer-events-none absolute inset-0 text-fg opacity-[0.05] dark:opacity-[0.06]"
      />

      <div className="relative mx-auto max-w-6xl px-4 pt-14 pb-16 sm:px-6 sm:pt-20 sm:pb-24">
        <div className="grid gap-12 lg:grid-cols-12 lg:items-center">
          {/* Left Column: Staggered Editorial Copy */}
          <div className="space-y-6 lg:col-span-6">
            <m.p
              initial={reduced ? false : { opacity: 0, y: 12 }}
              animate={{ opacity: 1, y: 0 }}
              transition={{ duration: LANDING_DURATION.base, ease: LANDING_EASE }}
              className="text-ds-xs font-semibold uppercase tracking-[0.14em] text-accent"
            >
              {/* {isEn ? 'Exam · Classroom · Tuition' : 'Khảo thí · Lớp học · Học phí'} */}
            </m.p>

            <m.h1
              initial={reduced ? false : { opacity: 0, y: 16 }}
              animate={{ opacity: 1, y: 0 }}
              transition={{ duration: LANDING_DURATION.base, delay: 0.07, ease: LANDING_EASE }}
              className="text-3xl/[1.35] sm:text-4xl/[1.35] lg:text-[44px]/[1.32] font-semibold tracking-tight text-fg"
            >
              {isEn ? (
                <>
                  Run online exams and manage your center in{' '}
                  <span className="text-accent">one calm workspace</span>
                </>
              ) : (
                <>
                  Tổ chức thi trực tuyến và quản lý trung tâm trên{' '}
                  <span className="text-accent">một không gian gọn gàng</span>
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

          {/* Right Column: Real Photo + Layered Floating UI Cards */}
          <div className="relative lg:col-span-6">
            <m.div
              initial={reduced ? false : { opacity: 0, y: 18 }}
              animate={{ opacity: 1, y: 0 }}
              transition={{ duration: LANDING_DURATION.slow, delay: 0.12, ease: LANDING_EASE }}
              className="relative sm:px-4 sm:py-4"
            >
              <MediaFrame
                src={media.src}
                alt={isEn ? media.altEn : media.altVi}
                width={media.width}
                height={media.height}
                aspectClass={media.aspectClass}
                placeholderLabel={isEn ? media.placeholderEn : media.placeholderVi}
                priority
                icon={<GraduationCap className="h-5 w-5" aria-hidden="true" />}
              />

              {/* Floating Card 1: Active Exam with Live Countdown */}
              <m.div
                initial={reduced ? false : { opacity: 0, y: 18 }}
                animate={
                  reduced
                    ? { opacity: 1, y: 0 }
                    : {
                      opacity: 1,
                      y: [0, -5, 0],
                    }
                }
                transition={
                  reduced
                    ? { duration: 0.01 }
                    : {
                      opacity: { duration: LANDING_DURATION.base, delay: 0.24, ease: LANDING_EASE },
                      y: {
                        duration: 6.5,
                        repeat: Infinity,
                        ease: 'easeInOut',
                        delay: 0.6,
                      },
                    }
                }
                className="mt-3 sm:mt-0 sm:absolute sm:-top-2 sm:-left-2 sm:w-[270px] z-10"
              >
                <Card padding="sm" className="shadow-popover bg-bg border-border-strong space-y-2.5">
                  <div className="flex items-center justify-between gap-2">
                    <Badge tone="accent">{isEn ? 'Exam in progress' : 'Bài thi đang diễn ra'}</Badge>
                    <span className="inline-flex items-center gap-1 font-mono text-ds-xs font-semibold text-fg tabular-nums">
                      <Clock className="h-3.5 w-3.5 text-accent" aria-hidden="true" />
                      {formatTimer(secondsLeft)}
                    </span>
                  </div>
                  <p className="text-ds-xs font-medium text-fg truncate">
                    {isEn ? sample.examTitleEn : sample.examTitleVi}
                  </p>
                  <Progress
                    value={progressValue}
                    tone="accent"
                    label={
                      isEn
                        ? `${sample.submittedStudents}/${sample.totalStudents} submitted`
                        : `${sample.submittedStudents}/${sample.totalStudents} học viên đã nộp`
                    }
                  />
                </Card>
              </m.div>

              {/* Floating Card 2: Recent Submission Score */}
              <m.div
                initial={reduced ? false : { opacity: 0, y: 18 }}
                animate={
                  reduced
                    ? { opacity: 1, y: 0 }
                    : {
                      opacity: 1,
                      y: [0, 6, 0],
                    }
                }
                transition={
                  reduced
                    ? { duration: 0.01 }
                    : {
                      opacity: { duration: LANDING_DURATION.base, delay: 0.34, ease: LANDING_EASE },
                      y: {
                        duration: 7.4,
                        repeat: Infinity,
                        ease: 'easeInOut',
                        delay: 1.0,
                      },
                    }
                }
                className="mt-3 sm:mt-0 sm:absolute sm:-bottom-4 sm:left-4 sm:w-[238px] z-10"
              >
                <Card padding="sm" className="shadow-popover bg-bg border-border-strong">
                  <p className="text-[11px] font-medium text-fg-secondary">
                    {isEn ? 'Just submitted' : 'Kết quả vừa nộp'}
                  </p>
                  <div className="mt-1 flex items-baseline justify-between gap-2">
                    <span className="text-ds-xs font-semibold text-fg truncate">
                      {isEn ? sample.latestStudentEn : sample.latestStudentVi}
                    </span>
                    <span className="text-ds-lg font-semibold text-accent tabular-nums">
                      {isEn ? sample.latestScore.toFixed(1) : sample.latestScore.toFixed(1).replace('.', ',')}
                    </span>
                  </div>
                  <p className="mt-0.5 text-[11px] text-fg-secondary tabular-nums">
                    {isEn
                      ? `${sample.latestCorrect}/${sample.latestTotal} correct answers`
                      : `Đúng ${sample.latestCorrect}/${sample.latestTotal} câu`}
                  </p>
                </Card>
              </m.div>

              {/* Floating Card 3: Tuition Paid via VietQR */}
              <m.div
                initial={reduced ? false : { opacity: 0, y: 18 }}
                animate={
                  reduced
                    ? { opacity: 1, y: 0 }
                    : {
                      opacity: 1,
                      y: [0, -5, 0],
                    }
                }
                transition={
                  reduced
                    ? { duration: 0.01 }
                    : {
                      opacity: { duration: LANDING_DURATION.base, delay: 0.44, ease: LANDING_EASE },
                      y: {
                        duration: 8,
                        repeat: Infinity,
                        ease: 'easeInOut',
                        delay: 1.4,
                      },
                    }
                }
                className="mt-3 sm:mt-0 sm:absolute sm:bottom-6 sm:-right-2 sm:w-[224px] z-10"
              >
                <Card padding="sm" className="shadow-popover bg-bg border-border-strong">
                  <div className="flex items-center gap-2">
                    <span className="flex h-7 w-7 shrink-0 items-center justify-center rounded-full bg-success-bg text-success">
                      <CheckCircle2 className="h-4 w-4" aria-hidden="true" />
                    </span>
                    <div className="min-w-0">
                      <p className="text-ds-xs font-semibold text-fg">
                        {isEn ? 'Tuition received' : 'Học phí đã nhận'}
                      </p>
                      <p className="text-[11px] text-fg-secondary truncate">
                        {isEn ? sample.tuitionClassEn : sample.tuitionClassVi}
                      </p>
                    </div>
                  </div>
                  <div className="mt-2 flex items-center justify-between border-t border-border-subtle pt-1.5 text-ds-xs">
                    <span className="font-semibold text-success tabular-nums">
                      {isEn ? sample.tuitionAmountEn : sample.tuitionAmountVi}
                    </span>
                    <span className="text-[11px] text-fg-secondary">VietQR</span>
                  </div>
                </Card>
              </m.div>
            </m.div>

            {/* <p className="mt-4 sm:mt-6 text-right text-[11px] text-fg-secondary">
              {isEn
                ? '* Sample data shown for illustration.'
                : '* Dữ liệu minh họa trong thẻ giao diện.'}
            </p> */}
          </div>
        </div>
      </div>
    </section>
  );
}
