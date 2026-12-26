import { useState } from 'react';
import { cn } from '../../lib/cn';

interface BackgroundImageProps {
  src: string; alt: string; width: number; height: number; priority?: boolean;
  fallbackSrc?: string;
  className?: string; imageClassName?: string; overlayClassName?: string;
}

/** Responsive image layer with a branded local fallback when the asset is absent. */
export function BackgroundImage({ src, alt, width, height, priority = false, fallbackSrc, className, imageClassName, overlayClassName }: BackgroundImageProps) {
  const [imageSrc, setImageSrc] = useState(src);
  const [usingFallback, setUsingFallback] = useState(false);
  return (
    <div className={cn('relative isolate overflow-hidden bg-[radial-gradient(ellipse_at_70%_20%,rgba(19,75,206,.45),transparent_45%),linear-gradient(130deg,#0A070A,#101827_55%,#06251a)]', className)} aria-hidden="true">
      {imageSrc && <img src={imageSrc} alt={alt} width={width} height={height} loading={priority ? 'eager' : 'lazy'} decoding="async" {...{ fetchpriority: priority ? 'high' : 'auto' }} onError={() => { if (fallbackSrc && !usingFallback) { setImageSrc(fallbackSrc); setUsingFallback(true); } else { setImageSrc(''); } }} className={cn('absolute inset-0 h-full w-full object-cover', imageClassName)} />}
      <div className={cn('absolute inset-0', overlayClassName ?? 'bg-gradient-to-r from-[#0A070A]/90 via-[#0A070A]/60 to-[#0A070A]/25')} />
    </div>
  );
}
