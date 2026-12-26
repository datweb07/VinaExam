import { m, useMotionValue, useScroll, useSpring } from 'motion/react';
import { useRef, type ReactNode } from 'react';
import { cn } from '../../lib/cn';
import { useLandingReducedMotion } from './story/useStageMode';

export function Tilt3D({ children, className, intensity = 8 }: { children: ReactNode; className?: string; intensity?: number }) {
  const ref = useRef<HTMLDivElement>(null); const rx = useSpring(useMotionValue(0), { stiffness: 180, damping: 22 }); const ry = useSpring(useMotionValue(0), { stiffness: 180, damping: 22 }); const reduced = useLandingReducedMotion();
  const move = (e: React.PointerEvent<HTMLDivElement>) => { if (reduced || matchMedia('(pointer: coarse)').matches || !ref.current) return; const r = ref.current.getBoundingClientRect(); rx.set(((e.clientY-r.top)/r.height-.5)*-intensity); ry.set(((e.clientX-r.left)/r.width-.5)*intensity); };
  const reset = () => { rx.set(0); ry.set(0); };
  return <m.div ref={ref} onPointerMove={move} onPointerLeave={reset} style={{ rotateX: rx, rotateY: ry, transformPerspective: 1000 }} className={cn('relative transform-gpu', className)}>{children}<div aria-hidden="true" className="pointer-events-none absolute inset-0 rounded-[inherit] bg-[radial-gradient(circle_at_30%_20%,rgba(255,255,255,.16),transparent_40%)]" /></m.div>;
}

export function ScrollStage({ children, className, height = '300vh' }: { children: (progress: ReturnType<typeof useScroll>['scrollYProgress']) => ReactNode; className?: string; height?: string }) {
  const ref = useRef<HTMLDivElement>(null); const { scrollYProgress } = useScroll({ target: ref, offset: ['start start', 'end end'] }); const reduced = useLandingReducedMotion();
  return <section ref={ref} className={cn('landing-scroll-stage relative', reduced && 'min-h-0', className)} style={{ height: reduced ? 'auto' : height }}><div className={cn('sticky top-0 flex min-h-screen items-center justify-center overflow-visible max-md:static max-md:min-h-0', reduced && 'static min-h-0')}>{children(scrollYProgress)}</div></section>;
}
