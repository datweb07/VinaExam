import { Fragment, lazy, Suspense, useMemo } from 'react';
import { splitMath } from '../../lib/math';

const KatexSpan = lazy(() => import('./KatexSpan'));

/** Text with LaTeX formulas. The formula library is downloaded only when a text really contains one. */
export function MathText({ children }: { children: string | null | undefined }) {
  const parts = useMemo(() => splitMath(children ?? ''), [children]);
  if (parts.every((p) => p.kind === 'text')) return <>{children}</>;
  return (
    <Suspense fallback={children}>
      {parts.map((p, i) => (p.kind === 'text' ? <Fragment key={i}>{p.value}</Fragment> : <KatexSpan key={i} value={p.value} isBlock={p.kind === 'block'} />))}
    </Suspense>
  );
}
