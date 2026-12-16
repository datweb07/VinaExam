import { Download, Smartphone, X } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Card } from '../ui';

interface BeforeInstallPromptEvent extends Event {
  prompt: () => Promise<void>;
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>;
}

const DISMISS_KEY = 'vinaexam_pwa_install_dismissed';

function isStandaloneMode(): boolean {
  if (typeof window === 'undefined') return false;
  return (
    window.matchMedia('(display-mode: standalone)').matches ||
    Boolean((window.navigator as unknown as { standalone?: boolean }).standalone)
  );
}

function isIosSafari(): boolean {
  if (typeof navigator === 'undefined') return false;
  const ua = navigator.userAgent;
  const isIos = /iPhone|iPad|iPod/i.test(ua);
  const isSafari = /Safari/i.test(ua) && !/CriOS|FxiOS|EdgiOS/i.test(ua);
  return isIos && isSafari;
}

export function StudentPwaInstallBanner() {
  const { t } = useTranslation();

  const [dismissed, setDismissed] = useState<boolean>(() => {
    try {
      return localStorage.getItem(DISMISS_KEY) === '1';
    } catch {
      return false;
    }
  });
  const [installed, setInstalled] = useState<boolean>(() => isStandaloneMode());
  const [deferredPrompt, setDeferredPrompt] = useState<BeforeInstallPromptEvent | null>(null);
  const [showIosHint] = useState<boolean>(() => !isStandaloneMode() && isIosSafari());

  useEffect(() => {
    function onBeforeInstallPrompt(e: Event) {
      e.preventDefault();
      setDeferredPrompt(e as BeforeInstallPromptEvent);
    }

    function onAppInstalled() {
      setInstalled(true);
      setDeferredPrompt(null);
    }

    window.addEventListener('beforeinstallprompt', onBeforeInstallPrompt);
    window.addEventListener('appinstalled', onAppInstalled);
    return () => {
      window.removeEventListener('beforeinstallprompt', onBeforeInstallPrompt);
      window.removeEventListener('appinstalled', onAppInstalled);
    };
  }, []);

  if (dismissed || installed) return null;
  if (!deferredPrompt && !showIosHint) return null;

  function handleDismiss() {
    setDismissed(true);
    try {
      localStorage.setItem(DISMISS_KEY, '1');
    } catch {
      // ignore
    }
  }

  async function handleInstall() {
    if (!deferredPrompt) return;
    await deferredPrompt.prompt();
    const choice = await deferredPrompt.userChoice;
    if (choice.outcome === 'accepted') {
      setInstalled(true);
    }
    setDeferredPrompt(null);
  }

  return (
    <Card padding="sm" className="flex flex-wrap items-center justify-between gap-3 border-accent/25 bg-surface/50">
      <div className="flex items-start gap-2.5 min-w-0 flex-1">
        <Smartphone className="mt-0.5 h-4 w-4 text-accent shrink-0" aria-hidden="true" />
        <div className="min-w-0">
          <div className="text-ds-xs font-semibold text-fg">{t('studentPwa.installTitle')}</div>
          <p className="text-[11px] text-fg-secondary">
            {deferredPrompt ? t('studentPwa.installDesc') : t('studentPwa.iosSafariHint')}
          </p>
        </div>
      </div>

      <div className="flex items-center gap-1.5 shrink-0">
        {deferredPrompt && (
          <Button
            type="button"
            variant="secondary"
            size="sm"
            leftIcon={<Download className="h-3.5 w-3.5" />}
            onClick={() => void handleInstall()}
          >
            {t('studentPwa.installBtn')}
          </Button>
        )}
        <button
          type="button"
          onClick={handleDismiss}
          aria-label={t('studentPwa.dismissLabel')}
          className="rounded-control p-1 text-fg-secondary hover:bg-bg hover:text-fg"
        >
          <X className="h-4 w-4" />
        </button>
      </div>
    </Card>
  );
}
