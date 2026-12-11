import { ExternalLink, MapPin } from 'lucide-react';
import { lazy, Suspense, useEffect, useRef, useState } from 'react';
import { officeLocation } from '../config/legalEntity';

const LazyInteractiveMap = lazy(() =>
  import('./ui/map').then((mod) => ({
    default: function InnerOfficeMap({ isEn, onError }: { isEn: boolean; onError: () => void }) {
      const directionsUrl = `https://www.google.com/maps/search/?api=1&query=${officeLocation.lat},${officeLocation.lng}`;
      return (
        <mod.Map
          center={[officeLocation.lng, officeLocation.lat]}
          zoom={14}
          onError={onError}
          className="h-full w-full"
        >
          <mod.MapControls position="bottom-right" showZoom showFullscreen />
          <mod.MapMarker longitude={officeLocation.lng} latitude={officeLocation.lat}>
            <mod.MarkerContent>
              <span className="flex h-8 w-8 items-center justify-center rounded-full border-2 border-bg bg-accent-solid text-accent-solid-fg shadow-md">
                <MapPin className="h-4 w-4" aria-hidden="true" />
              </span>
              <mod.MarkerLabel position="top">VinaExam</mod.MarkerLabel>
            </mod.MarkerContent>
            <mod.MarkerPopup closeButton>
              <div className="space-y-1.5 max-w-[220px]">
                <p className="font-semibold text-fg">VinaExam HQ</p>
                <p className="text-fg-secondary leading-snug">{officeLocation.address}</p>
                <a
                  href={directionsUrl}
                  target="_blank"
                  rel="noopener noreferrer"
                  className="inline-flex items-center gap-1 font-medium text-accent hover:text-accent-hover hover:underline pt-1"
                >
                  {isEn ? 'Get Directions' : 'Chỉ đường trên Google Maps'}
                  <ExternalLink className="h-3 w-3" />
                </a>
              </div>
            </mod.MarkerPopup>
          </mod.MapMarker>
        </mod.Map>
      );
    },
  }))
);

function isWebGlSupported(): boolean {
  try {
    const canvas = document.createElement('canvas');
    return Boolean(window.WebGLRenderingContext && (canvas.getContext('webgl') || canvas.getContext('experimental-webgl')));
  } catch {
    return false;
  }
}

export function OfficeMap({ isEn }: { isEn: boolean }) {
  const containerRef = useRef<HTMLDivElement | null>(null);
  const [isVisible, setIsVisible] = useState(false);
  const [hasError, setHasError] = useState(() => !isWebGlSupported());

  useEffect(() => {
    const node = containerRef.current;
    if (!node || hasError) return;

    const observer = new IntersectionObserver(
      (entries) => {
        if (entries.some((e) => e.isIntersecting)) {
          setIsVisible(true);
          observer.disconnect();
        }
      },
      { rootMargin: '200px' }
    );
    observer.observe(node);
    return () => observer.disconnect();
  }, [hasError]);

  const directionsUrl = `https://www.google.com/maps/search/?api=1&query=${officeLocation.lat},${officeLocation.lng}`;

  return (
    <div
      ref={containerRef}
      className="h-[260px] w-full overflow-hidden rounded-card border border-border bg-surface"
    >
      {hasError ? (
        <div className="flex h-full flex-col items-center justify-center gap-2 p-6 text-center">
          <MapPin className="h-6 w-6 text-fg-secondary" aria-hidden="true" />
          <p className="text-ds-sm font-medium text-fg">{officeLocation.address}</p>
          <a
            href={directionsUrl}
            target="_blank"
            rel="noopener noreferrer"
            className="inline-flex items-center gap-1.5 text-ds-xs font-medium text-accent hover:text-accent-hover hover:underline"
          >
            {isEn ? 'Open in Google Maps' : 'Mở chỉ đường trên Google Maps'}
            <ExternalLink className="h-3.5 w-3.5" />
          </a>
        </div>
      ) : !isVisible ? (
        <div className="flex h-full items-center justify-center bg-surface animate-pulse text-ds-xs text-fg-secondary">
          {isEn ? 'Loading interactive map...' : 'Đang chuẩn bị bản đồ...'}
        </div>
      ) : (
        <Suspense
          fallback={
            <div className="flex h-full items-center justify-center bg-surface animate-pulse text-ds-xs text-fg-secondary">
              {isEn ? 'Loading map tiles...' : 'Đang tải bản đồ...'}
            </div>
          }
        >
          <LazyInteractiveMap isEn={isEn} onError={() => setHasError(true)} />
        </Suspense>
      )}
    </div>
  );
}
