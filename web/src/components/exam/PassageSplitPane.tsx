import { BookOpen, ChevronDown, ChevronUp, Volume2, ZoomIn } from 'lucide-react';
import { useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { cn } from '../../lib/cn';
import type { AttemptPassageViewDto } from '../../lib/types';
import { Badge, Button, Card, Dialog } from '../ui';
import { MathText } from '../../components/math/MathText';

const MAX_AUDIO_PLAYS = 2;

interface PassageSplitPaneProps {
  passage: AttemptPassageViewDto;
  attemptId: string;
  fontSizeClass: string;
}

export function PassageSplitPane({ passage, attemptId, fontSizeClass }: PassageSplitPaneProps) {
  const { t } = useTranslation();
  const [mobileCollapsed, setMobileCollapsed] = useState(false);
  const [zoomOpen, setZoomOpen] = useState(false);

  const audioStorageKey = `vinaexam_audio_plays_${attemptId}_${passage.passageId}`;
  const [playsUsed, setPlaysUsed] = useState<number>(() => {
    try {
      const raw = localStorage.getItem(audioStorageKey);
      return raw ? Math.max(0, Number(raw) || 0) : 0;
    } catch {
      return 0;
    }
  });
  const audioRef = useRef<HTMLAudioElement | null>(null);
  const lastAllowedTimeRef = useRef(0);

  const playsRemaining = Math.max(0, MAX_AUDIO_PLAYS - playsUsed);

  function handleAudioEnded() {
    setPlaysUsed((prev) => {
      const next = prev + 1;
      try {
        localStorage.setItem(audioStorageKey, String(next));
      } catch {
        // Ignore storage errors.
      }
      return next;
    });
    lastAllowedTimeRef.current = 0;
  }

  function handleTimeUpdate() {
    const el = audioRef.current;
    if (!el) return;
    if (el.currentTime > lastAllowedTimeRef.current + 1.5) {
      el.currentTime = lastAllowedTimeRef.current;
    } else {
      lastAllowedTimeRef.current = Math.max(lastAllowedTimeRef.current, el.currentTime);
    }
  }

  return (
    <Card padding="md" className="space-y-3 lg:sticky lg:top-20 lg:max-h-[calc(100vh-7rem)] lg:overflow-y-auto">
      <div className="flex items-center justify-between gap-2">
        <div className="flex items-center gap-2 min-w-0">
          <BookOpen className="h-4 w-4 text-accent shrink-0" aria-hidden="true" />
          <h2 className="text-ds-sm font-semibold text-fg truncate">{passage.title}</h2>
        </div>
        <Button
          variant="secondary"
          size="sm"
          onClick={() => setMobileCollapsed((v) => !v)}
          rightIcon={mobileCollapsed ? <ChevronDown className="h-3.5 w-3.5" /> : <ChevronUp className="h-3.5 w-3.5" />}
          className="lg:hidden"
        >
          {mobileCollapsed ? t('examPhase3.showPassage') : t('examPhase3.hidePassage')}
        </Button>
      </div>

      <div className={cn('space-y-3', mobileCollapsed && 'hidden lg:block')}>
        {passage.audioUrl && (
          <div className="rounded-control border border-border bg-surface/60 p-3 space-y-2">
            <div className="flex flex-wrap items-center justify-between gap-2 text-ds-xs">
              <span className="inline-flex items-center gap-1.5 font-medium text-fg">
                <Volume2 className="h-4 w-4 text-accent" aria-hidden="true" />
                {t('examPhase3.audioPassageTitle')}
              </span>
              <Badge tone={playsRemaining > 0 ? 'info' : 'warning'}>
                {t('examPhase3.audioPlaysLeft', { remaining: playsRemaining, max: MAX_AUDIO_PLAYS })}
              </Badge>
            </div>
            {playsRemaining > 0 ? (
              <audio
                ref={audioRef}
                controls
                controlsList="nodownload noplaybackrate"
                src={passage.audioUrl}
                onEnded={handleAudioEnded}
                onTimeUpdate={handleTimeUpdate}
                className="w-full"
              />
            ) : (
              <p className="text-ds-xs text-warning">{t('examPhase3.audioLimitReached')}</p>
            )}
          </div>
        )}

        {passage.imageUrl && (
          <div className="space-y-1.5">
            <img
              src={passage.imageUrl}
              alt={passage.title}
              className="max-h-56 w-full rounded-control border border-border object-contain bg-bg cursor-zoom-in"
              onClick={() => setZoomOpen(true)}
            />
            <Button
              variant="secondary"
              size="sm"
              leftIcon={<ZoomIn className="h-3.5 w-3.5" />}
              onClick={() => setZoomOpen(true)}
            >
              {t('examPhase3.zoomImage')}
            </Button>
          </div>
        )}

        <div className={cn('leading-relaxed text-fg whitespace-pre-wrap break-words', fontSizeClass)}>
          <MathText>{passage.content}</MathText>
        </div>
      </div>

      <Dialog
        open={zoomOpen}
        onOpenChange={setZoomOpen}
        title={passage.title}
        size="lg"
      >
        {passage.imageUrl && (
          <img
            src={passage.imageUrl}
            alt={passage.title}
            className="w-full max-h-[75vh] object-contain rounded-control bg-bg"
          />
        )}
      </Dialog>
    </Card>
  );
}
