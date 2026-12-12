import { CheckCircle2, Mail, ShieldCheck, UserPlus } from 'lucide-react';
import { m, useMotionValueEvent, useReducedMotion, useScroll, useTransform } from 'motion/react';
import { useRef, useState } from 'react';
import { LANDING_FACTS } from '../../config/landingFacts';
import { cn } from '../../lib/cn';
import { Badge, Card } from '../ui';
import { Reveal } from './Reveal';

interface HowItWorksProps {
  isEn: boolean;
}

export function HowItWorks({ isEn }: HowItWorksProps) {
  const sectionRef = useRef<HTMLElement | null>(null);
  const reduced = useReducedMotion();
  const [activeStep, setActiveStep] = useState(reduced ? 2 : 0);

  const { scrollYProgress } = useScroll({
    target: sectionRef,
    offset: ['start 75%', 'end 60%'],
  });

  const lineScale = useTransform(scrollYProgress, [0, 1], [0, 1]);

  useMotionValueEvent(scrollYProgress, 'change', (latest) => {
    if (reduced) return;
    if (latest >= 0.68) setActiveStep(2);
    else if (latest >= 0.34) setActiveStep(1);
    else setActiveStep(0);
  });

  const steps = [
    {
      num: '01',
      title: isEn ? 'Register your center' : 'Đăng ký trung tâm',
      desc: isEn
        ? 'Enter your center name and email address, then confirm via the verification link.'
        : 'Nhập tên trung tâm và email đại diện, sau đó xác nhận qua liên kết gửi về hộp thư.',
      illustration: (
        <div className="rounded-control border border-border bg-surface p-3 space-y-2 text-ds-xs">
          <div className="flex items-center justify-between text-[11px] text-fg-secondary">
            <span>{isEn ? 'Center registration' : 'Thông tin đăng ký'}</span>
            <Mail className="h-3.5 w-3.5 text-accent" aria-hidden="true" />
          </div>
          <div className="rounded-control border border-border bg-bg px-2.5 py-1.5 text-fg font-medium">
            {isEn ? 'Minh Khai Academy' : 'Trung tâm Anh ngữ Minh Khai'}
          </div>
          <div className="rounded-control border border-border bg-bg px-2.5 py-1.5 text-fg-secondary">
            admin@minhkhai.edu.vn
          </div>
        </div>
      ),
    },
    {
      num: '02',
      title: isEn ? 'Get approved & start trial' : 'Duyệt nhanh & mở dùng thử',
      desc: isEn
        ? `Your dedicated workspace opens with a full ${LANDING_FACTS.trialDays}-day trial and a secure password setup link.`
        : `Không gian riêng của trung tâm mở ngay với ${LANDING_FACTS.trialDays} ngày dùng thử đầy đủ và liên kết tạo mật khẩu.`,
      illustration: (
        <div className="rounded-control border border-border bg-surface p-3 space-y-2 text-ds-xs">
          <div className="flex items-center justify-between gap-2">
            <Badge tone="success" icon={<CheckCircle2 className="h-3 w-3" />}>
              {isEn ? 'Approved' : 'Đã duyệt'}
            </Badge>
            <span className="text-[11px] text-fg-secondary">
              {isEn ? `${LANDING_FACTS.trialDays}-day trial` : `Dùng thử ${LANDING_FACTS.trialDays} ngày`}
            </span>
          </div>
          <div className="flex items-center gap-2 rounded-control border border-border bg-bg px-2.5 py-2 text-fg">
            <ShieldCheck className="h-4 w-4 text-accent shrink-0" aria-hidden="true" />
            <span className="truncate">
              {isEn ? 'Isolated workspace is ready' : 'Không gian trung tâm đã sẵn sàng'}
            </span>
          </div>
        </div>
      ),
    },
    {
      num: '03',
      title: isEn ? 'Invite teachers & students' : 'Mời giáo viên & học viên',
      desc: isEn
        ? 'Add members via email invite, bulk CSV upload, or shareable class join codes.'
        : 'Thêm giáo viên và học viên bằng thư mời email, nhập danh sách CSV hoặc mã tham gia lớp.',
      illustration: (
        <div className="rounded-control border border-border bg-surface p-3 space-y-1.5 text-ds-xs">
          {[
            { name: isEn ? 'Ms. Lan Anh' : 'Cô Lan Anh', role: isEn ? 'Teacher' : 'Giáo viên' },
            { name: isEn ? 'Class IELTS 6.0 (28)' : 'Lớp IELTS 6.0 (28 HV)', role: 'CSV' },
          ].map((row) => (
            <div
              key={row.name}
              className="flex items-center justify-between gap-2 rounded-control border border-border bg-bg px-2.5 py-1.5"
            >
              <span className="flex items-center gap-1.5 text-fg font-medium truncate">
                <UserPlus className="h-3.5 w-3.5 text-accent shrink-0" aria-hidden="true" />
                <span className="truncate">{row.name}</span>
              </span>
              <span className="text-[11px] text-fg-secondary shrink-0">{row.role}</span>
            </div>
          ))}
        </div>
      ),
    },
  ];

  return (
    <section ref={sectionRef} className="bg-bg py-20 sm:py-24">
      <div className="mx-auto max-w-6xl px-4 sm:px-6">
        <Reveal className="max-w-2xl mb-12">
          <p className="text-ds-xs font-semibold uppercase tracking-[0.14em] text-accent">
            {isEn ? 'Getting started' : 'Cách bắt đầu'}
          </p>
          <h2 className="mt-2 text-ds-xl sm:text-ds-2xl font-semibold tracking-tight text-fg">
            {isEn ? 'Launch your center in 3 clear steps' : 'Đưa trung tâm lên hệ thống trong 3 bước'}
          </h2>
          <p className="mt-2 text-ds-sm sm:text-ds-base text-fg-secondary">
            {isEn
              ? 'No complicated setup or server maintenance required.'
              : 'Không cần cài đặt phần mềm phức tạp hay nhân sự kỹ thuật riêng.'}
          </p>
        </Reveal>

        <div className="relative">
          {/* Desktop Scroll-Linked Connecting Line */}
          <div
            aria-hidden="true"
            className="hidden md:block absolute top-5 left-[16%] right-[16%] h-[2px] bg-border"
          >
            <m.div
              style={{ scaleX: reduced ? 1 : lineScale }}
              className="h-full w-full origin-left bg-accent-solid"
            />
          </div>

          <div className="grid gap-6 md:grid-cols-3">
            {steps.map((step, idx) => {
              const isLit = reduced || activeStep >= idx;
              return (
                <Reveal key={step.num} delay={idx * 0.08} className="relative">
                  <div className="mb-4 flex items-center gap-3">
                    <span
                      className={cn(
                        'relative z-10 flex h-10 w-10 shrink-0 items-center justify-center rounded-full border text-ds-xs font-semibold tabular-nums transition-colors duration-300',
                        isLit
                          ? 'border-accent bg-accent-solid text-accent-solid-fg'
                          : 'border-border bg-bg text-fg-secondary'
                      )}
                    >
                      {step.num}
                    </span>
                    <span className="text-ds-xs font-medium uppercase tracking-wider text-fg-secondary md:hidden">
                      {isEn ? `Step ${step.num}` : `Bước ${step.num}`}
                    </span>
                  </div>

                  <Card
                    padding="md"
                    className={cn(
                      'flex h-[calc(100%-3.5rem)] flex-col justify-between gap-4 transition-colors duration-300',
                      isLit && 'border-border-strong'
                    )}
                  >
                    <div className="space-y-1.5">
                      <h3 className="text-ds-base font-semibold text-fg">{step.title}</h3>
                      <p className="text-ds-sm text-fg-secondary leading-relaxed">{step.desc}</p>
                    </div>
                    {step.illustration}
                  </Card>
                </Reveal>
              );
            })}
          </div>
        </div>
      </div>
    </section>
  );
}
