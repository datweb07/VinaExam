import { Image as ImageIcon } from 'lucide-react';
import { useState, type ReactNode } from 'react';
import { cn } from '../../lib/cn';

interface MediaFrameProps {
  src: string;
  alt: string;
  width: number;
  height: number;
  aspectClass: string;
  placeholderLabel: string;
  priority?: boolean;
  icon?: ReactNode;
  className?: string;
}

/**
 * Brand-aligned photo frame:
 * - Applies monochrome grayscale + subtle royal-blue multiply tint to keep the
 *   Charcoal / Ivory / Royal Blue palette cohesive in both light & dark modes.
 * - Gracefully falls back to a proportioned surface placeholder until the
 *   real `.webp` asset is dropped into `web/public/landing/`.
 */
export function MediaFrame({
  src,
  alt,
  width,
  height,
  aspectClass,
  placeholderLabel,
  priority = false,
  icon,
  className,
}: MediaFrameProps) {
  const [failed, setFailed] = useState(false);

  return (
    <div
      className={cn(
        'relative overflow-hidden rounded-card border border-border bg-surface',
        aspectClass,
        className
      )}
    >
      {!failed ? (
        <img
          src={src}
          alt={alt}
          width={width}
          height={height}
          loading={priority ? 'eager' : 'lazy'}
          decoding={priority ? 'sync' : 'async'}
          {...{ fetchpriority: priority ? 'high' : 'auto' }}
          onError={() => setFailed(true)}
          className="h-full w-full object-cover"
        />
      ) : (
        <div
          role="img"
          aria-label={alt}
          className="flex h-full w-full flex-col items-center justify-center gap-2.5 px-6 text-center bg-surface"
        >
          <span className="flex h-11 w-11 items-center justify-center rounded-card border border-border bg-bg text-fg-secondary">
            {icon ?? <ImageIcon className="h-5 w-5" aria-hidden="true" />}
          </span>
          <span className="text-ds-xs font-medium text-fg-secondary max-w-[240px]">
            {placeholderLabel}
          </span>
        </div>
      )}
    </div>
  );
}
