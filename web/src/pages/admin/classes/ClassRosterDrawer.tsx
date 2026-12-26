import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle,
  ArrowRightLeft,
  CheckCircle2,
  Clock,
  MessageSquare,
  PauseCircle,
  PlayCircle,
  Send,
  UserCheck,
  UserPlus,
  Users,
  XCircle,
} from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  CardSkeleton,
  Checkbox,
  Dialog,
  Drawer,
  EmptyState,
  ErrorState,
  Input,
  Select,
  Tabs,
  Textarea,
  useToast,
  type BadgeTone,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type {
  ClassEnrollmentDetailDto,
  ClassGroupDto,
  ContactBookCategory,
  ContactBookEntryDto,
  UserDto,
} from '../../../lib/types';
import { SettlementPanel } from '../../../features/finance/SettlementPanel';
import { MoveStudentsDialog } from '../../../features/center/MoveStudentsDialog';

function statusTone(status: string): BadgeTone {
  switch (status) {
    case 'Active':
      return 'success';
    case 'OnHold':
    case 'Waitlisted':
      return 'warning';
    case 'Dropped':
      return 'danger';
    default:
      return 'info';
  }
}

interface ClassRosterDrawerProps {
  targetClass: ClassGroupDto | null;
  onClose: () => void;
  allClasses: ClassGroupDto[];
  students: UserDto[];
  onOpenStudentProfile: (studentId: string) => void;
}

