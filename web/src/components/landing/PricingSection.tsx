import { Check, Sparkles } from 'lucide-react';
import { AnimatePresence, m, useReducedMotion } from 'motion/react';
import { Link } from 'react-router-dom';
import { LANDING_FACTS } from '../../config/landingFacts';
import { formatPlanPrice, type LandingPlanConfig } from '../../config/legalEntity';
import { cn } from '../../lib/cn';
import type { UserRole } from '../../lib/types';
import { Badge, Button, Card, CardSkeleton } from '../ui';
import { LANDING_DURATION, LANDING_EASE } from './motion';
import { Reveal } from './Reveal';

interface PricingSectionProps {
  isEn: boolean;
  locale: 'vi' | 'en';
  to: (path: string) => string;
  userRole?: UserRole;
  billingCycle: 'monthly' | 'yearly';
  onBillingCycleChange: (cycle: 'monthly' | 'yearly') => void;
  isLoading: boolean;
  plans: LandingPlanConfig[];
}

export function PricingSection({
  isEn,
  locale,
  to,
  userRole,
  billingCycle,
  onBillingCycleChange,
  isLoading,
  plans,
}: PricingSectionProps) {
  const reduced = useReducedMotion();

  return (
    <section
      id="pricing"
      className="scroll-mt-20 border-y border-border bg-surface py-20 sm:py-24"
    >
      <div className="mx-auto max-w-6xl px-4 sm:px-6">
        <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-6 mb-10">
          <Reveal className="max-w-xl">
            <p className="text-ds-xs font-semibold uppercase tracking-[0.14em] text-accent">
              {isEn ? 'Pricing' : 'Gói dịch vụ'}
            </p>
            <h2 className="mt-2 text-ds-xl sm:text-ds-2xl font-semibold tracking-tight text-fg">
              {isEn ? 'Simple, transparent plans' : 'Bảng giá rõ ràng theo quy mô trung tâm'}
            </h2>
            <p className="mt-2 text-ds-sm sm:text-ds-base text-fg-secondary">
              {isEn
                ? `Start with a ${LANDING_FACTS.trialDays}-day full-featured free trial. Upgrade anytime via VietQR bank transfer.`
                : `Bắt đầu với ${LANDING_FACTS.trialDays} ngày dùng thử miễn phí đầy đủ tính năng. Nâng cấp bất cứ lúc nào qua chuyển khoản VietQR.`}
            </p>
          </Reveal>

          {/* Monthly / Yearly Toggle */}
          <div
            role="group"
            aria-label={isEn ? 'Billing cycle' : 'Chu kỳ thanh toán'}
            className="inline-flex items-center rounded-pill border border-border bg-bg p-1 text-ds-xs self-start"
          >
            <button
              type="button"
              aria-pressed={billingCycle === 'monthly'}
              onClick={() => onBillingCycleChange('monthly')}
              className={cn(
                'rounded-pill px-3.5 py-1.5 font-medium transition-colors',
                billingCycle === 'monthly'
                  ? 'bg-primary text-primary-fg'
                  : 'text-fg-secondary hover:text-fg'
              )}
            >
              {isEn ? 'Monthly' : 'Hàng tháng'}
            </button>
            <button
              type="button"
              aria-pressed={billingCycle === 'yearly'}
              onClick={() => onBillingCycleChange('yearly')}
              className={cn(
                'rounded-pill px-3.5 py-1.5 font-medium transition-colors flex items-center gap-1.5',
                billingCycle === 'yearly'
                  ? 'bg-primary text-primary-fg'
                  : 'text-fg-secondary hover:text-fg'
              )}
            >
              <span>{isEn ? 'Yearly' : 'Hàng năm'}</span>
              <span className="rounded-pill bg-success-bg px-1.5 py-0.5 text-[10px] font-semibold text-success">
                -{LANDING_FACTS.yearlyDiscountPercent}%
              </span>
            </button>
          </div>
        </div>

        <div className="grid gap-6 lg:grid-cols-3">
          {isLoading ? (
            <>
              <CardSkeleton rows={6} />
              <CardSkeleton rows={6} />
              <CardSkeleton rows={6} />
            </>
          ) : (
            plans.map((plan, idx) => {
              const features = isEn ? plan.featuresEn : plan.featuresVi;
              const ctaPath =
                plan.code === 'free'
                  ? to('/signup')
                  : userRole === 'Admin'
                    ? to('/admin/billing')
                    : `${to('/signup')}?plan=${plan.code}`;

              return (
                <Reveal key={plan.code} delay={idx * 0.06} className="h-full">
                  <Card
                    padding="lg"
                    className={cn(
                      'flex h-full flex-col justify-between space-y-6 bg-bg transition-all duration-200 hover:-translate-y-0.5',
                    plan.popular ? 'landing-neon-border border-2 border-accent landing-neon-glow' : 'hover:border-border-strong'
                    )}
                  >
                    <div className="space-y-4">
                      <div className="flex items-center justify-between gap-2">
                        <h3 className="text-ds-lg font-semibold text-fg flex items-center gap-1.5">
                          {plan.code === 'max' && (
                            <Sparkles className="h-4 w-4 text-accent" aria-hidden="true" />
                          )}
                          {plan.name}
                        </h3>
                        {plan.popular && (
                          <Badge tone="accent">{isEn ? plan.badgeEn : plan.badgeVi}</Badge>
                        )}
                      </div>

                      <div className="min-h-[62px]">
                        <div className="flex items-baseline gap-1 overflow-hidden">
                          <AnimatePresence mode="wait" initial={false}>
                            <m.span
                              key={`${plan.code}-${billingCycle}-${locale}`}
                              initial={reduced ? false : { opacity: 0, y: 8 }}
                              animate={{ opacity: 1, y: 0 }}
                              exit={reduced ? undefined : { opacity: 0, y: -8 }}
                              transition={{ duration: LANDING_DURATION.fast, ease: LANDING_EASE }}
                              className="inline-block text-3xl font-semibold text-fg tabular-nums"
                            >
                              {formatPlanPrice(plan, billingCycle, locale)}
                            </m.span>
                          </AnimatePresence>
                          {plan.monthlyVnd > 0 && (
                            <span className="text-ds-xs text-fg-secondary">
                              /{isEn ? 'month' : 'tháng'}
                            </span>
                          )}
                        </div>

                        <AnimatePresence initial={false}>
                          {billingCycle === 'yearly' && plan.monthlyVnd > 0 && (
                            <m.p
                              initial={reduced ? false : { opacity: 0, y: -4 }}
                              animate={{ opacity: 1, y: 0 }}
                              exit={reduced ? undefined : { opacity: 0, y: -4 }}
                              transition={{ duration: LANDING_DURATION.fast, ease: LANDING_EASE }}
                              className="mt-1 text-ds-xs font-medium text-success"
                            >
                              {isEn
                                ? `Billed annually (Save ${LANDING_FACTS.yearlyDiscountPercent}%)`
                                : `Thanh toán theo năm (Tiết kiệm ${LANDING_FACTS.yearlyDiscountPercent}%)`}
                            </m.p>
                          )}
                        </AnimatePresence>
                      </div>

                      <p className="text-ds-sm text-fg-secondary leading-relaxed">
                        {isEn ? plan.descEn : plan.descVi}
                      </p>

                      <ul className="space-y-2.5 pt-3 border-t border-border text-ds-sm text-fg">
                        {features.map((f, i) => (
                          <li key={i} className="flex items-start gap-2">
                            <Check className="h-4 w-4 text-success shrink-0 mt-0.5" aria-hidden="true" />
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
                </Reveal>
              );
            })
          )}
        </div>

        {isEn && (
          <p className="mt-5 text-center text-ds-xs text-fg-secondary">
            Note: USD prices above are indicative reference figures only. All official subscription payments are settled in Vietnamese Dong (VND) via VietQR bank transfer.
          </p>
        )}
      </div>
    </section>
  );
}
