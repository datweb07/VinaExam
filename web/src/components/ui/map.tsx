import * as maplibregl from 'maplibre-gl';
import type { MapOptions, MarkerOptions, PopupOptions } from 'maplibre-gl';
import maplibreWorkerUrl from 'maplibre-gl/dist/maplibre-gl-worker.mjs?url';
import 'maplibre-gl/dist/maplibre-gl.css';

// MapLibre GL v6 loads its worker as a separate ES module; point it to the Vite-bundled asset URL
// so SPA rewrites on Vercel/Nginx do not return index.html (text/html) for the worker script.
maplibregl.setWorkerUrl(maplibreWorkerUrl);
import { Compass, Locate, Maximize2, Minus, Plus } from 'lucide-react';
import {
  createContext,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from 'react';
import { createPortal } from 'react-dom';
import { cn } from '../../lib/cn';

const CARTO_LIGHT_STYLE = 'https://basemaps.cartocdn.com/gl/positron-gl-style/style.json';
const CARTO_DARK_STYLE = 'https://basemaps.cartocdn.com/gl/dark-matter-gl-style/style.json';

interface MapContextValue {
  map: maplibregl.Map | null;
  isLoaded: boolean;
}

const MapContext = createContext<MapContextValue | null>(null);

export function useMap(): MapContextValue {
  const ctx = useContext(MapContext);
  if (!ctx) throw new Error('useMap must be used within a Map component');
  return ctx;
}

function detectDocumentTheme(): 'light' | 'dark' {
  if (typeof document === 'undefined') return 'light';
  return document.documentElement.classList.contains('dark') ? 'dark' : 'light';
}

export interface MapProps extends Omit<MapOptions, 'container' | 'style'> {
  children?: ReactNode;
  className?: string;
  theme?: 'light' | 'dark';
  styles?: { light?: string | maplibregl.StyleSpecification; dark?: string | maplibregl.StyleSpecification };
  loading?: boolean;
  onError?: () => void;
}

export function Map({
  children,
  className,
  theme,
  styles,
  loading = false,
  onError,
  center = [106.700806, 10.776889],
  zoom = 14,
  ...options
}: MapProps) {
  const containerRef = useRef<HTMLDivElement | null>(null);
  const mapRef = useRef<maplibregl.Map | null>(null);
  const isLoadedRef = useRef(false);
  const [isLoaded, setIsLoaded] = useState(false);
  const [resolvedTheme, setResolvedTheme] = useState<'light' | 'dark'>(() => theme ?? detectDocumentTheme());

  useEffect(() => {
    if (theme) {
      setResolvedTheme(theme);
      return;
    }
    const observer = new MutationObserver(() => setResolvedTheme(detectDocumentTheme()));
    observer.observe(document.documentElement, { attributes: true, attributeFilter: ['class'] });
    return () => observer.disconnect();
  }, [theme]);

  const mapStyle = useMemo(() => {
    if (resolvedTheme === 'dark') {
      return styles?.dark ?? CARTO_DARK_STYLE;
    }
    return styles?.light ?? CARTO_LIGHT_STYLE;
  }, [resolvedTheme, styles]);

  const appliedStyleRef = useRef<string | maplibregl.StyleSpecification | null>(null);

  useEffect(() => {
    const container = containerRef.current;
    if (!container) return;

    try {
      appliedStyleRef.current = mapStyle;
      const instance = new maplibregl.Map({
        container,
        style: mapStyle,
        center,
        zoom,
        attributionControl: { compact: true },
        ...options,
      });
      mapRef.current = instance;
      instance.on('load', () => {
        isLoadedRef.current = true;
        setIsLoaded(true);
      });
      instance.on('error', (evt) => {
        const err = evt?.error as { name?: string; status?: number } | undefined;
        // Ignore aborted requests (e.g. theme switch) and non-fatal single-tile warnings once loaded.
        if (err?.name === 'AbortError' || isLoadedRef.current) {
          return;
        }
        onError?.();
      });

      return () => {
        isLoadedRef.current = false;
        setIsLoaded(false);
        instance.remove();
        mapRef.current = null;
        appliedStyleRef.current = null;
      };
    } catch {
      onError?.();
      return undefined;
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  useEffect(() => {
    const map = mapRef.current;
    if (!map || appliedStyleRef.current === mapStyle) return;
    appliedStyleRef.current = mapStyle;
    map.setStyle(mapStyle);
  }, [mapStyle]);

  return (
    <MapContext.Provider value={{ map: mapRef.current, isLoaded }}>
      <div className={cn('relative h-full w-full overflow-hidden', className)}>
        <div ref={containerRef} className="h-full w-full" />
        {(loading || !isLoaded) && (
          <div className="pointer-events-none absolute inset-0 flex items-center justify-center bg-surface/60">
            <div className="h-5 w-5 animate-spin rounded-full border-2 border-primary border-t-transparent" />
          </div>
        )}
        {isLoaded && children}
      </div>
    </MapContext.Provider>
  );
}

export interface MapControlsProps {
  position?: 'top-left' | 'top-right' | 'bottom-left' | 'bottom-right';
  showZoom?: boolean;
  showCompass?: boolean;
  showLocate?: boolean;
  showFullscreen?: boolean;
  className?: string;
  onLocate?: (coords: { longitude: number; latitude: number }) => void;
}

const positionClasses: Record<NonNullable<MapControlsProps['position']>, string> = {
  'top-left': 'top-2.5 left-2.5',
  'top-right': 'top-2.5 right-2.5',
  'bottom-left': 'bottom-8 left-2.5',
  'bottom-right': 'bottom-8 right-2.5',
};

export function MapControls({
  position = 'bottom-right',
  showZoom = true,
  showCompass = false,
  showLocate = false,
  showFullscreen = false,
  className,
  onLocate,
}: MapControlsProps) {
  const { map } = useMap();

  function handleLocate() {
    if (!map || !navigator.geolocation) return;
    navigator.geolocation.getCurrentPosition((pos) => {
      const coords = { longitude: pos.coords.longitude, latitude: pos.coords.latitude };
      map.flyTo({ center: [coords.longitude, coords.latitude], zoom: 15 });
      onLocate?.(coords);
    });
  }

  function handleFullscreen() {
    const el = map?.getContainer();
    if (!el) return;
    if (document.fullscreenElement) {
      void document.exitFullscreen();
    } else {
      void el.requestFullscreen();
    }
  }

  return (
    <div
      className={cn(
        'absolute z-10 flex flex-col gap-1 rounded-control border border-border bg-bg/95 p-1 shadow-popover backdrop-blur-sm',
        positionClasses[position],
        className
      )}
    >
      {showZoom && (
        <>
          <button
            type="button"
            aria-label="Zoom in"
            onClick={() => map?.zoomIn()}
            className="flex h-7 w-7 items-center justify-center rounded-md text-fg hover:bg-surface-hover"
          >
            <Plus className="h-3.5 w-3.5" />
          </button>
          <button
            type="button"
            aria-label="Zoom out"
            onClick={() => map?.zoomOut()}
            className="flex h-7 w-7 items-center justify-center rounded-md text-fg hover:bg-surface-hover"
          >
            <Minus className="h-3.5 w-3.5" />
          </button>
        </>
      )}
      {showCompass && (
        <button
          type="button"
          aria-label="Reset bearing"
          onClick={() => map?.resetNorthPitch()}
          className="flex h-7 w-7 items-center justify-center rounded-md text-fg hover:bg-surface-hover"
        >
          <Compass className="h-3.5 w-3.5" />
        </button>
      )}
      {showLocate && (
        <button
          type="button"
          aria-label="Locate me"
          onClick={handleLocate}
          className="flex h-7 w-7 items-center justify-center rounded-md text-fg hover:bg-surface-hover"
        >
          <Locate className="h-3.5 w-3.5" />
        </button>
      )}
      {showFullscreen && (
        <button
          type="button"
          aria-label="Fullscreen"
          onClick={handleFullscreen}
          className="flex h-7 w-7 items-center justify-center rounded-md text-fg hover:bg-surface-hover"
        >
          <Maximize2 className="h-3.5 w-3.5" />
        </button>
      )}
    </div>
  );
}

interface MarkerContextValue {
  marker: maplibregl.Marker;
  element: HTMLDivElement;
}

const MarkerContext = createContext<MarkerContextValue | null>(null);

export interface MapMarkerProps extends Omit<MarkerOptions, 'element'> {
  longitude: number;
  latitude: number;
  children?: ReactNode;
  onClick?: (e: MouseEvent) => void;
}

export function MapMarker({ longitude, latitude, children, onClick, ...options }: MapMarkerProps) {
  const { map } = useMap();
  const element = useMemo(() => {
    const el = document.createElement('div');
    el.className = 'cursor-pointer';
    return el;
  }, []);

  const marker = useMemo(
    () => new maplibregl.Marker({ element, ...options }).setLngLat([longitude, latitude]),
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [element]
  );

  useEffect(() => {
    marker.setLngLat([longitude, latitude]);
  }, [marker, longitude, latitude]);

  useEffect(() => {
    if (!map) return;
    marker.addTo(map);
    const handler = (e: MouseEvent) => onClick?.(e);
    element.addEventListener('click', handler);
    return () => {
      element.removeEventListener('click', handler);
      marker.remove();
    };
  }, [map, marker, element, onClick]);

  return <MarkerContext.Provider value={{ marker, element }}>{children}</MarkerContext.Provider>;
}

export function MarkerContent({ children, className }: { children?: ReactNode; className?: string }) {
  const ctx = useContext(MarkerContext);
  if (!ctx) return null;
  return createPortal(
    <div className={cn('relative flex items-center justify-center', className)}>
      {children ?? (
        <span className="flex h-4 w-4 items-center justify-center rounded-full border-2 border-white bg-info shadow-md" />
      )}
    </div>,
    ctx.element
  );
}

export function MarkerLabel({
  children,
  className,
  position = 'top',
}: {
  children: ReactNode;
  className?: string;
  position?: 'top' | 'bottom';
}) {
  return (
    <span
      className={cn(
        'pointer-events-none absolute left-1/2 -translate-x-1/2 whitespace-nowrap rounded-md border border-border bg-bg px-2 py-0.5 text-[11px] font-medium text-fg shadow-sm',
        position === 'top' ? 'bottom-full mb-1.5' : 'top-full mt-1.5',
        className
      )}
    >
      {children}
    </span>
  );
}

export interface MarkerPopupProps extends Omit<PopupOptions, 'className' | 'closeButton'> {
  children: ReactNode;
  className?: string;
  closeButton?: boolean;
}

export function MarkerPopup({ children, className, closeButton = true, ...options }: MarkerPopupProps) {
  const ctx = useContext(MarkerContext);
  const popupContainer = useMemo(() => document.createElement('div'), []);

  useEffect(() => {
    if (!ctx) return;
    const popup = new maplibregl.Popup({ closeButton, offset: 16, ...options }).setDOMContent(popupContainer);
    ctx.marker.setPopup(popup);
    return () => {
      ctx.marker.setPopup(null);
      popup.remove();
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [ctx, popupContainer, closeButton]);

  return createPortal(
    <div className={cn('rounded-control bg-bg p-2.5 text-ds-xs text-fg', className)}>{children}</div>,
    popupContainer
  );
}
