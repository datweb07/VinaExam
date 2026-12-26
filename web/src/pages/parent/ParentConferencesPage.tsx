import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CalendarCheck, Clock, ExternalLink, MapPin, User, XCircle } from 'lucide-react';
import { FormEvent, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ParentChildSelector } from '../../components/parent/ParentChildSelector';
import { useParentChild } from '../../components/parent/ParentChildContext';
import {
  Badge,
  Button,
  Card,
  CardSkeleton,
  ConfirmDialog,
  Dialog,
  EmptyState,
  ErrorState,
  Textarea,
  useToast,
} from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import { useAuth } from '../../lib/auth';

interface RawConferenceSlotDto {
  id: string;
  teacherId: string;
  teacherName: string;
  classGroupId?: string | null;
  className?: string | null;
  startsAt: string;
  endsAt: string;
  locationOrMeetingUrl?: string | null;
  notes?: string | null;
  status: string;
  bookedByParentUserId?: string | null;
  studentId?: string | null;
  studentName?: string | null;
  parentNote?: string | null;
  teacherSummary?: string | null;
}

type ConferenceTab = 'available' | 'booked' | 'past';

export function ParentConferencesPage() {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { user } = useAuth();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const { children, selectedChildId } = useParentChild();

  const [tab, setTab] = useState<ConferenceTab>('available');
  const [bookingSlot, setBookingSlot] = useState<RawConferenceSlotDto | null>(null);
  const [bookStudentId, setBookStudentId] = useState<string>('');
  const [parentNote, setParentNote] = useState<string>('');
  const [cancelSlotId, setCancelSlotId] = useState<string | null>(null);

  const slotsQuery = useQuery({
    queryKey: ['parent', user?.id, 'conferences'],
    queryFn: async () => (await api.get<RawConferenceSlotDto[]>('/conferences/available')).data,
    enabled: !!user?.id,
  });

  const bookMutation = useMutation({
    mutationFn: async () => {
      if (!bookingSlot || !bookStudentId) return;
      await api.post(`/conferences/${bookingSlot.id}/book`, {
        studentId: bookStudentId,
        parentNote: parentNote.trim() || null,
      });
    },
    onSuccess: () => {
      setBookingSlot(null);
      setParentNote('');
      toast({ tone: 'success', title: t('parent.conferences.bookSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'conferences'] });
      void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'dashboard'] });
      void queryClient.invalidateQueries({ queryKey: ['parent-nav-badges', user?.id] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('parent.conferences.bookError'), description: extractErrorMessage(err) });
    },
  });

  const cancelMutation = useMutation({
    mutationFn: async (slotId: string) => {
      await api.post(`/conferences/${slotId}/cancel`);
    },
    onSuccess: () => {
      setCancelSlotId(null);
      toast({ tone: 'success', title: t('parent.conferences.cancelSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'conferences'] });
      void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'dashboard'] });
      void queryClient.invalidateQueries({ queryKey: ['parent-nav-badges', user?.id] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('parent.conferences.cancelError'), description: extractErrorMessage(err) });
    },
  });

  const now = Date.now();
  const allSlots = slotsQuery.data ?? [];

  const { availableSlots, bookedSlots, pastSlots } = useMemo(() => {
    const childFiltered = (list: RawConferenceSlotDto[]) => {
      if (selectedChildId === 'all') return list;
      return list.filter((s) => !s.studentId || s.studentId === selectedChildId);
    };

    const available = allSlots.filter(
      (s) => (s.status === 'Open' || s.status === 'Available') && new Date(s.endsAt).getTime() >= now
    );
    const booked = childFiltered(
      allSlots.filter(
        (s) => s.status === 'Booked' && s.bookedByParentUserId === user?.id && new Date(s.endsAt).getTime() >= now
      )
    );
    const past = childFiltered(
      allSlots.filter(
        (s) =>
          s.bookedByParentUserId === user?.id &&
          (s.status === 'Completed' || s.status === 'Cancelled' || new Date(s.endsAt).getTime() < now)
      )
    );
    return { availableSlots: available, bookedSlots: booked, pastSlots: past };
  }, [allSlots, now, selectedChildId, user?.id]);

  const displayed = tab === 'available' ? availableSlots : tab === 'booked' ? bookedSlots : pastSlots;
  const dateLocale = locale === 'en' ? 'en-US' : 'vi-VN';

  function openBookDialog(slot: RawConferenceSlotDto) {
    setBookingSlot(slot);
    if (selectedChildId !== 'all') {
      setBookStudentId(selectedChildId);
    } else if (children.length > 0) {
      setBookStudentId(children[0].studentId);
    }
    setParentNote('');
  }

  function handleBookSubmit(e: FormEvent) {
    e.preventDefault();
    if (!bookingSlot || !bookStudentId) return;
    bookMutation.mutate();
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-fg">{t('parent.conferences.title')}</h1>
        <p className="mt-1 text-sm text-fg-secondary">{t('parent.conferences.subtitle')}</p>
      </div>

      <ParentChildSelector allowAll />

      {/* Tabs */}
      <div className="inline-flex flex-wrap gap-1 rounded-xl border border-border-subtle bg-surface-raised p-1">
        {(
          [
            { id: 'available', label: t('parent.conferences.tabAvailable'), count: availableSlots.length },
            { id: 'booked', label: t('parent.conferences.tabBooked'), count: bookedSlots.length },
            { id: 'past', label: t('parent.conferences.tabPast'), count: pastSlots.length },
          ] as const
        ).map((item) => (
          <button
            key={item.id}
            type="button"
            onClick={() => setTab(item.id)}
            className={`rounded-lg px-3 py-1.5 text-xs font-medium transition-colors ${
              tab === item.id
                ? 'bg-accent-solid text-accent-solid-fg'
                : 'text-fg-secondary hover:bg-surface-sunken'
            }`}
          >
            {item.label} ({item.count})
          </button>
        ))}
      </div>

      {slotsQuery.isLoading ? (
        <CardSkeleton />
      ) : slotsQuery.isError ? (
        <ErrorState title={t('common.errorLoading')} onRetry={() => void slotsQuery.refetch()} />
      ) : displayed.length === 0 ? (
        <Card>
          <EmptyState
            icon={<CalendarCheck className="h-10 w-10 text-fg-muted" />}
            title={t('parent.conferences.emptyTitle')}
            description={t('parent.conferences.emptyDescription')}
          />
        </Card>
      ) : (
        <div className="grid gap-4 md:grid-cols-2">
          {displayed.map((slot) => {
            const isUrl = slot.locationOrMeetingUrl?.startsWith('http');
            return (
              <Card key={slot.id} className="space-y-3">
                <div className="flex items-start justify-between gap-2">
                  <div>
                    <div className="flex items-center gap-2 font-semibold text-fg">
                      <User className="h-4 w-4 text-accent" />
                      <span>{slot.teacherName}</span>
                    </div>
                    {slot.className && <p className="text-xs text-fg-secondary">{slot.className}</p>}
                  </div>
                  <Badge
                    tone={
                      slot.status === 'Booked'
                        ? 'success'
                        : slot.status === 'Cancelled'
                          ? 'danger'
                          : 'accent'
                    }
                  >
                    {t(`status.${slot.status}`, { defaultValue: slot.status })}
                  </Badge>
                </div>

                <div className="space-y-1.5 text-xs text-fg-secondary">
                  <div className="flex items-center gap-2">
                    <Clock className="h-3.5 w-3.5 shrink-0" />
                    <span>
                      {new Date(slot.startsAt).toLocaleString(dateLocale, {
                        weekday: 'short',
                        year: 'numeric',
                        month: 'short',
                        day: 'numeric',
                        hour: '2-digit',
                        minute: '2-digit',
                      })}{' '}
                      –{' '}
                      {new Date(slot.endsAt).toLocaleTimeString(dateLocale, {
                        hour: '2-digit',
                        minute: '2-digit',
                      })}
                    </span>
                  </div>
                  {slot.locationOrMeetingUrl && (
                    <div className="flex items-center gap-2">
                      <MapPin className="h-3.5 w-3.5 shrink-0" />
                      {isUrl ? (
                        <a
                          href={slot.locationOrMeetingUrl}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="inline-flex items-center gap-1 text-accent hover:underline"
                        >
                          {t('parent.conferences.joinLink')}
                          <ExternalLink className="h-3 w-3" />
                        </a>
                      ) : (
                        <span>{slot.locationOrMeetingUrl}</span>
                      )}
                    </div>
                  )}
                  {slot.studentName && (
                    <div>
                      {t('parent.attendance.colStudent')}: <strong className="text-fg">{slot.studentName}</strong>
                    </div>
                  )}
                  {slot.parentNote && (
                    <div className="rounded-lg bg-surface-sunken p-2 text-fg">
                      <strong>{t('parent.conferences.parentNote')}:</strong> {slot.parentNote}
                    </div>
                  )}
                  {slot.teacherSummary && (
                    <div className="rounded-lg border border-border-subtle p-2 text-fg">
                      <strong>{t('parent.conferences.teacherSummary')}:</strong> {slot.teacherSummary}
                    </div>
                  )}
                </div>

                <div className="flex justify-end gap-2 border-t border-border-subtle pt-2.5">
                  {tab === 'available' && (
                    <Button size="sm" onClick={() => openBookDialog(slot)} disabled={children.length === 0}>
                      {t('parent.conferences.bookButton')}
                    </Button>
                  )}
                  {tab === 'booked' && (
                    <Button size="sm" variant="danger" onClick={() => setCancelSlotId(slot.id)}>
                      <XCircle className="mr-1.5 h-3.5 w-3.5" />
                      {t('parent.conferences.cancelButton')}
                    </Button>
                  )}
                </div>
              </Card>
            );
          })}
        </div>
      )}

      {/* Book Dialog */}
      <Dialog
        open={!!bookingSlot}
        onOpenChange={(open) => {
          if (!open) setBookingSlot(null);
        }}
        title={t('parent.conferences.bookDialogTitle')}
        description={bookingSlot ? `${bookingSlot.teacherName}` : undefined}
      >
        <form onSubmit={handleBookSubmit} className="space-y-4">
          <div>
            <label htmlFor="conf-student" className="mb-1 block text-xs font-medium text-fg-secondary">
              {t('parent.leave.studentLabel')}
            </label>
            <select
              id="conf-student"
              value={bookStudentId}
              onChange={(e) => setBookStudentId(e.target.value)}
              required
              className="h-9 w-full rounded-lg border border-border bg-surface px-3 text-sm text-fg"
            >
              {children.map((c) => (
                <option key={c.studentId} value={c.studentId}>
                  {c.studentName}
                </option>
              ))}
            </select>
          </div>
          <div>
            <label htmlFor="conf-note" className="mb-1 block text-xs font-medium text-fg-secondary">
              {t('parent.conferences.parentNote')}
            </label>
            <Textarea
              id="conf-note"
              value={parentNote}
              onChange={(e) => setParentNote(e.target.value)}
              placeholder={t('parent.conferences.notePlaceholder')}
              rows={3}
              maxLength={1000}
            />
          </div>
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setBookingSlot(null)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={bookMutation.isPending} disabled={!bookStudentId}>
              {t('parent.conferences.confirmBook')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Cancel Confirm Dialog */}
      <ConfirmDialog
        open={!!cancelSlotId}
        onOpenChange={(open) => {
          if (!open) setCancelSlotId(null);
        }}
        title={t('parent.conferences.cancelConfirmTitle')}
        description={t('parent.conferences.cancelConfirmDesc')}
        confirmLabel={t('parent.conferences.cancelButton')}
        destructive
        loading={cancelMutation.isPending}
        onConfirm={() => {
          if (cancelSlotId) cancelMutation.mutate(cancelSlotId);
        }}
      />
    </div>
  );
}
