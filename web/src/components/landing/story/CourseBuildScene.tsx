import { CalendarClock, ClipboardCheck, FileText, PlayCircle, type LucideIcon } from 'lucide-react';
import { m, useTransform, type MotionValue } from 'motion/react';
import { useTranslation } from 'react-i18next';
import { PinnedScene, StaticScene } from './Stage';
import { useCanPin } from './useStageMode';

const BLOCKS: Array<{ id: string; icon: LucideIcon; from: { x: number; y: number; rotate: number } }> = [
  { id: 'video', icon: PlayCircle, from: { x: 70, y: -120, rotate: 7 } },
  { id: 'document', icon: FileText, from: { x: -46, y: 60, rotate: -6 } },
  { id: 'assignment', icon: CalendarClock, from: { x: 90, y: 90, rotate: -9 } },
  { id: 'exam', icon: ClipboardCheck, from: { x: -20, y: 170, rotate: 8 } },
];

/** Loose lesson blocks fall into an ordered course as the visitor scrolls. */
export function CourseBuildScene() {
  const { t } = useTranslation();
  const canPin = useCanPin();
  const label = t('landing.story.course.label');
  if (!canPin) return <StaticScene tone="light" label={label}><Scene /></StaticScene>;
  return <PinnedScene tone="light" screens={2.2} label={label}>{(progress) => <Scene progress={progress} />}</PinnedScene>;
}

function Scene({ progress }: { progress?: MotionValue<number> }) {
  const { t } = useTranslation();
  return (
    <div className="mx-auto grid w-full max-w-6xl items-center gap-8 px-4 sm:px-6 lg:grid-cols-2 lg:gap-16">
      <div>
        <h3 className="text-balance text-2xl font-semibold leading-tight tracking-tight sm:text-4xl">{t('landing.story.course.title')}</h3>
        <p className="mt-3 max-w-md text-ds-sm text-fg-secondary sm:text-ds-base">{t('landing.story.course.body')}</p>
      </div>
      <div className="rounded-card border border-border bg-surface p-4 sm:p-6">
        <div className="flex items-center justify-between gap-3">
          <p className="text-ds-sm font-semibold sm:text-ds-base">{t('landing.story.course.section')}</p>
          <span className="shrink-0 text-ds-xs text-fg-secondary">{t('landing.story.sample')}</span>
        </div>
        <ol className="mt-4 space-y-2.5">
          {BLOCKS.map((block, i) => (
            <li key={block.id} className="relative rounded-control">
              <span aria-hidden="true" className="absolute inset-0 rounded-control border border-dashed border-border-strong" />
              {progress ? <FallingBlock block={block} index={i} progress={progress} /> : <Block block={block} />}
            </li>
          ))}
        </ol>
      </div>
    </div>
  );
}

function FallingBlock({ block, index, progress }: { block: (typeof BLOCKS)[number]; index: number; progress: MotionValue<number> }) {
  const range = [0.08 + index * 0.14, 0.3 + index * 0.14];
  const x = useTransform(progress, range, [`${block.from.x}%`, '0%']);
  const y = useTransform(progress, range, [block.from.y, 0]);
  const rotate = useTransform(progress, range, [block.from.rotate, 0]);
  return <m.div style={{ x, y, rotate, zIndex: BLOCKS.length - index }} className="relative"><Block block={block} /></m.div>;
}

function Block({ block }: { block: (typeof BLOCKS)[number] }) {
  const { t } = useTranslation();
  const Icon = block.icon;
  return (
    <div className="flex items-center gap-3 rounded-control border border-border bg-bg px-3 py-3">
      <Icon className="h-5 w-5 shrink-0 text-accent" aria-hidden="true" />
      <div className="min-w-0">
        <p className="truncate text-ds-sm font-medium">{t(`landing.story.course.${block.id}.name`)}</p>
        <p className="truncate text-ds-xs text-fg-secondary">{t(`landing.story.course.${block.id}.detail`)}</p>
      </div>
    </div>
  );
}
