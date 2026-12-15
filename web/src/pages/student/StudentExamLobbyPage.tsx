import { useMutation, useQuery } from '@tanstack/react-query';
import {
  AlertTriangle,
  ArrowLeft,
  CheckCircle2,
  Clock,
  FileText,
  Info,
  Laptop,
  Lock,
  Play,
  ShieldAlert,
  Target,
  Wifi,
  WifiOff,
} from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useParams } from 'react-router-dom';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Checkbox,
  ErrorState,
  Input,
  useToast,
} from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import type { AttemptPaperDto, StudentExamLobbyDto } from '../../lib/types';

export function StudentExamLobbyPage() {
  const { examId } = useParams<{ examId: string }>();
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const navigate = useNavigate();

  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const [agreed, setAgreed] = useState(false);
  const [accessCode, setAccessCode] = useState('');

  const lobbyQuery = useQuery({
    queryKey: ['student-exam-lobby', examId],
    queryFn: async () => (await api.get<StudentExamLobbyDto>(`/students/me/exams/${examId}/lobby`)).data,
    enabled: Boolean(examId),
  });

  const startMutation = useMutation({
    mutationFn: async () => {
      if (!examId) throw new Error('Missing examId');
      return (
        await api.post<AttemptPaperDto>(
          `/exams/${examId}/attempts/start`,
          accessCode.trim() ? { accessCode: accessCode.trim() } : {}
        )
      ).data;
    },
    onSuccess: (paper) => {
      navigate(to(`/student/attempts/${paper.attemptId}`));
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: t('common.somethingWentWrong'),
        description: extractErrorMessage(err),
      });
    },
  });

  const lobby = lobbyQuery.data;

  const deviceCheck = useMemo(() => {
    const isOnline = typeof navigator === 'undefined' ? true : navigator.onLine;
    const driftSeconds = lobby?.serverTimeUtc
      ? Math.round(Math.abs(Date.now() - new Date(lobby.serverTimeUtc).getTime()) / 1000)
      : 0;
    const browserName =
      typeof navigator !== 'undefined' && navigator.userAgent
        ? /Edg\//.test(navigator.userAgent)
          ? 'Microsoft Edge'
          : /Chrome\//.test(navigator.userAgent)
            ? 'Google Chrome'
            : /Firefox\//.test(navigator.userAgent)
              ? 'Mozilla Firefox'
              : /Safari\//.test(navigator.userAgent)
                ? 'Safari'
                : 'Web Browser'
        : 'Web Browser';
    return { isOnline, driftSeconds, browserName };
  }, [lobby?.serverTimeUtc]);

  if (lobbyQuery.isLoading) {
    return (
      <div className="max-w-3xl space-y-4">
        <CardSkeleton rows={3} />
        <CardSkeleton rows={4} />
      </div>
    );
  }

  if (lobbyQuery.isError || !lobby) {
    return (
      <div className="max-w-3xl">
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(lobbyQuery.error)}
          onRetry={() => void lobbyQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      </div>
    );
  }

  const isCooldownActive = Boolean(
    lobby.nextRetakeAvailableAt && new Date(lobby.nextRetakeAvailableAt).getTime() > Date.now()
  );
  const noAttemptsLeft =
    !lobby.activeAttemptId &&
    lobby.remainingAttempts !== null &&
    lobby.remainingAttempts !== undefined &&
    lobby.remainingAttempts <= 0;

  return (
    <div className="max-w-3xl space-y-6">
      <div>
        <Breadcrumb
          items={[
            { label: t('nav.studentExams'), to: to('/student/exams') },
            { label: t('examLobby.breadcrumb') },
          ]}
        />
        <div className="mt-2 flex flex-wrap items-center gap-2">
          <Badge tone="info">{lobby.subjectName}</Badge>
          {lobby.activeAttemptId && <Badge tone="warning">{t('examLobby.resumeAvailable')}</Badge>}
        </div>
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">{lobby.examTitle}</h1>
      </div>

      {/* Personal Accommodation Highlight (Prioritized) */}
      {(lobby.extraMinutes > 0 || lobby.extraAttempts > 0) && (
        <Card padding="md" className="border-accent/40 bg-accent-bg/35 space-y-1.5">
          <div className="flex items-center gap-2 text-ds-sm font-semibold text-accent">
            <Info className="h-4 w-4 shrink-0" aria-hidden="true" />
            {t('examLobby.accommodationTitle')}
          </div>
          <p className="text-ds-xs text-fg">
            {lobby.extraMinutes > 0 &&
              t('examLobby.extraMinutesDetail', {
                extra: lobby.extraMinutes,
                total: lobby.effectiveDurationMinutes,
              })}{' '}
            {lobby.extraAttempts > 0 &&
              t('examLobby.extraAttemptsDetail', { extra: lobby.extraAttempts })}
          </p>
          {lobby.accommodationReason && (
            <p className="text-ds-xs text-fg-secondary">{lobby.accommodationReason}</p>
          )}
        </Card>
      )}

      {/* Late Entry Warning */}
      {lobby.isLateEntryWarning && (
        <Card padding="md" className="border-warning/40 bg-warning-bg/35">
          <div className="flex items-start gap-2.5 text-ds-xs text-fg">
            <AlertTriangle className="h-4 w-4 shrink-0 text-warning mt-0.5" aria-hidden="true" />
            <div>
              <div className="font-semibold text-warning">{t('examLobby.lateEntryTitle')}</div>
              <p className="mt-0.5 text-fg-secondary">{t('examLobby.lateEntryDesc')}</p>
            </div>
          </div>
        </Card>
      )}

      {/* Exam Specifications */}
      <Card>
        <CardHeader title={t('examLobby.overviewTitle')} />
        <dl className="mt-4 grid grid-cols-2 sm:grid-cols-4 gap-3 text-ds-xs tabular-nums">
          <div className="rounded-control border border-border-subtle bg-surface/50 p-3">
            <dt className="text-fg-secondary inline-flex items-center gap-1">
              <Clock className="h-3.5 w-3.5" aria-hidden="true" />
              {t('examLobby.duration')}
            </dt>
            <dd className="mt-1 text-ds-base font-semibold text-fg">
              {lobby.effectiveDurationMinutes} {t('dashboard.student.minutes')}
            </dd>
          </div>
          <div className="rounded-control border border-border-subtle bg-surface/50 p-3">
            <dt className="text-fg-secondary inline-flex items-center gap-1">
              <FileText className="h-3.5 w-3.5" aria-hidden="true" />
              {t('examLobby.questions')}
            </dt>
            <dd className="mt-1 text-ds-base font-semibold text-fg">{lobby.totalQuestions}</dd>
          </div>
          <div className="rounded-control border border-border-subtle bg-surface/50 p-3">
            <dt className="text-fg-secondary inline-flex items-center gap-1">
              <Target className="h-3.5 w-3.5" aria-hidden="true" />
              {t('examLobby.passScore')}
            </dt>
            <dd className="mt-1 text-ds-base font-semibold text-fg">
              {lobby.passScore}/{lobby.totalPoints}
            </dd>
          </div>
          <div className="rounded-control border border-border-subtle bg-surface/50 p-3">
            <dt className="text-fg-secondary">{t('examLobby.attemptsLeft')}</dt>
            <dd className="mt-1 text-ds-base font-semibold text-fg">
              {lobby.remainingAttempts !== null && lobby.remainingAttempts !== undefined
                ? lobby.remainingAttempts
                : t('examLobby.unlimited')}
            </dd>
          </div>
        </dl>

        {(lobby.startsAt || lobby.endsAt) && (
          <div className="mt-3 flex flex-wrap gap-x-6 gap-y-1 text-ds-xs text-fg-secondary tabular-nums">
            {lobby.startsAt && (
              <span>
                {t('studentSchedule.examOpensAt')}: {new Date(lobby.startsAt).toLocaleString(intlLocale)}
              </span>
            )}
            {lobby.endsAt && (
              <span>
                {t('studentSchedule.examClosesAt')}: {new Date(lobby.endsAt).toLocaleString(intlLocale)}
              </span>
            )}
          </div>
        )}
      </Card>

      {/* Basic Device & Clock Check */}
      <Card>
        <CardHeader
          title={
            <span className="inline-flex items-center gap-2">
              <Laptop className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
              {t('examLobby.deviceCheckTitle')}
            </span>
          }
        />
        <div className="mt-3 grid gap-2.5 sm:grid-cols-3 text-ds-xs">
          <div className="flex items-center gap-2 rounded-control border border-border-subtle bg-surface/40 p-2.5">
            {deviceCheck.isOnline ? (
              <Wifi className="h-4 w-4 text-success shrink-0" aria-hidden="true" />
            ) : (
              <WifiOff className="h-4 w-4 text-danger shrink-0" aria-hidden="true" />
            )}
            <span>
              {deviceCheck.isOnline ? t('examLobby.networkOnline') : t('examLobby.networkOffline')}
            </span>
          </div>
          <div className="flex items-center gap-2 rounded-control border border-border-subtle bg-surface/40 p-2.5">
            {deviceCheck.driftSeconds <= 60 ? (
              <CheckCircle2 className="h-4 w-4 text-success shrink-0" aria-hidden="true" />
            ) : (
              <AlertTriangle className="h-4 w-4 text-warning shrink-0" aria-hidden="true" />
            )}
            <span>
              {deviceCheck.driftSeconds <= 60
                ? t('examLobby.clockSynced')
                : t('examLobby.clockDriftWarning', { seconds: deviceCheck.driftSeconds })}
            </span>
          </div>
          <div className="flex items-center gap-2 rounded-control border border-border-subtle bg-surface/40 p-2.5">
            <CheckCircle2 className="h-4 w-4 text-success shrink-0" aria-hidden="true" />
            <span className="truncate">{deviceCheck.browserName}</span>
          </div>
        </div>
      </Card>

      {/* Exam Integrity Rules */}
      <Card>
        <CardHeader
          title={
            <span className="inline-flex items-center gap-2">
              <ShieldAlert className="h-4 w-4 text-warning" aria-hidden="true" />
              {t('examLobby.rulesTitle')}
            </span>
          }
        />
        <ul className="mt-3 list-disc pl-5 space-y-1.5 text-ds-xs text-fg-secondary">
          <li>{t('examLobby.ruleTimer')}</li>
          <li>{t('examLobby.ruleTabSwitch')}</li>
          <li>{t('examLobby.ruleAutoSave')}</li>
          <li>{t('examLobby.ruleSingleSession')}</li>
        </ul>

        {lobby.hasAccessCode && !lobby.activeAttemptId && (
          <div className="mt-4 max-w-xs">
            <Input
              label={t('exams.teacher.accessCode')}
              required
              leftIcon={<Lock className="h-4 w-4" />}
              value={accessCode}
              onChange={(e) => setAccessCode(e.target.value)}
            />
          </div>
        )}

        <div className="mt-4 rounded-control border border-border-subtle bg-surface/50 p-3">
          <Checkbox
            checked={agreed}
            onCheckedChange={setAgreed}
            label={t('examLobby.agreeRulesCheckbox')}
          />
        </div>

        <div className="mt-5 flex flex-wrap items-center justify-between gap-3">
          <Link to={to('/student/exams')}>
            <Button variant="secondary" leftIcon={<ArrowLeft className="h-4 w-4" />}>
              {t('common.back')}
            </Button>
          </Link>

          <Button
            variant="accent"
            loading={startMutation.isPending}
            disabled={
              !agreed ||
              !deviceCheck.isOnline ||
              isCooldownActive ||
              noAttemptsLeft ||
              (lobby.hasAccessCode && !lobby.activeAttemptId && !accessCode.trim())
            }
            leftIcon={<Play className="h-4 w-4" />}
            onClick={() => startMutation.mutate()}
          >
            {lobby.activeAttemptId
              ? t('examLobby.resumeExamBtn')
              : t('examLobby.startExamBtn')}
          </Button>
        </div>
      </Card>
    </div>
  );
}
