import { m, useTransform, type MotionValue } from 'motion/react';
import { useTranslation } from 'react-i18next';
import { cn } from '../../../lib/cn';
import { PinnedScene, StaticScene } from './Stage';
import { useCanPin } from './useStageMode';

const BEATS = ['matrix', 'papers', 'watch', 'results'] as const;
type Beat = (typeof BEATS)[number];

// Sample data: 28 students, 40 questions spread over 7 topics and 4 levels.
const MATRIX = [2, 3, 2, 2, 2, 2, 2, 2, 2, 1, 2, 2, 1, 2, 1, 1, 1, 2, 1, 1, 1, 1, 1, 0, 1, 1, 0, 1];
const SCORES = [8.5, 7, 9, 6.5, 7.5, 8, 5.5, 9.5, 7, 6, 8, 7.5, 6.5, 8.5, 7, 9, 5, 7.5, 8, 6, 7, 8.5, 6.5, 7, 9, 8, 7.5, 6];
const FLAGGED = 16;
const SUBMITTED = [2, 7, 24];

/** One 28-cell frame that changes meaning four times: question matrix, exam papers, live monitoring, scores. */
export function ExamDayScene() {
  const { t } = useTranslation();
  const canPin = useCanPin();
  const label = t('landing.story.exam.label');

  if (!canPin) {
    return (
      <StaticScene tone="dark" label={label}>
        <div className="mx-auto grid max-w-6xl gap-12 px-4 sm:px-6 md:grid-cols-2">
          {BEATS.map((beat, i) => (
            <div key={beat} className="space-y-4">
              <Caption beat={beat} index={i} />
              <Frame><Cells beat={beat} /></Frame>
            </div>
          ))}
        </div>
      </StaticScene>
    );
  }
  return (
    <PinnedScene tone="dark" screens={4} label={label}>
      {(progress) => <PinnedExam progress={progress} />}
    </PinnedScene>
  );
}

function PinnedExam({ progress }: { progress: MotionValue<number> }) {
  return (
    <div className="mx-auto grid w-full max-w-6xl items-center gap-6 px-4 sm:px-6 lg:grid-cols-[5fr_7fr] lg:gap-14">
      <div className="relative min-h-[8.5rem] pl-5 sm:min-h-[11rem]">
        <span aria-hidden="true" className="absolute inset-y-0 left-0 w-px bg-border" />
        <m.span aria-hidden="true" style={{ scaleY: progress }} className="absolute inset-y-0 left-0 w-px origin-top bg-neon" />
        {BEATS.map((beat, i) => <Layer key={beat} index={i} progress={progress} isText className="absolute inset-0 left-5 flex items-center"><Caption beat={beat} index={i} /></Layer>)}
      </div>
      <Frame>
        <div className="relative">
          <div className="invisible" aria-hidden="true"><Cells beat="matrix" /></div>
          {BEATS.map((beat, i) => <Layer key={beat} index={i} progress={progress} className="absolute inset-0"><Cells beat={beat} /></Layer>)}
          <Sweep progress={progress} />
        </div>
      </Frame>
    </div>
  );
}

/** Beat i holds during its quarter of the scroll. Pictures cross-fade; text leaves before the next text arrives, so lines never overlap. */
function Layer({ index, progress, isText = false, className, children }: { index: number; progress: MotionValue<number>; isText?: boolean; className: string; children: React.ReactNode }) {
  // The browser runs these on its own scroll timeline, so every offset must stay within 0..1.
  const start = index / BEATS.length;
  const end = (index + 1) / BEATS.length;
  const [near, far] = isText ? [0.002, 0.025] : [-0.02, 0.02];
  const points: Array<[offset: number, opacity: number]> = [
    ...(index === 0 ? [[0, 1]] : [[start + near, 0], [start + far, 1]]) as Array<[number, number]>,
    ...(index === BEATS.length - 1 ? [[1, 1]] : [[end - far, 1], [end - near, 0]]) as Array<[number, number]>,
  ];
  const opacity = useTransform(progress, points.map(([offset]) => offset), points.map(([, value]) => value));
  return <m.div style={{ opacity }} className={className}>{children}</m.div>;
}

