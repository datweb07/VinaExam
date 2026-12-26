import { cn } from '../../lib/cn';

/** Line pattern drawn from the class ID, so a course without a picture still looks the same every time. */
export function CourseCover({ seed, className }: { seed: string; className?: string }) {
  let hash = 0;
  for (const char of seed) hash = (hash * 31 + char.charCodeAt(0)) >>> 0;
  const cells = Array.from({ length: 24 }, (_, i) => (hash >>> (i % 16)) % 4);
  return (
    <div className={cn('overflow-hidden bg-accent-bg text-accent', className)} aria-hidden="true">
      <svg viewBox="0 0 240 80" preserveAspectRatio="xMidYMid slice" className="h-full w-full" fill="none" stroke="currentColor" strokeWidth="1.5">
        {cells.map((kind, i) => {
          const x = (i % 8) * 30;
          const y = Math.floor(i / 8) * 28;
          if (kind === 0) return <path key={i} d={`M${x} ${y + 28}A30 28 0 0 1 ${x + 30} ${y}`} opacity={0.55} />;
          if (kind === 1) return <path key={i} d={`M${x} ${y}A30 28 0 0 0 ${x + 30} ${y + 28}`} opacity={0.35} />;
          if (kind === 2) return <path key={i} d={`M${x + 4} ${y + 14}H${x + 26}`} opacity={0.45} />;
          return <circle key={i} cx={x + 15} cy={y + 14} r={5} opacity={0.4} />;
        })}
      </svg>
    </div>
  );
}
