import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Award,
  CalendarDays,
  CheckCircle2,
  ChevronDown,
  ChevronUp,
  ClipboardList,
  Clock,
  ExternalLink,
  GraduationCap,
  MapPin,
  Users,
  XCircle,
} from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Avatar,
  Badge,
  Button,
  Card,
  CardSkeleton,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Progress,
  Select,
  StatCard,
  useToast,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import { useAuth } from '../lib/auth';
import type { ChildOverviewDto } from '../lib/types';

interface ConferenceSlotDto {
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
  parentName?: string | null;
  studentId?: string | null;
  studentName?: string | null;
  bookedAt?: string | null;
  parentNote?: string | null;
  teacherSummary?: string | null;
}

export function ParentDashboardPage() {
  const { user } = useAuth();
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const isVi = locale === 'vi';
  const intlLocale = isVi ? 'vi-VN' : 'en-US';

  const [linkCode, setLinkCode] = useState('');
  const [conferencesOpen, setConferencesOpen] = useState(true);
  const [bookingSlot, setBookingSlot] = useState<ConferenceSlotDto | null>(null);
  const [selectedChildId, setSelectedChildId] = useState('');
  const [parentNote, setParentNote] = useState('');
  const [cancellingSlotId, setCancellingSlotId] = useState<string | null>(null);

  const linkMutation = useMutation({
    mutationFn: async () =>
      (await api.post<{ studentName: string }>('/onboarding/parent-link', { code: linkCode.trim() })).data,
    onSuccess: (res) => {
      setLinkCode('');
      void queryClient.invalidateQueries({ queryKey: ['parent-children'] });
      toast({ tone: 'success', title: `Đã liên kết với học viên ${res.studentName}` });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const {
    data: children,
    isLoading,
    isError,
    error,
    refetch,
  } = useQuery({
    queryKey: ['parent-children'],
    queryFn: async () => (await api.get<ChildOverviewDto[]>('/parents/me/children')).data,
  });

  const conferencesQuery = useQuery({
    queryKey: ['parent-conferences-available'],
    queryFn: async () => (await api.get<ConferenceSlotDto[]>('/conferences/available')).data,
  });

  const bookConferenceMutation = useMutation({
    mutationFn: async (payload: { slotId: string; studentId: string; parentNote: string }) =>
      (
        await api.post<ConferenceSlotDto>(`/conferences/${payload.slotId}/book`, {
          studentId: payload.studentId,
          parentNote: payload.parentNote.trim() || null,
        })
      ).data,
    onSuccess: () => {
      setBookingSlot(null);
      setParentNote('');
      void queryClient.invalidateQueries({ queryKey: ['parent-conferences-available'] });
      toast({
        tone: 'success',
        title: isVi ? 'Đã đặt lịch họp phụ huynh' : 'Conference slot booked',
      });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể đặt lịch họp' : 'Failed to book conference slot',
        description: extractErrorMessage(err),
      });
    },
  });

  const cancelConferenceMutation = useMutation({
    mutationFn: async (slotId: string) => {
      setCancellingSlotId(slotId);
      return (await api.post<ConferenceSlotDto>(`/conferences/${slotId}/cancel`)).data;
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['parent-conferences-available'] });
      toast({
        tone: 'info',
        title: isVi ? 'Đã hủy lịch họp phụ huynh' : 'Conference booking cancelled',
      });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể hủy lịch họp' : 'Failed to cancel conference booking',
        description: extractErrorMessage(err),
      });
    },
    onSettled: () => {
      setCancellingSlotId(null);
    },
  });

  const list = children ?? [];
  const conferenceSlots = conferencesQuery.data ?? [];
  const childOptions = list.map((c) => ({ value: c.studentId, label: c.studentName }));

  function handleOpenBooking(slot: ConferenceSlotDto) {
    setBookingSlot(slot);
    setSelectedChildId((prev) =>
      prev && list.some((c) => c.studentId === prev) ? prev : list[0]?.studentId ?? ''
    );
    setParentNote('');
  }
  const totalAttendance = list.reduce((s, c) => s + c.presentCount + c.lateCount + c.absentCount, 0);
  const attendedCount = list.reduce((s, c) => s + c.presentCount + c.lateCount, 0);
  const attendanceRate = totalAttendance > 0 ? Math.round((attendedCount / totalAttendance) * 100) : 100;
  const totalRecentExams = list.reduce((s, c) => s + c.recentExams.length, 0);

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-ds-xl font-semibold text-fg">
          {t('dashboard.welcome', { name: user?.fullName ?? '' })}
        </h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">{t('dashboard.parent.subtitle')}</p>
      </div>

      <Card padding="sm" className="flex flex-wrap items-end gap-3">
        <div className="flex-1 min-w-[200px]">
          <Input
            label="Mã liên kết học viên / Parent Link Code"
            placeholder="VD: XY89ZT12"
            value={linkCode}
            onChange={(e) => setLinkCode(e.target.value.toUpperCase())}
          />
        </div>
        <Button
          size="md"
          disabled={!linkCode.trim()}
          loading={linkMutation.isPending}
          onClick={() => linkMutation.mutate()}
        >
          Liên kết con
        </Button>
      </Card>

      {isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(error)}
          onRetry={() => void refetch()}
          retryLabel={t('common.retry')}
        />
      ) : isLoading ? (
        <div className="space-y-4">
          <div className="grid gap-4 sm:grid-cols-3">
            {Array.from({ length: 3 }).map((_, i) => (
              <CardSkeleton key={i} rows={1} />
            ))}
          </div>
          <CardSkeleton rows={4} />
        </div>
      ) : list.length === 0 ? (
        <EmptyState
          icon={<Users className="h-5 w-5" />}
          title={t('dashboard.parent.noChildren')}
        />
      ) : (
        <>
          <div className="grid gap-4 sm:grid-cols-3">
            <StatCard
              label={t('dashboard.parent.linkedChildren')}
              value={list.length}
              icon={<Users className="h-4 w-4" />}
            />
            <StatCard
              label={t('dashboard.parent.attendanceRate')}
              value={`${attendanceRate}%`}
              tone={attendanceRate >= 80 ? 'success' : 'warning'}
              icon={<CheckCircle2 className="h-4 w-4" />}
            />
            <StatCard
              label={t('dashboard.parent.recentExamsCount')}
              value={totalRecentExams}
              icon={<Award className="h-4 w-4" />}
            />
          </div>

          <div className="space-y-5">
            {list.map((child) => {
              const totalSessions = child.presentCount + child.lateCount + child.absentCount;
              const childRate =
                totalSessions > 0
                  ? Math.round(((child.presentCount + child.lateCount) / totalSessions) * 100)
                  : 100;

              return (
                <Card key={child.studentId} className="space-y-5">
                  <div className="flex flex-wrap items-start justify-between gap-4">
                    <div className="flex items-center gap-3">
                      <Avatar name={child.studentName} size="md" />
                      <div>
                        <h2 className="text-ds-lg font-semibold text-fg">{child.studentName}</h2>
                        <div className="text-ds-xs text-fg-secondary">
                          {child.studentEmail} · {child.relationship}
                        </div>
                      </div>
                    </div>

                    <div className="flex flex-wrap gap-2">
                      <Badge tone="success" icon={<CheckCircle2 className="h-3 w-3" />}>
                        {t('dashboard.parent.present')}: {child.presentCount}
                      </Badge>
                      <Badge tone="warning" icon={<Clock className="h-3 w-3" />}>
                        {t('dashboard.parent.late')}: {child.lateCount}
                      </Badge>
                      <Badge tone="danger" icon={<XCircle className="h-3 w-3" />}>
                        {t('dashboard.parent.absent')}: {child.absentCount}
                      </Badge>
                    </div>
                  </div>

                  {totalSessions > 0 && (
                    <Progress
                      value={childRate}
                      tone={childRate >= 80 ? 'success' : 'warning'}
                      label={t('dashboard.parent.attendanceRate')}
                    />
                  )}

                  <div className="flex flex-wrap items-center gap-2 text-ds-sm">
                    <span className="inline-flex items-center gap-1.5 font-medium text-fg-secondary">
                      <GraduationCap className="h-4 w-4" aria-hidden="true" />
                      {t('dashboard.parent.enrolledClasses')}:
                    </span>
                    {child.enrolledClasses.length > 0 ? (
                      child.enrolledClasses.map((cls) => (
                        <Badge key={cls} tone="neutral">
                          {cls}
                        </Badge>
                      ))
                    ) : (
                      <span className="text-fg-secondary">{t('dashboard.parent.noClasses')}</span>
                    )}
                  </div>

                  <div className="grid gap-5 lg:grid-cols-2 pt-2 border-t border-border-subtle">
                    {/* Recent Exams */}
                    <div>
                      <h3 className="text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary mb-2.5 flex items-center gap-1.5">
                        <Award className="h-3.5 w-3.5" aria-hidden="true" />
                        {t('dashboard.parent.recentExams')}
                      </h3>
                      {child.recentExams.length === 0 ? (
                        <p className="text-ds-sm text-fg-secondary">{t('dashboard.parent.noExams')}</p>
                      ) : (
                        <div className="divide-y divide-border-subtle rounded-control border border-border">
                          {child.recentExams.map((ex) => (
                            <div key={ex.attemptId} className="flex items-center justify-between gap-3 px-3.5 py-2.5 text-ds-sm">
                              <span className="font-medium text-fg truncate">{ex.examTitle}</span>
                              <div className="flex items-center gap-2 shrink-0">
                                <span className="font-semibold tabular-nums text-fg">
                                  {ex.score} / {ex.maxScore}
                                </span>
                                <Badge tone={ex.isPassed ? 'success' : 'danger'}>
                                  {ex.isPassed ? t('dashboard.parent.passed') : t('dashboard.parent.failed')}
                                </Badge>
                              </div>
                            </div>
                          ))}
                        </div>
                      )}
                    </div>

                    {/* Progress Grades */}
                    <div>
                      <h3 className="text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary mb-2.5 flex items-center gap-1.5">
                        <ClipboardList className="h-3.5 w-3.5" aria-hidden="true" />
                        {t('dashboard.parent.progressGrades')}
                      </h3>
                      {child.progressGrades.length === 0 ? (
                        <p className="text-ds-sm text-fg-secondary">{t('dashboard.parent.noGrades')}</p>
                      ) : (
                        <div className="divide-y divide-border-subtle rounded-control border border-border">
                          {child.progressGrades.map((g) => (
                            <div key={g.id} className="flex items-center justify-between gap-3 px-3.5 py-2.5 text-ds-sm">
                              <div className="min-w-0">
                                <div className="font-medium text-fg truncate">{g.title}</div>
                                {g.comment && <div className="text-ds-xs text-fg-secondary truncate">{g.comment}</div>}
                              </div>
                              <span className="font-semibold tabular-nums text-fg shrink-0">
                                {g.score} / {g.maxScore}
                              </span>
                            </div>
                          ))}
                        </div>
                      )}
                    </div>
                  </div>
                </Card>
              );
            })}
          </div>
        </>
      )}

      {/* ADR-061: Collapsible Parent-Teacher Conferences Card */}
      <Card padding="sm" className="space-y-4">
        <button
          type="button"
          onClick={() => setConferencesOpen((open) => !open)}
          aria-expanded={conferencesOpen}
          className="flex w-full items-center justify-between gap-3 text-left min-h-[40px]"
        >
          <div className="flex items-center gap-2 min-w-0">
            <CalendarDays className="h-4 w-4 shrink-0 text-accent" aria-hidden="true" />
            <h2 className="text-ds-base font-semibold text-fg truncate">
              {isVi ? 'Đặt lịch họp phụ huynh' : 'Parent-Teacher Conferences'}
            </h2>
            {conferenceSlots.length > 0 && (
              <Badge tone="info">{conferenceSlots.length}</Badge>
            )}
          </div>
          {conferencesOpen ? (
            <ChevronUp className="h-4 w-4 shrink-0 text-fg-secondary" aria-hidden="true" />
          ) : (
            <ChevronDown className="h-4 w-4 shrink-0 text-fg-secondary" aria-hidden="true" />
          )}
        </button>

        {conferencesOpen && (
          <div className="space-y-3 border-t border-border-subtle pt-3">
            {conferencesQuery.isError ? (
              <ErrorState
                title={isVi ? 'Không thể tải lịch họp phụ huynh' : 'Failed to load conference slots'}
                description={extractErrorMessage(conferencesQuery.error)}
                onRetry={() => void conferencesQuery.refetch()}
                retryLabel={t('common.retry')}
              />
            ) : conferencesQuery.isLoading ? (
              <CardSkeleton rows={3} />
            ) : conferenceSlots.length === 0 ? (
              <EmptyState
                icon={<CalendarDays className="h-5 w-5" />}
                title={isVi ? 'Chưa có khung giờ họp phụ huynh nào' : 'No conference slots available'}
                description={
                  isVi
                    ? 'Khi giáo viên mở lịch họp cho lớp của con bạn, các khung giờ sẽ hiển thị tại đây.'
                    : 'Available time slots opened by your children’s teachers will appear here.'
                }
              />
            ) : (
              <div className="space-y-2.5">
                {conferenceSlots.map((slot) => {
                  const isBooked = slot.status === 'Booked';
                  const isOpen = slot.status === 'Open';
                  const isCompleted = slot.status === 'Completed';
                  const isLink = Boolean(
                    slot.locationOrMeetingUrl && /^https?:\/\//i.test(slot.locationOrMeetingUrl)
                  );
                  return (
                    <div
                      key={slot.id}
                      className="flex flex-col gap-3 rounded-control border border-border bg-surface/40 p-3 sm:flex-row sm:items-center sm:justify-between"
                    >
                      <div className="min-w-0 space-y-1">
                        <div className="flex flex-wrap items-center gap-1.5">
                          <span className="font-semibold text-ds-sm text-fg">{slot.teacherName}</span>
                          {slot.className && <Badge tone="neutral">{slot.className}</Badge>}
                          <Badge
                            tone={
                              isBooked
                                ? 'success'
                                : isCompleted
                                  ? 'info'
                                  : isOpen
                                    ? 'warning'
                                    : 'danger'
                            }
                          >
                            {isBooked
                              ? isVi
                                ? 'Đã đặt'
                                : 'Booked'
                              : isCompleted
                                ? isVi
                                  ? 'Hoàn thành'
                                  : 'Completed'
                                : isOpen
                                  ? isVi
                                    ? 'Còn trống'
                                    : 'Available'
                                  : isVi
                                    ? 'Đã hủy'
                                    : 'Cancelled'}
                          </Badge>
                        </div>

                        <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-ds-xs text-fg-secondary tabular-nums">
                          <span className="inline-flex items-center gap-1">
                            <Clock className="h-3.5 w-3.5" aria-hidden="true" />
                            {new Date(slot.startsAt).toLocaleDateString(intlLocale, {
                              weekday: 'short',
                              day: '2-digit',
                              month: '2-digit',
                              year: 'numeric',
                            })}{' '}
                            ·{' '}
                            {new Date(slot.startsAt).toLocaleTimeString(intlLocale, {
                              hour: '2-digit',
                              minute: '2-digit',
                            })}
                            {' - '}
                            {new Date(slot.endsAt).toLocaleTimeString(intlLocale, {
                              hour: '2-digit',
                              minute: '2-digit',
                            })}
                          </span>
                          {slot.locationOrMeetingUrl && (
                            <span className="inline-flex items-center gap-1">
                              <MapPin className="h-3.5 w-3.5" aria-hidden="true" />
                              {isLink ? (
                                <a
                                  href={slot.locationOrMeetingUrl}
                                  target="_blank"
                                  rel="noopener noreferrer"
                                  className="inline-flex items-center gap-1 text-accent hover:underline break-all"
                                >
                                  {isVi ? 'Mở liên kết họp' : 'Open meeting link'}
                                  <ExternalLink className="h-3 w-3" aria-hidden="true" />
                                </a>
                              ) : (
                                <span>{slot.locationOrMeetingUrl}</span>
                              )}
                            </span>
                          )}
                        </div>

                        {slot.studentName && (
                          <p className="text-ds-xs text-fg">
                            {isVi ? 'Học sinh' : 'Student'}:{' '}
                            <span className="font-medium">{slot.studentName}</span>
                          </p>
                        )}
                        {slot.notes && (
                          <p className="text-ds-xs text-fg-secondary">{slot.notes}</p>
                        )}
                        {slot.parentNote && (
                          <p className="text-ds-xs text-fg-secondary">
                            {isVi ? 'Ghi chú của bạn' : 'Your note'}: {slot.parentNote}
                          </p>
                        )}
                        {slot.teacherSummary && (
                          <p className="text-ds-xs text-fg">
                            {isVi ? 'Tổng kết của giáo viên' : 'Teacher summary'}: {slot.teacherSummary}
                          </p>
                        )}
                      </div>

                      <div className="flex shrink-0 items-center gap-2">
                        {isOpen && (
                          <Button
                            variant="primary"
                            size="sm"
                            disabled={list.length === 0}
                            onClick={() => handleOpenBooking(slot)}
                          >
                            {isVi ? 'Đặt lịch' : 'Book'}
                          </Button>
                        )}
                        {isBooked && (
                          <Button
                            variant="danger"
                            size="sm"
                            loading={cancellingSlotId === slot.id}
                            onClick={() => cancelConferenceMutation.mutate(slot.id)}
                          >
                            {isVi ? 'Hủy lịch' : 'Cancel'}
                          </Button>
                        )}
                      </div>
                    </div>
                  );
                })}
              </div>
            )}
          </div>
        )}
      </Card>

      {/* Book Conference Slot Dialog */}
      <Dialog
        open={Boolean(bookingSlot)}
        onOpenChange={(open) => !open && setBookingSlot(null)}
        title={isVi ? 'Đặt lịch họp phụ huynh' : 'Book Parent-Teacher Conference'}
        description={
          bookingSlot
            ? `${bookingSlot.teacherName} · ${new Date(bookingSlot.startsAt).toLocaleString(intlLocale)}`
            : undefined
        }
        size="sm"
      >
        <form
          className="space-y-4"
          onSubmit={(e) => {
            e.preventDefault();
            if (bookingSlot && selectedChildId) {
              bookConferenceMutation.mutate({
                slotId: bookingSlot.id,
                studentId: selectedChildId,
                parentNote,
              });
            }
          }}
        >
          <Select
            label={isVi ? 'Chọn con' : 'Select child'}
            placeholder={isVi ? 'Chọn học sinh...' : 'Select student...'}
            value={selectedChildId}
            onValueChange={setSelectedChildId}
            options={childOptions}
          />
          <Input
            label={isVi ? 'Ghi chú cho giáo viên (không bắt buộc)' : 'Note for teacher (optional)'}
            placeholder={
              isVi
                ? 'Ví dụ: Muốn trao đổi về tiến độ môn Toán...'
                : 'e.g., Would like to discuss math progress...'
            }
            value={parentNote}
            onChange={(e) => setParentNote(e.target.value)}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" size="sm" onClick={() => setBookingSlot(null)}>
              {isVi ? 'Hủy' : 'Cancel'}
            </Button>
            <Button
              type="submit"
              variant="primary"
              size="sm"
              disabled={!selectedChildId}
              loading={bookConferenceMutation.isPending}
            >
              {isVi ? 'Xác nhận đặt lịch' : 'Confirm Booking'}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
