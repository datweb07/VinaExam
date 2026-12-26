import { m, useScroll, useTransform } from 'motion/react';
import { useRef } from 'react';
import { cn } from '../../../lib/cn';
import { stageClass, type StageTone } from './Stage';
import { useCanPin, useMediaQuery } from './useStageMode';

interface Slate { lead: string; title: string }

interface ChapterWipeProps {
  from: StageTone;
  to: StageTone;
  /** The side the new chapter comes from. */
  enters: 'right' | 'left';
  closing: Slate;
  opening: Slate & { index: string };
}

/** Share of the scroll during which the edge travels. Before it the old chapter rests, after it the new one can be read. */
export const WIPE_RANGE = [0.15, 0.75] as const;

/**
 * Chapter transition: a window onto the next chapter slides across the screen. The window and its content move in
 * opposite directions, so the words stand still and are uncovered by the edge. Position depends only on the scroll
 * offset, so scrolling back plays it in reverse. Neither layer holds links or buttons, so nothing covered can take focus.
 */
export function ChapterWipe({ from, to, enters, closing, opening }: ChapterWipeProps) {
  const ref = useRef<HTMLDivElement>(null);
  const canPin = useCanPin();
  const isWide = useMediaQuery('(min-width: 768px)');
  const { scrollYProgress } = useScroll({ target: ref, offset: ['start start', 'end end'] });
  const side = enters === 'right' ? 1 : -1;
  const range = [...WIPE_RANGE];
  const windowX = useTransform(scrollYProgress, range, [`${side * 100}%`, '0%']);
  const contentX = useTransform(scrollYProgress, range, [`${side * -100}%`, '0%']);
  const oldX = useTransform(scrollYProgress, range, ['0%', `${side * -10}%`]);
  const oldScale = useTransform(scrollYProgress, range, [1, 0.96]);
  const edgeOpacity = useTransform(scrollYProgress, [WIPE_RANGE[0], WIPE_RANGE[0] + 0.02, WIPE_RANGE[1] - 0.02, WIPE_RANGE[1]], [0, 1, 1, 0]);

  if (!canPin) {
    return (
      <div ref={ref}>
        <div data-stage={from} className={cn('py-16', stageClass(from))}><ClosingSlate {...closing} /></div>
        <div data-stage={to} className={cn('py-20', stageClass(to))}><OpeningSlate {...opening} /></div>
      </div>
    );
  }

  return (
    <div ref={ref} data-wipe={enters} className="relative" style={{ height: isWide ? '220svh' : '170svh' }}>
      <div className="sticky top-0 h-svh overflow-clip">
        <div data-stage={from} className={cn('absolute inset-0 overflow-clip', stageClass(from))}>
          <m.div style={{ x: oldX, scale: oldScale }} className="flex h-full items-center"><ClosingSlate {...closing} /></m.div>
        </div>
        <m.div data-stage={to} style={{ x: windowX }} className={cn('absolute inset-0 overflow-clip', stageClass(to))}>
          <m.div style={{ x: contentX }} className="flex h-full items-center"><OpeningSlate {...opening} /></m.div>
          <m.i aria-hidden="true" style={{ opacity: edgeOpacity }} className={cn('absolute inset-y-0 w-0.5 bg-accent-solid', enters === 'right' ? 'left-0' : 'right-0')} />
        </m.div>
      </div>
    </div>
  );
}

function ClosingSlate({ lead, title }: Slate) {
  return (
    <div className="mx-auto w-full max-w-6xl px-4 sm:px-6">
      <p className="text-ds-sm text-fg-secondary">{lead}</p>
      <p className="mt-3 max-w-3xl text-balance text-3xl font-semibold leading-tight tracking-tight sm:text-5xl">{title}</p>
    </div>
  );
}

function OpeningSlate({ lead, title, index }: Slate & { index: string }) {
  return (
    <div className="relative mx-auto w-full max-w-6xl px-4 sm:px-6">
      <span aria-hidden="true" className="absolute bottom-full right-4 select-none text-[34vw] font-semibold leading-[.8] tabular-nums opacity-[.07] sm:right-6 sm:text-[22vw] md:bottom-auto md:top-1/2 md:-translate-y-1/2">{index}</span>
      <h2 className="relative max-w-4xl text-balance text-4xl font-semibold leading-tight tracking-tight sm:text-6xl">{title}</h2>
      <p className="relative mt-5 max-w-xl text-ds-base text-fg-secondary sm:text-lg">{lead}</p>
    </div>
  );
}
