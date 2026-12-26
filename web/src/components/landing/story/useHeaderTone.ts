import { useEffect, useState } from 'react';
import type { StageTone } from './Stage';

/** Which chapter is behind the header. State changes only when the answer does, not on every scroll frame. */
export function useHeaderTone(): StageTone {
  const [tone, setTone] = useState<StageTone>('light');
  useEffect(() => {
    let frame = 0;
    const read = () => {
      frame = 0;
      const x = window.innerWidth / 2;
      let found: StageTone = 'light';
      // Later elements paint over earlier ones, so the last match is the visible one.
      for (const el of document.querySelectorAll<HTMLElement>('[data-stage]')) {
        const r = el.getBoundingClientRect();
        if (r.top <= 32 && r.bottom > 32 && r.left <= x && r.right > x) found = el.dataset.stage as StageTone;
      }
      setTone(found);
    };
    const schedule = () => { frame ||= requestAnimationFrame(read); };
    read();
    window.addEventListener('scroll', schedule, { passive: true });
    window.addEventListener('resize', schedule);
    return () => {
      cancelAnimationFrame(frame);
      window.removeEventListener('scroll', schedule);
      window.removeEventListener('resize', schedule);
    };
  }, []);
  return tone;
}