export function ClassRosterDrawer({
  targetClass,
  onClose,
  allClasses,
  students,
  onOpenStudentProfile,
}: ClassRosterDrawerProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [isMoving, setIsMoving] = useState(false);

  // Waitlist add state
  const [waitlistStudentId, setWaitlistStudentId] = useState('');

  // Hold dialog state
  const [holdTarget, setHoldTarget] = useState<ClassEnrollmentDetailDto | null>(null);
  const [holdUntil, setHoldUntil] = useState('');
  const [holdReason, setHoldReason] = useState('');

  // Drop dialog state
  const [dropTarget, setDropTarget] = useState<ClassEnrollmentDetailDto | null>(null);
  const [dropReason, setDropReason] = useState('');

  // Transfer dialog state
  const [transferTarget, setTransferTarget] = useState<ClassEnrollmentDetailDto | null>(null);
  const [transferClassId, setTransferClassId] = useState('');
  const [transferReason, setTransferReason] = useState('');
  const [transferError, setTransferError] = useState<string | null>(null);

  // Contact book compose state
  const [cbStudentId, setCbStudentId] = useState('');
  const [cbCategory, setCbCategory] = useState<ContactBookCategory>('General');
  const [cbContent, setCbContent] = useState('');
  const [cbVisibleToParent, setCbVisibleToParent] = useState(true);

  const enrollmentsQuery = useQuery({
    queryKey: ['class-enrollments', targetClass?.id],
    queryFn: async () =>
      (await api.get<ClassEnrollmentDetailDto[]>(`/classes/${targetClass!.id}/enrollments`)).data,
    enabled: Boolean(targetClass),
  });

  const contactBookQuery = useQuery({
    queryKey: ['class-contact-book', targetClass?.id],
    queryFn: async () =>
      (await api.get<ContactBookEntryDto[]>(`/classes/${targetClass!.id}/contact-book`)).data,
    enabled: Boolean(targetClass),
  });

  const enrollments = enrollmentsQuery.data ?? [];
  const activeEnrollments = enrollments.filter((e) => e.status === 'Active');
  const waitlistedEnrollments = enrollments.filter((e) => e.status === 'Waitlisted');
  const otherEnrollments = enrollments.filter((e) => e.status !== 'Active' && e.status !== 'Waitlisted');

  const isFull = targetClass ? activeEnrollments.length >= targetClass.maxStudents : false;
  const movable = enrollments.filter((e) => e.status === 'Active' || e.status === 'OnHold');
  const openSeats = targetClass ? Math.max(0, targetClass.maxStudents - activeEnrollments.length) : 0;

  function invalidateRoster() {
    if (!targetClass) return;
    void queryClient.invalidateQueries({ queryKey: ['class-enrollments', targetClass.id] });
    void queryClient.invalidateQueries({ queryKey: ['classes'] });
  }

  const addToWaitlistMutation = useMutation({
    mutationFn: async () => {
      if (!targetClass) return;
      const sid = waitlistStudentId || students[0]?.id;
      if (!sid) return;
      await api.post(`/classes/${targetClass.id}/waitlist`, { studentId: sid });
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('lms.enrollment.addedToWaitlist') });
      invalidateRoster();
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const promoteWaitlistMutation = useMutation({
    mutationFn: async (studentId: string) => {
      if (!targetClass) return;
      await api.post(`/classes/${targetClass.id}/enrollments`, { studentId });
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('lms.enrolledSuccess') });
      invalidateRoster();
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('lms.conflictTitle'), description: extractErrorMessage(err) }),
  });

  const holdMutation = useMutation({
    mutationFn: async () => {
      if (!holdTarget) return;
      await api.post(`/enrollments/${holdTarget.id}/hold`, {
        holdUntil: holdUntil || null,
        reason: holdReason.trim() || null,
      });
    },
    onSuccess: () => {
      toast({ tone: 'info', title: t('lms.enrollment.heldSuccess') });
      setHoldTarget(null);
      setHoldUntil('');
      setHoldReason('');
      invalidateRoster();
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const resumeMutation = useMutation({
    mutationFn: async (enrollmentId: string) => {
      await api.post(`/enrollments/${enrollmentId}/resume`);
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('lms.enrollment.resumedSuccess') });
      invalidateRoster();
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const dropMutation = useMutation({
    mutationFn: async () => {
      if (!dropTarget) return;
      await api.post(`/enrollments/${dropTarget.id}/drop`, { reason: dropReason.trim() });
    },
    onSuccess: () => {
      toast({ tone: 'info', title: t('lms.enrollment.droppedSuccess') });
      setDropTarget(null);
      setDropReason('');
      invalidateRoster();
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const transferMutation = useMutation({
    mutationFn: async () => {
      if (!transferTarget || !transferClassId) return;
      await api.post(`/enrollments/${transferTarget.id}/transfer`, {
        targetClassGroupId: transferClassId,
        reason: transferReason.trim() || null,
      });
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('lms.enrollment.transferredSuccess') });
      setTransferTarget(null);
      setTransferClassId('');
      setTransferReason('');
      setTransferError(null);
      invalidateRoster();
    },
    onError: (err) => setTransferError(extractErrorMessage(err)),
  });

  const createContactBookMutation = useMutation({
    mutationFn: async () => {
      if (!targetClass) return;
      const sid = cbStudentId || activeEnrollments[0]?.studentId;
      if (!sid) return;
      await api.post(`/classes/${targetClass.id}/contact-book`, {
        studentId: sid,
        category: cbCategory,
        content: cbContent.trim(),
        visibleToParent: cbVisibleToParent,
      });
    },
    onSuccess: () => {
      setCbContent('');
      toast({ tone: 'success', title: t('lms.enrollment.contactBookSaved') });
      if (targetClass) {
        void queryClient.invalidateQueries({ queryKey: ['class-contact-book', targetClass.id] });
      }
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const targetClassOptions = allClasses
    .filter((c) => c.id !== targetClass?.id && c.isActive)
    .map((c) => ({
      value: c.id,
      label: `${c.code} - ${c.name} (${c.activeStudentCount}/${c.maxStudents})`,
    }));

  return (
    <>
      <Drawer
        open={Boolean(targetClass)}
        onOpenChange={(open) => !open && onClose()}
        title={targetClass ? `${targetClass.code} - ${targetClass.name} (${activeEnrollments.length}/${targetClass.maxStudents})` : ''}
        side="right"
        className="w-full sm:w-[600px] sm:max-w-[90vw]"
      >
        {targetClass && (
          <Tabs
            items={[
              {
                value: 'roster',
                label: `${t('lms.enrollment.rosterTab')} (${enrollments.length})`,
                icon: <Users className="h-4 w-4" />,
                content: enrollmentsQuery.isLoading ? (
                  <CardSkeleton rows={4} />
                ) : enrollmentsQuery.isError ? (
                  <ErrorState
                    title={t('common.somethingWentWrong')}
                    description={extractErrorMessage(enrollmentsQuery.error)}
                    onRetry={() => void enrollmentsQuery.refetch()}
                    retryLabel={t('common.retry')}
                  />
                ) : (
                  <div className="space-y-4">
                    {/* Waitlist promotion suggestion when seats are open */}
                    {openSeats > 0 && waitlistedEnrollments.length > 0 && (
                      <div className="rounded-control border border-info/30 bg-info-bg/60 p-3 text-ds-xs space-y-2">
                        <div className="font-semibold text-fg">
                          {t('lms.enrollment.waitlistSuggestionTitle', {
                            seats: openSeats,
                            waiting: waitlistedEnrollments.length,
                          })}
                        </div>
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <span className="text-fg-secondary">
                            {waitlistedEnrollments[0].studentName} ({waitlistedEnrollments[0].studentEmail})
                          </span>
                          <Button
                            size="sm"
                            variant="primary"
                            leftIcon={<UserCheck className="h-3.5 w-3.5" />}
                            loading={promoteWaitlistMutation.isPending}
                            onClick={() => promoteWaitlistMutation.mutate(waitlistedEnrollments[0].studentId)}
                          >
                            {t('lms.enrollment.promoteWaitlistBtn')}
                          </Button>
                        </div>
                      </div>
                    )}

                    {movable.length > 0 && (
                      <Button size="sm" variant="secondary" onClick={() => setIsMoving(true)}>
                        {t('moveStudents.open')}
                      </Button>
                    )}

                    {/* Quick add to waitlist when class is full */}
                    {isFull && students.length > 0 && (
                      <Card padding="sm" className="space-y-2">
                        <div className="text-ds-xs font-semibold text-warning">
                          {t('lms.enrollment.classFullWaitlistHint')}
                        </div>
                        <div className="flex flex-wrap items-end gap-2">
                          <div className="flex-1 min-w-[200px]">
                            <Select
                              label={t('lms.studentLabel')}
                              value={waitlistStudentId || students[0]?.id || ''}
                              onValueChange={setWaitlistStudentId}
                              options={students.map((st) => ({
                                value: st.id,
                                label: `${st.fullName} (${st.email})`,
                              }))}
                            />
                          </div>
                          <Button
                            size="sm"
                            variant="secondary"
                            leftIcon={<UserPlus className="h-3.5 w-3.5" />}
                            loading={addToWaitlistMutation.isPending}
                            onClick={() => addToWaitlistMutation.mutate()}
                          >
                            {t('lms.enrollment.addToWaitlistBtn')}
                          </Button>
                        </div>
                      </Card>
                    )}

                    {enrollments.length === 0 ? (
                      <EmptyState icon={<Users className="h-5 w-5" />} title={t('common.noData')} />
                    ) : (
                      <div className="space-y-2.5">
                        {[...activeEnrollments, ...waitlistedEnrollments, ...otherEnrollments].map((en) => (
                          <Card key={en.id} padding="sm" className="space-y-2">
                            <div className="flex items-start justify-between gap-2">
                              <div className="min-w-0">
                                <button
                                  type="button"
                                  onClick={() => onOpenStudentProfile(en.studentId)}
                                  className="text-left text-ds-sm font-semibold text-accent hover:underline truncate block"
                                >
                                  {en.studentName}
                                </button>
                                <div className="text-ds-xs text-fg-secondary truncate">{en.studentEmail}</div>
                              </div>
                              <Badge tone={statusTone(en.status)}>
                                {t(`lms.enrollment.status.${en.status}`, { defaultValue: en.status })}
                              </Badge>
                            </div>

                            {(en.holdUntil || en.statusReason) && (
                              <div className="text-ds-xs text-fg-secondary space-y-0.5">
                                {en.holdUntil && (
                                  <div className="inline-flex items-center gap-1 text-warning">
                                    <Clock className="h-3.5 w-3.5" />
                                    {t('lms.enrollment.holdUntilLabel')}: {en.holdUntil}
                                  </div>
                                )}
                                {en.statusReason && <div>{en.statusReason}</div>}
                              </div>
                            )}

                            <div className="flex flex-wrap items-center gap-1.5 pt-1.5 border-t border-border-subtle">
                              <Button
                                size="sm"
                                variant="text"
                                onClick={() => onOpenStudentProfile(en.studentId)}
                              >
                                {t('lms.enrollment.viewProfile360')}
                              </Button>

                              {en.status === 'Active' && (
                                <>
                                  <Button
                                    size="sm"
                                    variant="secondary"
                                    leftIcon={<PauseCircle className="h-3.5 w-3.5" />}
                                    onClick={() => {
                                      setHoldTarget(en);
                                      setHoldUntil('');
                                      setHoldReason('');
                                    }}
                                  >
                                    {t('lms.enrollment.holdBtn')}
                                  </Button>
                                  <Button
                                    size="sm"
                                    variant="secondary"
                                    leftIcon={<ArrowRightLeft className="h-3.5 w-3.5" />}
                                    disabled={targetClassOptions.length === 0}
                                    onClick={() => {
                                      setTransferTarget(en);
                                      setTransferClassId(targetClassOptions[0]?.value ?? '');
                                      setTransferReason('');
                                      setTransferError(null);
                                    }}
                                  >
                                    {t('lms.enrollment.transferBtn')}
                                  </Button>
                                  <Button
                                    size="sm"
                                    variant="text"
                                    className="ml-auto text-danger hover:bg-danger-bg"
                                    leftIcon={<XCircle className="h-3.5 w-3.5" />}
                                    onClick={() => {
                                      setDropTarget(en);
                                      setDropReason('');
                                    }}
                                  >
                                    {t('lms.enrollment.dropBtn')}
                                  </Button>
                                </>
                              )}

                              {en.status === 'OnHold' && (
                                <>
                                  <Button
                                    size="sm"
                                    variant="primary"
                                    leftIcon={<PlayCircle className="h-3.5 w-3.5" />}
                                    loading={resumeMutation.isPending}
                                    onClick={() => resumeMutation.mutate(en.id)}
                                  >
                                    {t('lms.enrollment.resumeBtn')}
                                  </Button>
                                  <Button
                                    size="sm"
                                    variant="text"
                                    className="ml-auto text-danger hover:bg-danger-bg"
                                    leftIcon={<XCircle className="h-3.5 w-3.5" />}
                                    onClick={() => {
                                      setDropTarget(en);
                                      setDropReason('');
                                    }}
                                  >
                                    {t('lms.enrollment.dropBtn')}
                                  </Button>
                                </>
                              )}

                              {en.status === 'Waitlisted' && openSeats > 0 && (
                                <Button
                                  size="sm"
                                  variant="primary"
                                  leftIcon={<UserCheck className="h-3.5 w-3.5" />}
                                  loading={promoteWaitlistMutation.isPending}
                                  onClick={() => promoteWaitlistMutation.mutate(en.studentId)}
                                >
                                  {t('lms.enrollment.promoteWaitlistBtn')}
                                </Button>
                              )}
                            </div>
                          </Card>
                        ))}
                      </div>
                    )}
                  </div>
                ),
              },
              {
                value: 'contactBook',
                label: `${t('lms.enrollment.contactBookTab')} (${contactBookQuery.data?.length ?? 0})`,
                icon: <MessageSquare className="h-4 w-4" />,
                content: (
                  <div className="space-y-4">
                    {activeEnrollments.length > 0 && (
                      <Card padding="sm">
                        <form
                          onSubmit={(e: FormEvent) => {
                            e.preventDefault();
                            if (cbContent.trim()) createContactBookMutation.mutate();
                          }}
                          className="space-y-3"
                        >
                          <div className="grid gap-3 sm:grid-cols-2">
                            <Select
                              label={t('lms.studentLabel')}
                              value={cbStudentId || activeEnrollments[0]?.studentId || ''}
                              onValueChange={setCbStudentId}
                              options={activeEnrollments.map((e) => ({
                                value: e.studentId,
                                label: e.studentName,
                              }))}
                            />
                            <Select
                              label={t('lms.enrollment.categoryLabel')}
                              value={cbCategory}
                              onValueChange={(v) => setCbCategory(v as ContactBookCategory)}
                              options={[
                                { value: 'General', label: 'General' },
                                { value: 'Praise', label: 'Praise' },
                                { value: 'Warning', label: 'Warning' },
                                { value: 'Homework', label: 'Homework' },
                                { value: 'Attendance', label: 'Attendance' },
                              ]}
                            />
                          </div>
                          <Textarea
                            label={t('lms.enrollment.contactBookContent')}
                            required
                            rows={2}
                            value={cbContent}
                            onChange={(e) => setCbContent(e.target.value)}
                          />
                          <div className="flex flex-wrap items-center justify-between gap-2">
                            <Checkbox
                              checked={cbVisibleToParent}
                              onCheckedChange={(v) => setCbVisibleToParent(Boolean(v))}
                              label={t('lms.enrollment.visibleToParent')}
                            />
                            <Button
                              type="submit"
                              size="sm"
                              leftIcon={<Send className="h-3.5 w-3.5" />}
                              loading={createContactBookMutation.isPending}
                              disabled={!cbContent.trim()}
                            >
                              {t('lms.enrollment.sendContactBook')}
                            </Button>
                          </div>
                        </form>
                      </Card>
                    )}

                    {contactBookQuery.isLoading ? (
                      <CardSkeleton rows={3} />
                    ) : (contactBookQuery.data?.length ?? 0) === 0 ? (
                      <EmptyState icon={<MessageSquare className="h-5 w-5" />} title={t('common.noData')} />
                    ) : (
                      <div className="space-y-2.5">
                        {contactBookQuery.data!.map((cb) => (
                          <Card key={cb.id} padding="sm" className="space-y-1.5">
                            <div className="flex items-center justify-between gap-2">
                              <div className="flex items-center gap-2 min-w-0">
                                <span className="text-ds-sm font-semibold text-fg truncate">{cb.studentName}</span>
                                <Badge tone="info">{cb.category}</Badge>
                              </div>
                              <span className="text-ds-xs text-fg-secondary shrink-0">
                                {new Date(cb.createdAt).toLocaleDateString(intlLocale)}
                              </span>
                            </div>
                            <p className="text-ds-sm text-fg">{cb.content}</p>
                            <div className="flex items-center justify-between text-[11px] text-fg-secondary">
                              <span>{cb.authorName}</span>
                              {cb.parentAcknowledgedAt ? (
                                <span className="inline-flex items-center gap-1 text-success font-medium">
                                  <CheckCircle2 className="h-3.5 w-3.5" />
                                  {t('lms.enrollment.parentReadAt', {
                                    date: new Date(cb.parentAcknowledgedAt).toLocaleString(intlLocale),
                                  })}
                                </span>
                              ) : (
                                <span>{t('lms.enrollment.parentUnread')}</span>
                              )}
                            </div>
                          </Card>
                        ))}
                      </div>
                    )}
                  </div>
                ),
              },
            ]}
          />
        )}
      </Drawer>

      {isMoving && targetClass && <MoveStudentsDialog classId={targetClass.id} classes={allClasses} students={movable} onClose={() => setIsMoving(false)} />}

      {/* Hold Enrollment Dialog */}
      <Dialog
        open={Boolean(holdTarget)}
        onOpenChange={(open) => !open && setHoldTarget(null)}
        title={t('lms.enrollment.holdTitle', { name: holdTarget?.studentName ?? '' })}
        size="sm"
      >
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            holdMutation.mutate();
          }}
          className="space-y-3"
        >
          <Input
            label={t('lms.enrollment.holdUntilLabel')}
            type="date"
            value={holdUntil}
            onChange={(e) => setHoldUntil(e.target.value)}
          />
          <Textarea
            label={t('lms.ops.reasonRequired')}
            required
            rows={2}
            value={holdReason}
            onChange={(e) => setHoldReason(e.target.value)}
          />
          {holdTarget && <SettlementPanel enrollmentId={holdTarget.id} />}
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setHoldTarget(null)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={holdMutation.isPending} disabled={!holdReason.trim()}>
              {t('lms.enrollment.holdBtn')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Drop Enrollment Dialog */}
      <Dialog
        open={Boolean(dropTarget)}
        onOpenChange={(open) => !open && setDropTarget(null)}
        title={t('lms.enrollment.dropTitle', { name: dropTarget?.studentName ?? '' })}
        size="sm"
      >
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            if (dropReason.trim()) dropMutation.mutate();
          }}
          className="space-y-3"
        >
          <div role="alert" className="rounded-control border border-danger/30 bg-danger-bg px-3 py-2 text-ds-xs text-danger">
            {t('lms.enrollment.dropConsequence')}
          </div>
          <Textarea
            label={t('lms.ops.reasonRequired')}
            required
            rows={2}
            value={dropReason}
            onChange={(e) => setDropReason(e.target.value)}
          />
          {dropTarget && <SettlementPanel enrollmentId={dropTarget.id} />}
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setDropTarget(null)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" variant="danger" loading={dropMutation.isPending} disabled={!dropReason.trim()}>
              {t('lms.enrollment.dropBtn')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Transfer Enrollment Dialog */}
      <Dialog
        open={Boolean(transferTarget)}
        onOpenChange={(open) => !open && setTransferTarget(null)}
        title={t('lms.enrollment.transferTitle', { name: transferTarget?.studentName ?? '' })}
        size="md"
      >
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            transferMutation.mutate();
          }}
          className="space-y-3"
        >
          <Select
            label={t('lms.enrollment.targetClassLabel')}
            value={transferClassId}
            onValueChange={setTransferClassId}
            options={targetClassOptions}
          />
          <Textarea
            label={t('lms.ops.notesOptional')}
            rows={2}
            value={transferReason}
            onChange={(e) => setTransferReason(e.target.value)}
          />
          {transferError && (
            <div role="alert" className="flex items-start gap-2 rounded-control border border-warning/40 bg-warning-bg px-3.5 py-2.5 text-ds-sm text-warning">
              <AlertTriangle className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
              <div className="text-ds-xs">{transferError}</div>
            </div>
          )}
          {transferTarget && <SettlementPanel enrollmentId={transferTarget.id} />}
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setTransferTarget(null)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={transferMutation.isPending} disabled={!transferClassId}>
              {t('lms.enrollment.transferBtn')}
            </Button>
          </div>
        </form>
      </Dialog>
    </>
  );
}
