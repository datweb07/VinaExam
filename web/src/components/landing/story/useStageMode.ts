import { useReducedMotion } from 'motion/react';
import { useSyncExternalStore } from 'react';

function subscribeToRootClass(onChange: () => void) {
  const observer = new MutationObserver(onChange);
  observer.observe(document.documentElement, { attributes: true, attributeFilter: ['class'] });
  return () => observer.disconnect();
}

/** True when either the operating system or the app's own accessibility setting asks for less motion. */
export function useLandingReducedMotion(): boolean {
  const fromSystem = useReducedMotion();
  const fromApp = useSyncExternalStore(subscribeToRootClass, () => document.documentElement.classList.contains('reduced-motion'));
  return Boolean(fromSystem) || fromApp;
}

export function useMediaQuery(query: string): boolean {
  return useSyncExternalStore(
    (onChange) => {
      const list = matchMedia(query);
      list.addEventListener('change', onChange);
      return () => list.removeEventListener('change', onChange);
    },
    () => matchMedia(query).matches
  );
}

/** Pinned scenes need motion and enough height to fit one screen. Otherwise the same content is laid out as a normal page. */
export function useCanPin(minWidth = 0): boolean {
  const reduced = useLandingReducedMotion();
  const fits = useMediaQuery(`(min-width: ${minWidth}px) and (min-height: 560px)`);
  return !reduced && fits;
}
