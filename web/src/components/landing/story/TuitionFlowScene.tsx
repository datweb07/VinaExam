import { BookCheck, FileText, Landmark, QrCode, type LucideIcon } from 'lucide-react';
import { m, useTransform, type MotionValue } from 'motion/react';
import { useTranslation } from 'react-i18next';
import { PinnedScene, StaticScene } from './Stage';
import { useCanPin } from './useStageMode';

const STEPS: Array<{ id: string; icon: LucideIcon }> = [
  { id: 'invoice', icon: FileText },
  { id: 'qr', icon: QrCode },
  { id: 'bank', icon: Landmark },
  { id: 'ledger', icon: BookCheck },
];
/** Scroll position at which the line reaches each step. */
const reach = (index: number) => 0.08 + index * 0.24;

/** One line is drawn from the invoice to the ledger; each step changes state when the line gets there. */
export function TuitionFlowScene() {
  const { t } = useTranslation();
  const canPin = useCanPin();
  const label = t('landing.story.tuition.label');
  if (!canPin) return <StaticScene tone="dark" label={label}><Scene /></StaticScene>;
  return <PinnedScene tone="dark" screens={2.8} label={label}>{(progress) => <Scene progress={progress} />}</PinnedScene>;
}

function Scene({ progress }: { progress?: MotionValue<number> }) {
  const { t } = useTranslation();
  return (
    <div className="mx-auto w-full max-w-6xl px-4 sm:px-6">
      <h3 className="max-w-2xl text-balance text-2xl font-semibold leading-tight tracking-tight sm:text-4xl">{t('landing.story.tuition.title')}</h3>
      <ol className="relative mt-8 grid gap-4 md:mt-16 md:grid-cols-4 md:gap-6">
        {progress && <Line progress={progress} />}
        {STEPS.map((step, i) => <Step key={step.id} step={step} index={i} progress={progress} />)}
      </ol>
      <p className="mt-6 text-ds-xs text-fg-secondary md:mt-12">{t('landing.story.sample')}</p>
    </div>
  );
}

function Line({ progress }: { progress: MotionValue<number> }) {
  const drawn = useTransform(progress, [reach(0), reach(3)], [0, 1]);
  return (
    <>
      <li aria-hidden="true" role="presentation" className="absolute left-[12.5%] right-[12.5%] top-6 hidden h-px bg-border md:block"><m.span style={{ scaleX: drawn }} className="block h-full origin-left bg-neon" /></li>
      <li aria-hidden="true" role="presentation" className="absolute bottom-10 left-6 top-6 w-px bg-border md:hidden"><m.span style={{ scaleY: drawn }} className="block h-full w-full origin-top bg-neon" /></li>
    </>
  );
}

function Step({ step, index, progress }: { step: (typeof STEPS)[number]; index: number; progress?: MotionValue<number> }) {
  const { t } = useTranslation();
  const Icon = step.icon;
  return (
    <li className="relative flex gap-4 md:flex-col md:items-center md:text-center">
      <span className="relative flex h-12 w-12 shrink-0 items-center justify-center rounded-full border border-border bg-surface text-fg-secondary">
        <Icon className="h-5 w-5" aria-hidden="true" />
        {progress ? <Reached index={index} progress={progress}><Icon className="h-5 w-5" /></Reached> : null}
      </span>
      <div className="min-w-0 md:mt-3">
        <p className="text-ds-base font-semibold sm:text-lg">{t(`landing.story.tuition.${step.id}.name`)}</p>
        <p className="mt-1 text-ds-sm text-fg-secondary">{t(`landing.story.tuition.${step.id}.detail`)}</p>
      </div>
    </li>
  );
}

function Reached({ index, progress, children }: { index: number; progress: MotionValue<number>; children: React.ReactNode }) {
  const at = reach(index);
  const opacity = useTransform(progress, [at - 0.015, at + 0.015], [0, 1]);
  return <m.span aria-hidden="true" style={{ opacity }} className="absolute -inset-px flex items-center justify-center rounded-full bg-neon text-[#0A070A]">{children}</m.span>;
}