/** The light crosses the frame exactly when one beat hands over to the next. */
function Sweep({ progress }: { progress: MotionValue<number> }) {
  const x = useTransform(progress, [0.2, 0.3, 0.3001, 0.45, 0.55, 0.5501, 0.7, 0.8], ['-120%', '520%', '-120%', '-120%', '520%', '-120%', '-120%', '520%']);
  return (
    <div aria-hidden="true" className="pointer-events-none absolute -inset-4 overflow-clip">
      <m.div style={{ x }} className="h-full w-1/5 bg-gradient-to-r from-transparent via-white/20 to-transparent" />
    </div>
  );
}

function Caption({ beat, index }: { beat: Beat; index: number }) {
  const { t } = useTranslation();
  return (
    <div>
      <p className="font-mono text-ds-sm text-neon">0{index + 1}</p>
      <h3 className="mt-1.5 text-balance text-2xl font-semibold leading-tight tracking-tight sm:mt-3 sm:text-4xl">{t(`landing.story.exam.${beat}.title`)}</h3>
      <p className="mt-2 max-w-md text-ds-sm text-fg-secondary sm:mt-3 sm:text-ds-base">{t(`landing.story.exam.${beat}.body`)}</p>
    </div>
  );
}

function Frame({ children }: { children: React.ReactNode }) {
  const { t } = useTranslation();
  return (
    <div className="overflow-clip rounded-card border border-border bg-surface">
      <div className="flex items-center justify-between gap-3 border-b border-border px-4 py-2.5 text-ds-xs text-fg-secondary">
        <span className="truncate">{t('landing.story.exam.frame')}</span>
        <span className="shrink-0">{t('landing.story.sample')}</span>
      </div>
      <div className="p-4">{children}</div>
    </div>
  );
}

function Cells({ beat }: { beat: Beat }) {
  const { t, i18n } = useTranslation();
  return (
    <div role="img" aria-label={t(`landing.story.exam.${beat}.alt`)}>
      <div className="grid grid-cols-7 gap-1.5 sm:gap-2" aria-hidden="true">
        {MATRIX.map((count, i) => <Cell key={i} beat={beat} index={i} count={count} locale={i18n.language} />)}
      </div>
      <p className="mt-3 text-ds-xs text-fg-secondary" aria-hidden="true">{t(`landing.story.exam.${beat}.legend`)}</p>
    </div>
  );
}

function Cell({ beat, index, count, locale }: { beat: Beat; index: number; count: number; locale: string }) {
  const base = 'relative flex aspect-square items-center justify-center overflow-clip rounded-md border text-[11px] tabular-nums sm:text-ds-sm';
  if (beat === 'matrix') {
    return <span className={cn(base, 'border-border text-fg')} style={{ backgroundColor: `rgb(19 75 206 / ${0.12 + count * 0.2})` }}>{count || ''}</span>;
  }
  if (beat === 'papers') {
    return (
      <span className={cn(base, 'flex-col gap-1 border-border bg-fg text-bg')}>
        <b className="font-semibold">{101 + index}</b>
        <i className="hidden h-0.5 w-1/2 bg-bg opacity-30 sm:block" />
        <i className="hidden h-0.5 w-1/3 bg-bg opacity-30 sm:block" />
      </span>
    );
  }
  if (beat === 'watch') {
    const isFlagged = index === FLAGGED;
    const isSubmitted = SUBMITTED.includes(index);
    return (
      <span className={cn(base, isFlagged ? 'border-warning text-warning' : isSubmitted ? 'border-neon text-neon' : 'border-border text-fg-secondary')}>
        {isFlagged ? '!' : isSubmitted ? '✓' : `${10 + ((index * 7) % 27)}`}
      </span>
    );
  }
  const score = SCORES[index];
  return (
    <span className={cn(base, 'border-border text-fg')}>
      <i className={cn('absolute inset-x-0 bottom-0 opacity-25', score >= 8 ? 'bg-neon' : 'bg-accent')} style={{ height: `${score * 10}%` }} />
      <span className="relative">{score.toLocaleString(locale === 'vi' ? 'vi-VN' : 'en-US')}</span>
    </span>
  );
}
