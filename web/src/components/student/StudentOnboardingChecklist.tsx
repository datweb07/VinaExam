import { useQuery } from '@tanstack/react-query';
import {
  ArrowRight,
  Bell,
  BookOpen,
  CheckCircle2,
  Circle,
  HelpCircle,
  Laptop,
  Users,
  Volume2,
  Wifi,
  X,
} from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { useLocale } from '../../i18n/useLocale';
import { api } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import type { StudentOnboardingStatusDto } from '../../lib/types';
import { Badge, Button, Card, Dialog, Progress } from '../ui';

function dismissKey(userId?: string): string {
  return `vinaexam_student_onboarding_dismissed_${userId ?? 'anon'}`;
}

function deviceCheckedKey(userId?: string): string {
  return `vinaexam_student_device_checked_${userId ?? 'anon'}`;
}

export function StudentOnboardingChecklist() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const { user } = useAuth();

  const [dismissed, setDismissed] = useState<boolean>(() => {
    try {
      return localStorage.getItem(dismissKey(user?.id)) === '1';
    } catch {
      return false;
    }
  });

  const [deviceChecked, setDeviceChecked] = useState<boolean>(() => {
    try {
      return localStorage.getItem(deviceCheckedKey(user?.id)) === '1';
    } catch {
      return false;
    }
  });

  const [deviceDialogOpen, setDeviceDialogOpen] = useState(false);
  const [audioTested, setAudioTested] = useState(false);

  const onboardingQuery = useQuery({
    queryKey: ['student-onboarding-status'],
    enabled: !dismissed,
    queryFn: async () => (await api.get<StudentOnboardingStatusDto>('/students/me/onboarding')).data,
    staleTime: 60_000,
  });

  if (dismissed || !onboardingQuery.data) return null;

  const status = onboardingQuery.data;
  const items = [
    {
      id: 'join-class',
      done: status.hasJoinedClass,
      icon: <BookOpen className="h-4 w-4" aria-hidden="true" />,
      title: t('studentOnboarding.stepJoinClassTitle'),
      description: t('studentOnboarding.stepJoinClassDesc'),
      actionTo: to('/classes/workspace'),
      actionLabel: t('studentOnboarding.stepJoinClassCta'),
    },
    {
      id: 'device-check',
      done: deviceChecked,
      icon: <Laptop className="h-4 w-4" aria-hidden="true" />,
      title: t('studentOnboarding.stepDeviceTitle'),
      description: t('studentOnboarding.stepDeviceDesc'),
      onAction: () => setDeviceDialogOpen(true),
      actionLabel: t('studentOnboarding.stepDeviceCta'),
    },
    {
      id: 'notifications',
      done: status.hasConfiguredNotifications,
      icon: <Bell className="h-4 w-4" aria-hidden="true" />,
      title: t('studentOnboarding.stepNotificationsTitle'),
      description: t('studentOnboarding.stepNotificationsDesc'),
      actionTo: to('/profile'),
      actionLabel: t('studentOnboarding.stepNotificationsCta'),
    },
    {
      id: 'parent-link',
      done: status.hasLinkedParent,
      icon: <Users className="h-4 w-4" aria-hidden="true" />,
      title: t('studentOnboarding.stepParentTitle'),
      description: t('studentOnboarding.stepParentDesc'),
      actionTo: to('/profile'),
      actionLabel: t('studentOnboarding.stepParentCta'),
    },
  ];

  const completedCount = items.filter((i) => i.done).length;
  const pct = Math.round((completedCount / items.length) * 100);

  function handleDismiss() {
    setDismissed(true);
    try {
      localStorage.setItem(dismissKey(user?.id), '1');
    } catch {
      // ignore
    }
  }

  function handlePlayTestBeep() {
    try {
      const AudioCtx = window.AudioContext || (window as unknown as { webkitAudioContext: typeof AudioContext }).webkitAudioContext;
      const ctx = new AudioCtx();
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = 'sine';
      osc.frequency.value = 523.25;
      gain.gain.value = 0.08;
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start();
      setTimeout(() => {
        osc.stop();
        void ctx.close();
      }, 280);
      setAudioTested(true);
    } catch {
      setAudioTested(true);
    }
  }

  function handleConfirmDeviceReady() {
    setDeviceChecked(true);
    setDeviceDialogOpen(false);
    try {
      localStorage.setItem(deviceCheckedKey(user?.id), '1');
    } catch {
      // ignore
    }
  }

  const isOnline = typeof navigator !== 'undefined' ? navigator.onLine : true;
  const hasIndexedDb = typeof indexedDB !== 'undefined';

  return (
    <>
      <Card padding="md" className="space-y-4 border-accent/25 bg-surface/40">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div className="space-y-1 min-w-0">
            <div className="flex flex-wrap items-center gap-2">
              <h2 className="text-ds-base font-semibold text-fg">{t('studentOnboarding.title')}</h2>
              <Badge tone={completedCount === items.length ? 'success' : 'info'}>
                {completedCount}/{items.length}
              </Badge>
            </div>
            <p className="text-ds-xs text-fg-secondary">{t('studentOnboarding.subtitle')}</p>
          </div>
          <div className="flex items-center gap-2 shrink-0">
            <Link
              to={to('/student/help')}
              className="inline-flex items-center gap-1 text-ds-xs font-medium text-accent hover:underline"
            >
              <HelpCircle className="h-3.5 w-3.5" aria-hidden="true" />
              {t('studentOnboarding.openHelpCenter')}
            </Link>
            <button
              type="button"
              onClick={handleDismiss}
              aria-label={t('studentOnboarding.dismissLabel')}
              className="rounded-control p-1 text-fg-secondary hover:bg-bg hover:text-fg"
            >
              <X className="h-4 w-4" />
            </button>
          </div>
        </div>

        <Progress value={pct} />

        <div className="grid gap-2.5 sm:grid-cols-2">
          {items.map((item) => (
            <div
              key={item.id}
              className="flex items-start justify-between gap-2.5 rounded-control border border-border-subtle bg-bg p-3"
            >
              <div className="flex items-start gap-2.5 min-w-0">
                <div className="mt-0.5 shrink-0">
                  {item.done ? (
                    <CheckCircle2 className="h-4 w-4 text-success" aria-hidden="true" />
                  ) : (
                    <Circle className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                  )}
                </div>
                <div className="min-w-0">
                  <div className="flex items-center gap-1.5 text-ds-xs font-semibold text-fg">
                    <span className="text-accent">{item.icon}</span>
                    <span className={item.done ? 'line-through text-fg-secondary' : ''}>{item.title}</span>
                  </div>
                  <p className="mt-0.5 text-[11px] text-fg-secondary">{item.description}</p>
                </div>
              </div>

              {!item.done &&
                (item.actionTo ? (
                  <Link
                    to={item.actionTo}
                    className="inline-flex shrink-0 items-center gap-1 text-ds-xs font-medium text-accent hover:underline"
                  >
                    <span>{item.actionLabel}</span>
                    <ArrowRight className="h-3 w-3" aria-hidden="true" />
                  </Link>
                ) : (
                  <Button type="button" variant="secondary" size="sm" onClick={item.onAction}>
                    {item.actionLabel}
                  </Button>
                ))}
            </div>
          ))}
        </div>
      </Card>

      <Dialog
        open={deviceDialogOpen}
        onOpenChange={setDeviceDialogOpen}
        title={t('studentOnboarding.deviceCheckDialogTitle')}
        description={t('studentOnboarding.deviceCheckDialogDesc')}
        size="md"
      >
        <div className="space-y-4">
          <div className="space-y-2 text-ds-xs">
            <div className="flex items-center justify-between rounded-control border border-border-subtle bg-surface/40 px-3 py-2">
              <span className="inline-flex items-center gap-2 font-medium text-fg">
                <Wifi className="h-4 w-4 text-accent" aria-hidden="true" />
                {t('studentOnboarding.checkNetwork')}
              </span>
              <Badge tone={isOnline ? 'success' : 'danger'}>
                {isOnline ? t('studentOnboarding.statusOk') : t('studentOnboarding.statusOffline')}
              </Badge>
            </div>
            <div className="flex items-center justify-between rounded-control border border-border-subtle bg-surface/40 px-3 py-2">
              <span className="inline-flex items-center gap-2 font-medium text-fg">
                <Laptop className="h-4 w-4 text-accent" aria-hidden="true" />
                {t('studentOnboarding.checkOfflineDrafts')}
              </span>
              <Badge tone={hasIndexedDb ? 'success' : 'warning'}>
                {hasIndexedDb ? t('studentOnboarding.statusOk') : t('studentOnboarding.statusLimited')}
              </Badge>
            </div>
            <div className="flex items-center justify-between rounded-control border border-border-subtle bg-surface/40 px-3 py-2">
              <span className="inline-flex items-center gap-2 font-medium text-fg">
                <Volume2 className="h-4 w-4 text-accent" aria-hidden="true" />
                {t('studentOnboarding.checkAudio')}
              </span>
              <Button type="button" variant="secondary" size="sm" onClick={handlePlayTestBeep}>
                {audioTested ? t('studentOnboarding.audioTestedBtn') : t('studentOnboarding.playTestSoundBtn')}
              </Button>
            </div>
          </div>

          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setDeviceDialogOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="button" variant="accent" onClick={handleConfirmDeviceReady}>
              {t('studentOnboarding.confirmDeviceReadyBtn')}
            </Button>
          </div>
        </div>
      </Dialog>
    </>
  );
}
