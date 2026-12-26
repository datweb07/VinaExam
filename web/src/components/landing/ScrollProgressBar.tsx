import { m, useScroll, useSpring } from 'motion/react';
import { useLandingReducedMotion } from './story/useStageMode';

export function ScrollProgressBar() {
  const reduced = useLandingReducedMotion();
  const { scrollYProgress } = useScroll();
  const scaleX = useSpring(scrollYProgress, {
    stiffness: 240,
    damping: 32,
    restDelta: 0.001,
  });

  if (reduced) return null;

  return (
    <m.div
      aria-hidden="true"
      style={{ scaleX }}
      className="h-[2px] w-full origin-left bg-gradient-to-r from-accent-solid via-blue-500 to-neon"
    />
  );
}
