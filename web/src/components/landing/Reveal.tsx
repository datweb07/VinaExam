import { m, useReducedMotion } from 'motion/react';
import type { ReactNode } from 'react';
import { LANDING_DURATION, LANDING_EASE, LANDING_VIEWPORT } from './motion';

interface RevealProps {
  children: ReactNode;
  className?: string;
  delay?: number;
  y?: number;
}

export function Reveal({ children, className, delay = 0, y = 16 }: RevealProps) {
  const reduced = useReducedMotion();

  if (reduced) {
    return <div className={className}>{children}</div>;
  }

  return (
    <m.div
      initial={{ opacity: 0, y }}
      whileInView={{ opacity: 1, y: 0 }}
      viewport={LANDING_VIEWPORT}
      transition={{ duration: LANDING_DURATION.base, delay, ease: LANDING_EASE }}
      className={className}
    >
      {children}
    </m.div>
  );
}
