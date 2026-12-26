import { ChevronDown } from 'lucide-react';
import { AnimatePresence, m } from 'motion/react';
import { useLandingReducedMotion } from './story/useStageMode';
import { LANDING_FACTS } from '../../config/landingFacts';
import { legalEntity } from '../../config/legalEntity';
import { cn } from '../../lib/cn';
import { LANDING_DURATION, LANDING_EASE } from './motion';

interface FaqSectionProps {
  isEn: boolean;
  openFaq: number | null;
  onToggleFaq: (index: number) => void;
}

export function FaqSection({ isEn, openFaq, onToggleFaq }: FaqSectionProps) {
  const reduced = useLandingReducedMotion();

  const faqs = isEn
    ? [
        {
          q: `How does the ${LANDING_FACTS.trialDays}-day free trial work?`,
          a: `Every approved center gets ${LANDING_FACTS.trialDays} days of full access to exams, classes, and tuition tools with no credit card required.`,
        },
        {
          q: `What happens when the ${LANDING_FACTS.trialDays}-day trial ends?`,
          a: 'Daily operations pause until you choose a plan. Your Center Admin can still sign in to upgrade, export data, or contact support, and payment unlocks access immediately.',
        },
        {
          q: 'How long is our data kept if an account is paused?',
          a: `Paused center data is kept for ${LANDING_FACTS.lockedRetentionDays} days with email reminders sent ahead of time before permanent deletion.`,
        },
        {
          q: 'How do we pay for Pro or Max?',
          a: 'Choose a plan inside your Admin billing screen to receive a VietQR code and transfer reference. Payments are settled in VND via bank transfer and confirmed automatically.',
        },
        {
          q: 'Can we cancel or request a refund?',
          a: `There is no stored card or automatic renewal. Because a full ${LANDING_FACTS.trialDays}-day trial is provided first, activated plans are non-refundable except for duplicate transfers or billing errors.`,
        },
        {
          q: 'How do we contact support?',
          a: `Email ${legalEntity.email} or call ${legalEntity.phone} during ${legalEntity.supportHours}.`,
        },
      ]
    : [
        {
          q: `Gói dùng thử ${LANDING_FACTS.trialDays} ngày hoạt động như thế nào?`,
          a: `Mỗi trung tâm được duyệt sẽ nhận ${LANDING_FACTS.trialDays} ngày dùng đầy đủ tính năng thi trực tuyến, quản lý lớp học và học phí mà không cần thẻ thanh toán.`,
        },
        {
          q: `Hết hạn dùng thử ${LANDING_FACTS.trialDays} ngày mà chưa nâng cấp thì sao?`,
          a: 'Hoạt động hằng ngày tạm dừng cho đến khi bạn chọn gói. Quản trị viên trung tâm vẫn đăng nhập được để nâng cấp, xuất dữ liệu hoặc liên hệ hỗ trợ; thanh toán xong hệ thống mở lại ngay.',
        },
        {
          q: 'Dữ liệu được lưu giữ bao lâu sau khi bị tạm khóa?',
          a: `Dữ liệu của trung tâm bị tạm khóa được giữ trong ${LANDING_FACTS.lockedRetentionDays} ngày kèm email thông báo trước khi xóa vĩnh viễn.`,
        },
        {
          q: 'Thanh toán gói Pro hoặc Max như thế nào?',
          a: 'Quản trị viên chọn gói ngay trong mục thanh toán để nhận mã VietQR kèm nội dung chuyển khoản riêng. Giao dịch thực hiện bằng VND và kích hoạt tự động sau khi ngân hàng xác nhận.',
        },
        {
          q: 'Chính sách hủy và hoàn tiền ra sao?',
          a: `Hệ thống không lưu thẻ và không tự động trừ tiền định kỳ. Vì đã có ${LANDING_FACTS.trialDays} ngày dùng thử đầy đủ, gói đã kích hoạt không hoàn tiền trừ trường hợp chuyển trùng hoặc lỗi tính phí.`,
        },
        {
          q: 'Làm sao để liên hệ hỗ trợ?',
          a: `Gửi email về ${legalEntity.email} hoặc gọi ${legalEntity.phone} trong khung giờ ${legalEntity.supportHours}.`,
        },
      ];

  return (
    <section id="faq" className="scroll-mt-20 border-t border-border bg-surface py-20 sm:py-24">
      <div className="mx-auto max-w-4xl px-4 sm:px-6">
        <div className="text-center mb-10">
          <p className="text-ds-xs font-semibold uppercase tracking-[0.14em] text-accent">
            FAQ
          </p>
          <h2 className="mt-2 text-ds-xl sm:text-ds-2xl font-semibold tracking-tight text-fg">
            {isEn ? 'Frequently asked questions' : 'Câu hỏi thường gặp'}
          </h2>
        </div>

        <div className="divide-y divide-border rounded-card border border-border bg-bg overflow-hidden">
          {faqs.map((item, idx) => {
            const isOpen = openFaq === idx;
            const panelId = `faq-panel-${idx}`;
            return (
              <div key={item.q}>
                <button
                  type="button"
                  aria-expanded={isOpen}
                  aria-controls={panelId}
                  onClick={() => onToggleFaq(idx)}
                  className="flex w-full items-center justify-between gap-4 px-5 py-4 text-left text-ds-sm font-medium text-fg hover:bg-surface transition-colors"
                >
                  <span>{item.q}</span>
                  <ChevronDown
                    aria-hidden="true"
                    className={cn(
                      'h-4 w-4 shrink-0 text-fg-secondary transition-transform duration-200',
                      isOpen && 'rotate-180 text-accent'
                    )}
                  />
                </button>
                <AnimatePresence initial={false}>
                  {isOpen && (
                    <m.div
                      id={panelId}
                      initial={reduced ? false : { height: 0, opacity: 0 }}
                      animate={{ height: 'auto', opacity: 1 }}
                      exit={reduced ? undefined : { height: 0, opacity: 0 }}
                      transition={{ duration: LANDING_DURATION.fast, ease: LANDING_EASE }}
                      className="overflow-hidden"
                    >
                      <div className="px-5 pb-4 pt-0.5 text-ds-sm text-fg-secondary leading-relaxed">
                        {item.a}
                      </div>
                    </m.div>
                  )}
                </AnimatePresence>
              </div>
            );
          })}
        </div>
      </div>
    </section>
  );
}
