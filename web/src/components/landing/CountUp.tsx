import { useInView, useReducedMotion } from 'motion/react';
import { useEffect, useMemo, useRef, useState } from 'react';

interface CountUpProps {
  value: number;
  locale: 'vi' | 'en';
  durationMs?: number;
  suffix?: string;
  className?: string;
}

export function CountUp({ value, locale, durationMs = 700, suffix = '', className }: CountUpProps) {
  const ref = useRef<HTMLSpanElement | null>(null);
  const inView = useInView(ref, { once: true, amount: 0.4 });
  const reduced = useReducedMotion();
  const [display, setDisplay] = useState<number>(reduced ? value : 0);

  const formatter = useMemo(
    () => new Intl.NumberFormat(locale === 'en' ? 'en-US' : 'vi-VN'),
    [locale]
  );

  useEffect(() => {
    if (reduced) {
      setDisplay(value);
      return;
    }
    if (!inView) return;

    let rafId = 0;
    const start = performance.now();

    const tick = (now: number) => {
      const elapsed = now - start;
      const progress = Math.min(1, elapsed / durationMs);
      // Ease-out cubic
      const eased = 1 - Math.pow(1 - progress, 3);
      setDisplay(Math.round(eased * value));
      if (progress < 1) {
        rafId = requestAnimationFrame(tick);
      } else {
        setDisplay(value);
      }
    };

    rafId = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(rafId);
  }, [inView, value, durationMs, reduced]);

  return (
    <span ref={ref} className={className}>
      {formatter.format(display)}
      {suffix}
    </span>
  );
}
