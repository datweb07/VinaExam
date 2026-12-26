import { m } from 'motion/react';
import type { ReactNode } from 'react';
import { LANDING_DURATION, LANDING_EASE, LANDING_VIEWPORT } from './motion';
import { useLandingReducedMotion } from './story/useStageMode';

interface RevealProps {
  children: ReactNode;
  className?: string;
  delay?: number;
  y?: number;
  variant?: 'fade-up' | 'fade-left' | 'fade-right' | 'scale-in' | 'flip-in';
}

export function Reveal({ children, className, delay = 0, y = 16, variant = 'fade-up' }: RevealProps) {
  const reduced = useLandingReducedMotion();

  if (reduced) {
    return <div className={className}>{children}</div>;
  }

  return (
    <m.div
      initial={{ opacity: 0, x: variant === 'fade-left' ? 22 : variant === 'fade-right' ? -22 : 0, y: variant === 'fade-up' ? y : 0, scale: variant === 'scale-in' ? .96 : 1, rotateX: variant === 'flip-in' ? 8 : 0 }}
      whileInView={{ opacity: 1, x: 0, y: 0, scale: 1, rotateX: 0 }}
      viewport={LANDING_VIEWPORT}
      transition={{ duration: LANDING_DURATION.base, delay, ease: LANDING_EASE }}
      className={className}
    >
      {children}
    </m.div>
  );
}
