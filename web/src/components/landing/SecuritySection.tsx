import { ArchiveRestore, Building2, CreditCard, LockKeyhole } from 'lucide-react';
import { LANDING_FACTS, LANDING_MEDIA } from '../../config/landingFacts';
import { Card } from '../ui';
import { MediaFrame } from './MediaFrame';
import { Reveal } from './Reveal';

interface SecuritySectionProps {
  isEn: boolean;
}

export function SecuritySection({ isEn }: SecuritySectionProps) {
  const media = LANDING_MEDIA.centerManager;

  const pillars = [
    {
      icon: LockKeyhole,
      title: isEn ? 'Separate data for every center' : 'Dữ liệu mỗi trung tâm tách biệt',
      desc: isEn
        ? 'Your exam bank, student records, and tuition logs live in a separate space that other centers cannot access.'
        : 'Ngân hàng đề, danh sách học viên và học phí nằm trong không gian riêng, không bao giờ lẫn sang trung tâm khác.',
    },
    {
      icon: ArchiveRestore,
      title: isEn
        ? `${LANDING_FACTS.lockedRetentionDays}-day grace period after lock`
        : `Giữ dữ liệu ${LANDING_FACTS.lockedRetentionDays} ngày sau khi tạm khóa`,
      desc: isEn
        ? `If a plan expires, data stays safe for ${LANDING_FACTS.lockedRetentionDays} days with email reminders so you can export or renew.`
        : `Khi gói tạm khóa, dữ liệu vẫn được lưu ${LANDING_FACTS.lockedRetentionDays} ngày kèm email nhắc để bạn kịp xuất tệp hoặc gia hạn.`,
    },
    {
      icon: CreditCard,
      title: isEn ? 'No stored card, no auto-debit' : 'Thanh toán không lưu thẻ',
      desc: isEn
        ? 'All plans are paid manually via VietQR bank transfer - we never store credit cards or charge automatically.'
        : 'Mọi gói đều thanh toán chủ động qua chuyển khoản VietQR, không lưu thông tin thẻ và không tự động trừ tiền.',
    },
  ];

  return (
    <section id="security" className="scroll-mt-20 bg-bg py-20 sm:py-24">
      <div className="mx-auto max-w-6xl px-4 sm:px-6">
        <div className="grid gap-10 lg:grid-cols-12 lg:items-center">
          <div className="space-y-6 lg:col-span-7">
            <Reveal>
              <p className="text-ds-xs font-semibold uppercase tracking-[0.14em] text-accent">
                {isEn ? 'Privacy & reliability' : 'Bảo mật & an tâm vận hành'}
              </p>
              <h2 className="mt-2 text-ds-xl sm:text-ds-2xl font-semibold tracking-tight text-fg">
                {isEn ? 'Your center data stays under your control' : 'Dữ liệu trung tâm luôn thuộc quyền kiểm soát của bạn'}
              </h2>
              <p className="mt-2 text-ds-sm sm:text-ds-base text-fg-secondary">
                {isEn
                  ? 'Clear rules on data isolation, retention, and billing - written without fine-print surprises.'
                  : 'Chính sách rõ ràng về tách biệt dữ liệu, thời gian lưu trữ và thanh toán ngay từ đầu.'}
              </p>
            </Reveal>

            <div className="space-y-3">
              {pillars.map((item, idx) => {
                const Icon = item.icon;
                return (
                  <Reveal key={item.title} delay={idx * 0.06}>
                    <Card padding="md" className="flex items-start gap-3.5">
                      <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-control bg-accent-bg text-accent">
                        <Icon className="h-4 w-4" aria-hidden="true" />
                      </span>
                      <div className="space-y-1">
                        <h3 className="text-ds-sm font-semibold text-fg">{item.title}</h3>
                        <p className="text-ds-xs sm:text-ds-sm text-fg-secondary leading-relaxed">
                          {item.desc}
                        </p>
                      </div>
                    </Card>
                  </Reveal>
                );
              })}
            </div>
          </div>

          <Reveal delay={0.1} className="lg:col-span-5">
            <MediaFrame
              src={media.src}
              alt={isEn ? media.altEn : media.altVi}
              width={media.width}
              height={media.height}
              aspectClass={media.aspectClass}
              placeholderLabel={isEn ? media.placeholderEn : media.placeholderVi}
              icon={<Building2 className="h-5 w-5" aria-hidden="true" />}
            />
          </Reveal>
        </div>
      </div>
    </section>
  );
}
