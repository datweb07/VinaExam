import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Ban,
  Calendar,
  Check,
  Clock,
  Copy,
  KeyRound,
  Link2,
  Plus,
  Search,
  UserCircle2,
  Users,
} from 'lucide-react';
import { FormEvent, useMemo, useState } from 'react';
import {
  Avatar,
  Badge,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Chip,
  ConfirmDialog,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Select,
  useToast,
  type BadgeTone,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type {
  ClassEnrollmentDetailDto,
  ClassGroupDto,
  EnrollmentStatus,
} from '../../../lib/types';
import { StudentProfileDrawer } from '../../admin/students/StudentProfileDrawer';

interface ClassJoinCodeDto {
  id: string;
  classGroupId: string;
  code: string;
  expiresAt?: string | null;
  maxUses?: number | null;
  usedCount: number;
  isRevoked: boolean;
  createdAt: string;
}

interface ParentLinkCodeDto {
  id: string;
  studentId: string;
  studentName: string;
  code: string;
  expiresAt: string;
}

type StatusFilter = 'All' | EnrollmentStatus;

const STATUS_FILTERS: StatusFilter[] = [
  'All',
  'Active',
  'OnHold',
  'Dropped',
  'Waitlisted',
  'Completed',
];

function enrollmentStatusTone(status: EnrollmentStatus): BadgeTone {
  switch (status) {
    case 'Active':
      return 'success';
    case 'OnHold':
    case 'Waitlisted':
      return 'warning';
    case 'Dropped':
      return 'danger';
    case 'Completed':
    default:
      return 'info';
  }
}

function enrollmentStatusLabel(status: StatusFilter, vi: boolean): string {
  switch (status) {
    case 'All':
      return vi ? 'Tất cả' : 'All';
    case 'Active':
      return vi ? 'Đang học' : 'Active';
    case 'OnHold':
      return vi ? 'Bảo lưu' : 'On Hold';
    case 'Dropped':
      return vi ? 'Nghỉ học' : 'Dropped';
    case 'Waitlisted':
      return vi ? 'Danh sách chờ' : 'Waitlisted';
    case 'Completed':
      return vi ? 'Hoàn thành' : 'Completed';
  }
}

export function TeacherStudentsPage() {
  const { locale } = useLocale();
  const vi = locale === 'vi';
  const intlLocale = vi ? 'vi-VN' : 'en-US';
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [selectedClassId, setSelectedClassId] = useState('');
  const [statusFilter, setStatusFilter] = useState<StatusFilter>('All');
  const [searchQuery, setSearchQuery] = useState('');

  // 360° Student Profile Drawer
  const [selectedStudentId, setSelectedStudentId] = useState<string | null>(null);

  // Parent Link Code Dialog
  const [parentCodeResult, setParentCodeResult] = useState<ParentLinkCodeDto | null>(null);
  const [generatingParentForId, setGeneratingParentForId] = useState<string | null>(null);
  const [copiedKey, setCopiedKey] = useState<string | null>(null);

  // Create Join Code Dialog
  const [createJoinOpen, setCreateJoinOpen] = useState(false);
  const [joinExpiresInDays, setJoinExpiresInDays] = useState('14');
  const [joinMaxUses, setJoinMaxUses] = useState('');

  // Revoke Join Code Confirm Dialog
  const [revokeTarget, setRevokeTarget] = useState<ClassJoinCodeDto | null>(null);

  // Fetch classes
  const classesQuery = useQuery({
    queryKey: ['teacher-students-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const classes = classesQuery.data ?? [];
  const activeClassId = selectedClassId || classes[0]?.id || '';
  const activeClass = useMemo(
    () => classes.find((c) => c.id === activeClassId) ?? null,
    [classes, activeClassId]
  );

  // Fetch enrollments
  const enrollmentsQuery = useQuery({
    queryKey: ['class-enrollments', activeClassId],
    queryFn: async () =>
      (await api.get<ClassEnrollmentDetailDto[]>(`/classes/${activeClassId}/enrollments`)).data,
    enabled: Boolean(activeClassId),
  });

  // Fetch join codes
  const joinCodesQuery = useQuery({
    queryKey: ['class-join-codes', activeClassId],
    queryFn: async () =>
      (await api.get<ClassJoinCodeDto[]>(`/onboarding/classes/${activeClassId}/join-codes`)).data,
    enabled: Boolean(activeClassId),
  });

  const enrollments = enrollmentsQuery.data ?? [];
  const joinCodes = joinCodesQuery.data ?? [];

  // Status counts for filter chips
  const statusCounts = useMemo(() => {
    const counts: Record<StatusFilter, number> = {
      All: enrollments.length,
      Active: 0,
      OnHold: 0,
      Dropped: 0,
      Waitlisted: 0,
      Completed: 0,
    };
    for (const en of enrollments) {
      if (en.status in counts) {
        counts[en.status] += 1;
      }
    }
    return counts;
  }, [enrollments]);

  // Filtered roster
  const filteredEnrollments = useMemo(() => {
    const q = searchQuery.trim().toLowerCase();
    return enrollments.filter((en) => {
      if (statusFilter !== 'All' && en.status !== statusFilter) return false;
      if (!q) return true;
      return (
        en.studentName.toLowerCase().includes(q) ||
        en.studentEmail.toLowerCase().includes(q) ||
        (en.statusReason ?? '').toLowerCase().includes(q)
      );
    });
  }, [enrollments, statusFilter, searchQuery]);

  // Copy helper
  async function handleCopy(text: string, key: string) {
    try {
      await navigator.clipboard.writeText(text);
      setCopiedKey(key);
      toast({
        tone: 'success',
        title: vi ? 'Đã sao chép mã' : 'Code copied to clipboard',
      });
      window.setTimeout(() => {
        setCopiedKey((curr) => (curr === key ? null : curr));
      }, 2000);
    } catch {
      toast({
        tone: 'danger',
        title: vi ? 'Không thể sao chép' : 'Failed to copy',
      });
    }
  }

  // Generate parent link code mutation
  const parentLinkMutation = useMutation({
    mutationFn: async (studentId: string) => {
      setGeneratingParentForId(studentId);
      const res = await api.post<ParentLinkCodeDto>(
        `/onboarding/students/${studentId}/parent-link-code`
      );
      return res.data;
    },
    onSuccess: (data) => {
      setParentCodeResult(data);
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: vi ? 'Không tạo được mã liên kết phụ huynh' : 'Failed to generate parent link code',
        description: extractErrorMessage(err),
      }),
    onSettled: () => {
      setGeneratingParentForId(null);
    },
  });

  // Create class join code mutation
  const createJoinCodeMutation = useMutation({
    mutationFn: async () => {
      const expiresNum = joinExpiresInDays.trim() ? Number(joinExpiresInDays) : null;
      const maxUsesNum = joinMaxUses.trim() ? Number(joinMaxUses) : null;
      await api.post(`/onboarding/classes/${activeClassId}/join-codes`, {
        expiresInDays: expiresNum && Number.isFinite(expiresNum) ? expiresNum : 14,
        maxUses: maxUsesNum && Number.isFinite(maxUsesNum) && maxUsesNum > 0 ? maxUsesNum : null,
      });
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: vi ? 'Đã tạo mã tham gia lớp' : 'Class join code created',
      });
      setCreateJoinOpen(false);
      setJoinExpiresInDays('14');
      setJoinMaxUses('');
      void queryClient.invalidateQueries({ queryKey: ['class-join-codes', activeClassId] });
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: vi ? 'Không tạo được mã tham gia' : 'Failed to create join code',
        description: extractErrorMessage(err),
      }),
  });

  // Revoke join code mutation
  const revokeJoinCodeMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/onboarding/join-codes/${id}/revoke`);
    },
    onSuccess: () => {
      toast({
        tone: 'info',
        title: vi ? 'Đã thu hồi mã tham gia' : 'Join code revoked',
      });
      setRevokeTarget(null);
      void queryClient.invalidateQueries({ queryKey: ['class-join-codes', activeClassId] });
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: vi ? 'Thu hồi mã thất bại' : 'Failed to revoke join code',
        description: extractErrorMessage(err),
      }),
  });

  function isCodeExpired(code: ClassJoinCodeDto): boolean {
    if (!code.expiresAt) return false;
    return new Date(code.expiresAt).getTime() < Date.now();
  }

  function isCodeExhausted(code: ClassJoinCodeDto): boolean {
    return Boolean(code.maxUses && code.usedCount >= code.maxUses);
  }

  return (
    <div className="space-y-6">
      {/* Page Header & Class Selector */}
      <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="text-ds-2xl font-bold tracking-tight text-fg">
            {vi ? 'Học viên & Mã tham gia lớp' : 'Class Roster & Join Codes'}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {vi
              ? 'Xem hồ sơ 360° học viên, tạo mã liên kết phụ huynh và quản lý mã tham gia lớp.'
              : 'Inspect 360° student profiles, issue parent link codes, and manage class join codes.'}
          </p>
        </div>

        <div className="w-full sm:w-80">
          <Select
            label={vi ? 'Chọn lớp học' : 'Select class'}
            value={activeClassId}
            onValueChange={(val) => {
              setSelectedClassId(val);
              setStatusFilter('All');
              setSearchQuery('');
            }}
            placeholder={vi ? 'Chọn lớp...' : 'Choose a class...'}
            options={classes.map((c) => ({
              value: c.id,
              label: `${c.code} - ${c.name} (${c.activeStudentCount}/${c.maxStudents})`,
            }))}
          />
        </div>
      </div>

      {classesQuery.isLoading ? (
        <CardSkeleton rows={4} />
      ) : classesQuery.isError ? (
        <ErrorState
          title={vi ? 'Không tải được danh sách lớp' : 'Failed to load classes'}
          description={extractErrorMessage(classesQuery.error)}
          onRetry={() => void classesQuery.refetch()}
          retryLabel={vi ? 'Thử lại' : 'Retry'}
        />
      ) : classes.length === 0 ? (
        <EmptyState
          icon={<Users className="h-6 w-6" />}
          title={vi ? 'Chưa có lớp học nào được phân công' : 'No assigned classes yet'}
          description={
            vi
              ? 'Khi quản trị viên phân công lớp cho bạn, danh sách học viên sẽ hiển thị tại đây.'
              : 'Once an administrator assigns classes to you, your class roster will appear here.'
          }
        />
      ) : (
        <div className="grid gap-6 xl:grid-cols-3">
          {/* Roster Section (2/3 width on xl) */}
          <div className="xl:col-span-2 space-y-4">
            <Card padding="none" className="overflow-hidden">
              <div className="space-y-4 border-b border-border p-5">
                <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
                  <div>
                    <h2 className="text-ds-base font-semibold text-fg">
                      {vi ? 'Danh sách học viên' : 'Student Roster'}
                      {activeClass ? ` · ${activeClass.code}` : ''}
                    </h2>
                    <p className="text-ds-xs text-fg-secondary">
                      {vi
                        ? `Hiển thị ${filteredEnrollments.length} / ${enrollments.length} học viên`
                        : `Showing ${filteredEnrollments.length} of ${enrollments.length} students`}
                    </p>
                  </div>
                  <div className="w-full sm:w-64">
                    <Input
                      placeholder={vi ? 'Tìm theo tên hoặc email...' : 'Search by name or email...'}
                      leftIcon={<Search className="h-4 w-4" />}
                      value={searchQuery}
                      onChange={(e) => setSearchQuery(e.target.value)}
                    />
                  </div>
                </div>

                {/* Status Filter Chips */}
                <div className="flex flex-wrap items-center gap-1.5">
                  {STATUS_FILTERS.map((st) => (
                    <Chip
                      key={st}
                      label={`${enrollmentStatusLabel(st, vi)} (${statusCounts[st]})`}
                      selected={statusFilter === st}
                      onClick={() => setStatusFilter(st)}
                    />
                  ))}
                </div>
              </div>

              {enrollmentsQuery.isLoading ? (
                <div className="p-5">
                  <CardSkeleton rows={4} />
                </div>
              ) : enrollmentsQuery.isError ? (
                <div className="p-5">
                  <ErrorState
                    title={vi ? 'Không tải được danh sách học viên' : 'Failed to load roster'}
                    description={extractErrorMessage(enrollmentsQuery.error)}
                    onRetry={() => void enrollmentsQuery.refetch()}
                    retryLabel={vi ? 'Thử lại' : 'Retry'}
                  />
                </div>
              ) : filteredEnrollments.length === 0 ? (
                <div className="p-6">
                  <EmptyState
                    icon={<Users className="h-5 w-5" />}
                    title={vi ? 'Không có học viên phù hợp' : 'No matching students'}
                    description={
                      vi
                        ? 'Thử thay đổi bộ lọc trạng thái hoặc từ khóa tìm kiếm.'
                        : 'Try adjusting the status filter or search query.'
                    }
                  />
                </div>
              ) : (
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-ds-sm">
                    <thead className="bg-surface border-b border-border text-ds-xs font-medium text-fg-secondary">
                      <tr>
                        <th className="px-4 py-2.5">{vi ? 'Học viên' : 'Student'}</th>
                        <th className="px-4 py-2.5">{vi ? 'Trạng thái' : 'Status'}</th>
                        <th className="px-4 py-2.5">{vi ? 'Ghi chú / Bảo lưu' : 'Hold / Reason'}</th>
                        <th className="px-4 py-2.5">{vi ? 'Ngày ghi danh' : 'Enrolled'}</th>
                        <th className="px-4 py-2.5 text-right">{vi ? 'Thao tác' : 'Actions'}</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-border-subtle">
                      {filteredEnrollments.map((en) => (
                        <tr key={en.id} className="hover:bg-surface/60">
                          <td className="px-4 py-3">
                            <div className="flex items-center gap-3 min-w-0">
                              <Avatar name={en.studentName} size="sm" />
                              <div className="min-w-0">
                                <button
                                  type="button"
                                  onClick={() => setSelectedStudentId(en.studentId)}
                                  className="text-left font-medium text-fg hover:text-accent hover:underline truncate block"
                                >
                                  {en.studentName}
                                </button>
                                <div className="text-ds-xs text-fg-secondary truncate">
                                  {en.studentEmail}
                                </div>
                              </div>
                            </div>
                          </td>
                          <td className="px-4 py-3">
                            <Badge tone={enrollmentStatusTone(en.status)}>
                              {enrollmentStatusLabel(en.status, vi)}
                            </Badge>
                          </td>
                          <td className="px-4 py-3 text-ds-xs text-fg-secondary max-w-[220px]">
                            {en.holdUntil || en.statusReason ? (
                              <div className="space-y-0.5">
                                {en.holdUntil && (
                                  <div className="inline-flex items-center gap-1 text-warning font-medium">
                                    <Clock className="h-3.5 w-3.5 shrink-0" />
                                    <span>
                                      {vi ? 'Đến' : 'Until'}: {en.holdUntil}
                                    </span>
                                  </div>
                                )}
                                {en.statusReason && (
                                  <div className="truncate" title={en.statusReason}>
                                    {en.statusReason}
                                  </div>
                                )}
                              </div>
                            ) : (
                              <span>-</span>
                            )}
                          </td>
                          <td className="px-4 py-3 text-ds-xs text-fg-secondary whitespace-nowrap">
                            <span className="inline-flex items-center gap-1">
                              <Calendar className="h-3.5 w-3.5 shrink-0" />
                              {new Date(en.enrolledAt).toLocaleDateString(intlLocale)}
                            </span>
                          </td>
                          <td className="px-4 py-3 text-right">
                            <div className="inline-flex flex-wrap items-center justify-end gap-1.5">
                              <Button
                                size="sm"
                                variant="secondary"
                                leftIcon={<UserCircle2 className="h-3.5 w-3.5" />}
                                onClick={() => setSelectedStudentId(en.studentId)}
                              >
                                {vi ? 'Hồ sơ 360°' : '360° Profile'}
                              </Button>
                              <Button
                                size="sm"
                                variant="text"
                                leftIcon={<Link2 className="h-3.5 w-3.5" />}
                                loading={
                                  parentLinkMutation.isPending &&
                                  generatingParentForId === en.studentId
                                }
                                onClick={() => parentLinkMutation.mutate(en.studentId)}
                              >
                                {vi ? 'Mã phụ huynh' : 'Parent Link Code'}
                              </Button>
                            </div>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </Card>
          </div>

          {/* Class Join Codes Panel (1/3 width on xl) */}
          <div className="space-y-4">
            <Card className="space-y-4">
              <CardHeader
                title={vi ? 'Mã tham gia lớp' : 'Class Join Codes'}
                description={
                  vi
                    ? 'Học viên dùng mã này để tự tham gia vào lớp học.'
                    : 'Students redeem these codes to self-enroll in this class.'
                }
                action={
                  <Button
                    variant="accent"
                    size="sm"
                    leftIcon={<Plus className="h-3.5 w-3.5" />}
                    onClick={() => setCreateJoinOpen(true)}
                  >
                    {vi ? 'Tạo mã' : 'Create Code'}
                  </Button>
                }
              />

              {joinCodesQuery.isLoading ? (
                <CardSkeleton rows={3} />
              ) : joinCodesQuery.isError ? (
                <ErrorState
                  title={vi ? 'Không tải được mã tham gia' : 'Failed to load join codes'}
                  description={extractErrorMessage(joinCodesQuery.error)}
                  onRetry={() => void joinCodesQuery.refetch()}
                  retryLabel={vi ? 'Thử lại' : 'Retry'}
                />
              ) : joinCodes.length === 0 ? (
                <EmptyState
                  icon={<KeyRound className="h-5 w-5" />}
                  title={vi ? 'Chưa có mã tham gia nào' : 'No join codes yet'}
                  description={
                    vi
                      ? 'Nhấn "Tạo mã" để phát hành mã tham gia cho lớp này.'
                      : 'Click "Create Code" to generate a join code for this class.'
                  }
                />
              ) : (
                <div className="space-y-2.5">
                  {joinCodes.map((jc) => {
                    const expired = isCodeExpired(jc);
                    const exhausted = isCodeExhausted(jc);
                    const isActive = !jc.isRevoked && !expired && !exhausted;

                    return (
                      <div
                        key={jc.id}
                        className="rounded-control border border-border bg-surface/40 p-3 space-y-2"
                      >
                        <div className="flex items-center justify-between gap-2">
                          <code className="font-mono text-ds-sm font-bold tracking-wider text-fg">
                            {jc.code}
                          </code>
                          {jc.isRevoked ? (
                            <Badge tone="danger">{vi ? 'Đã thu hồi' : 'Revoked'}</Badge>
                          ) : expired ? (
                            <Badge tone="warning">{vi ? 'Hết hạn' : 'Expired'}</Badge>
                          ) : exhausted ? (
                            <Badge tone="neutral">{vi ? 'Hết lượt' : 'Maxed out'}</Badge>
                          ) : (
                            <Badge tone="success">{vi ? 'Đang hoạt động' : 'Active'}</Badge>
                          )}
                        </div>

                        <div className="flex flex-wrap items-center justify-between gap-2 text-ds-xs text-fg-secondary">
                          <span>
                            {vi ? 'Đã dùng' : 'Uses'}:{' '}
                            <strong className="tabular-nums text-fg">
                              {jc.usedCount}
                              {jc.maxUses ? ` / ${jc.maxUses}` : ''}
                            </strong>
                          </span>
                          <span>
                            {jc.expiresAt
                              ? `${vi ? 'Hết hạn' : 'Expires'}: ${new Date(jc.expiresAt).toLocaleDateString(intlLocale)}`
                              : vi
                                ? 'Không giới hạn hạn dùng'
                                : 'No expiry'}
                          </span>
                        </div>

                        <div className="flex items-center justify-end gap-1.5 pt-1 border-t border-border-subtle">
                          <Button
                            size="sm"
                            variant="secondary"
                            leftIcon={
                              copiedKey === jc.id ? (
                                <Check className="h-3.5 w-3.5 text-success" />
                              ) : (
                                <Copy className="h-3.5 w-3.5" />
                              )
                            }
                            onClick={() => void handleCopy(jc.code, jc.id)}
                          >
                            {copiedKey === jc.id
                              ? vi
                                ? 'Đã chép'
                                : 'Copied'
                              : vi
                                ? 'Sao chép'
                                : 'Copy'}
                          </Button>
                          {isActive && (
                            <Button
                              size="sm"
                              variant="text"
                              className="text-danger hover:bg-danger-bg"
                              leftIcon={<Ban className="h-3.5 w-3.5" />}
                              onClick={() => setRevokeTarget(jc)}
                            >
                              {vi ? 'Thu hồi' : 'Revoke'}
                            </Button>
                          )}
                        </div>
                      </div>
                    );
                  })}
                </div>
              )}
            </Card>
          </div>
        </div>
      )}

      {/* 360° Student Profile Drawer (Invoices hidden for Teachers) */}
      <StudentProfileDrawer
        studentId={selectedStudentId}
        onClose={() => setSelectedStudentId(null)}
        hideInvoices
      />

      {/* Parent Link Code Result Dialog */}
      <Dialog
        open={Boolean(parentCodeResult)}
        onOpenChange={(open) => !open && setParentCodeResult(null)}
        size="sm"
        title={vi ? 'Mã liên kết phụ huynh' : 'Parent Link Code'}
        description={
          parentCodeResult
            ? vi
              ? `Gửi mã này cho phụ huynh của ${parentCodeResult.studentName} để liên kết tài khoản.`
              : `Share this code with ${parentCodeResult.studentName}'s parent to link their account.`
            : undefined
        }
        footer={
          <Button variant="primary" onClick={() => setParentCodeResult(null)}>
            {vi ? 'Đóng' : 'Done'}
          </Button>
        }
      >
        {parentCodeResult && (
          <div className="space-y-4">
            <div className="flex items-center justify-between gap-3 rounded-control border border-border bg-surface p-4">
              <code className="font-mono text-ds-xl font-bold tracking-widest text-fg">
                {parentCodeResult.code}
              </code>
              <Button
                size="sm"
                variant="secondary"
                leftIcon={
                  copiedKey === 'parent-code' ? (
                    <Check className="h-3.5 w-3.5 text-success" />
                  ) : (
                    <Copy className="h-3.5 w-3.5" />
                  )
                }
                onClick={() => void handleCopy(parentCodeResult.code, 'parent-code')}
              >
                {copiedKey === 'parent-code'
                  ? vi
                    ? 'Đã chép'
                    : 'Copied'
                  : vi
                    ? 'Sao chép'
                    : 'Copy'}
              </Button>
            </div>
            <p className="text-ds-xs text-fg-secondary">
              {vi ? 'Hiệu lực đến' : 'Valid until'}:{' '}
              <strong className="text-fg">
                {new Date(parentCodeResult.expiresAt).toLocaleString(intlLocale)}
              </strong>
            </p>
          </div>
        )}
      </Dialog>

      {/* Create Join Code Dialog */}
      <Dialog
        open={createJoinOpen}
        onOpenChange={setCreateJoinOpen}
        size="sm"
        title={vi ? 'Tạo mã tham gia lớp mới' : 'Create Class Join Code'}
        description={
          activeClass
            ? `${activeClass.code} - ${activeClass.name}`
            : undefined
        }
      >
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            createJoinCodeMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input
            label={vi ? 'Số ngày hiệu lực (tùy chọn)' : 'Expires in days (optional)'}
            type="number"
            min={1}
            max={365}
            placeholder="14"
            value={joinExpiresInDays}
            onChange={(e) => setJoinExpiresInDays(e.target.value)}
          />
          <Input
            label={vi ? 'Giới hạn lượt sử dụng (để trống = không giới hạn)' : 'Max uses (leave blank for unlimited)'}
            type="number"
            min={1}
            placeholder={vi ? 'Không giới hạn' : 'Unlimited'}
            value={joinMaxUses}
            onChange={(e) => setJoinMaxUses(e.target.value)}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setCreateJoinOpen(false)}>
              {vi ? 'Hủy' : 'Cancel'}
            </Button>
            <Button type="submit" variant="primary" loading={createJoinCodeMutation.isPending}>
              {vi ? 'Tạo mã tham gia' : 'Generate Code'}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Revoke Join Code Confirm Dialog */}
      <ConfirmDialog
        open={Boolean(revokeTarget)}
        onOpenChange={(open) => !open && setRevokeTarget(null)}
        title={vi ? 'Thu hồi mã tham gia?' : 'Revoke join code?'}
        description={
          revokeTarget
            ? vi
              ? `Mã ${revokeTarget.code} sẽ không thể sử dụng để tham gia lớp nữa. Học viên đã tham gia trước đó không bị ảnh hưởng.`
              : `Code ${revokeTarget.code} will no longer be redeemable. Previously enrolled students are unaffected.`
            : ''
        }
        confirmLabel={vi ? 'Thu hồi' : 'Revoke'}
        cancelLabel={vi ? 'Hủy' : 'Cancel'}
        destructive
        loading={revokeJoinCodeMutation.isPending}
        onConfirm={() => {
          if (revokeTarget) revokeJoinCodeMutation.mutate(revokeTarget.id);
        }}
      />
    </div>
  );
}
