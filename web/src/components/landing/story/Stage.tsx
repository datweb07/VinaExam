import { useScroll, type MotionValue } from 'motion/react';
import { useRef, type ReactNode } from 'react';
import { cn } from '../../../lib/cn';

export type StageTone = 'light' | 'dark';

/** Dark chapters carry the `dark` class so every shared component inside them uses its dark tokens. */
export function stageClass(tone: StageTone) {
  return tone === 'dark' ? 'dark landing-stage-dark text-fg' : 'bg-bg text-fg';
}

/** A tall section whose content stays on screen while the visitor scrolls through it. */
export function PinnedScene({ tone, screens, label, children }: { tone: StageTone; screens: number; label: string; children: (progress: MotionValue<number>) => ReactNode }) {
  const ref = useRef<HTMLElement>(null);
  const { scrollYProgress } = useScroll({ target: ref, offset: ['start start', 'end end'] });
  return (
    <section ref={ref} aria-label={label} data-stage={tone} className={cn('relative', stageClass(tone))} style={{ height: `${screens * 100}svh` }}>
      <div className="sticky top-0 flex h-svh items-center overflow-clip pt-14 sm:pt-16">{children(scrollYProgress)}</div>
    </section>
  );
}

export function StaticScene({ tone, label, children }: { tone: StageTone; label: string; children: ReactNode }) {
  return <section aria-label={label} data-stage={tone} className={cn('relative py-20', stageClass(tone))}>{children}</section>;
}
