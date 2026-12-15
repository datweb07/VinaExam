import { CalendarCheck, FileQuestion, Shield, Users } from 'lucide-react';
import { LANDING_FACTS } from '../../config/landingFacts';
import { CountUp } from './CountUp';
import { Reveal } from './Reveal';

interface StatStripProps {
  isEn: boolean;
  locale: 'vi' | 'en';
}

export function StatStrip({ isEn, locale }: StatStripProps) {
  const stats = [
    {
      value: LANDING_FACTS.trialDays,
      suffix: isEn ? ' days' : ' ngày',
      label: isEn ? 'Full-feature free trial' : 'Dùng thử đầy đủ tính năng',
      sub: isEn ? 'No card required' : 'Không cần thẻ thanh toán',
      icon: CalendarCheck,
    },
    {
      value: LANDING_FACTS.questionTypes,
      suffix: '',
      label: isEn ? 'Built-in question formats' : 'Dạng câu hỏi hỗ trợ sẵn',
      sub: isEn ? 'Objective & essay grading' : 'Trắc nghiệm đến tự luận',
      icon: FileQuestion,
    },
    {
      value: LANDING_FACTS.centerRoles,
      suffix: '',
      label: isEn ? 'Roles per center' : 'Vai trò trong mỗi trung tâm',
      sub: isEn ? 'Admin, Teacher, Student, Parent' : 'Quản trị, Giáo viên, Học viên, Phụ huynh',
      icon: Users,
    },
    {
      value: LANDING_FACTS.lockedRetentionDays,
      suffix: isEn ? ' days' : ' ngày',
      label: isEn ? 'Data kept after lock' : 'Giữ dữ liệu sau khi tạm khóa',
      sub: isEn ? 'Export or upgrade anytime' : 'Kịp xuất dữ liệu hoặc gia hạn',
      icon: Shield,
    },
  ];

  return (
    <section
      aria-label={isEn ? 'Platform key facts' : 'Thông số chính của nền tảng'}
      className="border-y border-border bg-surface"
    >
      <div className="mx-auto max-w-6xl px-4 py-10 sm:px-6">
        <div className="grid grid-cols-2 gap-4 lg:grid-cols-4 lg:gap-6">
          {stats.map((item, idx) => {
            const Icon = item.icon;
            return (
              <Reveal key={item.label} delay={idx * 0.06}>
                <div className="flex h-full flex-col justify-between rounded-card border border-border bg-bg p-4 sm:p-5">
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-ds-2xl sm:text-[34px] font-semibold tracking-tight text-neon-ink dark:text-neon tabular-nums">
                      <CountUp value={item.value} locale={locale} suffix={item.suffix} />
                    </span>
                    <span className="flex h-8 w-8 shrink-0 items-center justify-center rounded-control bg-accent-bg text-accent">
                      <Icon className="h-4 w-4" aria-hidden="true" />
                    </span>
                  </div>
                  <div className="mt-3">
                    <p className="text-ds-sm font-medium text-fg">{item.label}</p>
                    <p className="mt-0.5 text-ds-xs text-fg-secondary">{item.sub}</p>
                  </div>
                </div>
              </Reveal>
            );
          })}
        </div>
      </div>
    </section>
  );
}
