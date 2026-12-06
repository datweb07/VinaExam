import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, CheckCircle2, Copy, KeyRound, Mail, Search, Upload, UserPlus, Users, XCircle } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Avatar,
  Badge,
  Breadcrumb,
  Button,
  Card,
  Chip,
  DataTable,
  Dialog,
  ErrorState,
  Input,
  Pagination,
  Select,
  useToast,
  type ColumnDef,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage, extractFieldErrors } from '../lib/api';
import type { PagedResult, UserDto, UserRole } from '../lib/types';

export function AdminUsersPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [search, setSearch] = useState('');
  const [roleFilter, setRoleFilter] = useState('');
  const [page, setPage] = useState(1);

  const [createOpen, setCreateOpen] = useState(false);
  const [fullName, setFullName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [role, setRole] = useState<UserRole>('Student');
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [importErrors, setImportErrors] = useState<Array<{ rowNumber: number; message: string }>>([]);
  const [csvSendInvites, setCsvSendInvites] = useState(false);

  const [inviteOpen, setInviteOpen] = useState(false);
  const [inviteEmail, setInviteEmail] = useState('');
  const [inviteName, setInviteName] = useState('');
  const [inviteRole, setInviteRole] = useState<UserRole>('Student');
  const [lastInviteLink, setLastInviteLink] = useState<string | null>(null);

  const inviteMutation = useMutation({
    mutationFn: async () =>
      (await api.post<{ inviteLink?: string | null }>('/onboarding/invitations', {
        email: inviteEmail.trim(),
        fullName: inviteName.trim() || null,
        role: inviteRole,
        publicBaseUrl: window.location.origin,
      })).data,
    onSuccess: (res) => {
      setInviteOpen(false);
      setInviteEmail('');
      setInviteName('');
      if (res.inviteLink) setLastInviteLink(res.inviteLink);
      toast({ tone: 'success', title: locale === 'en' ? 'Invitation sent via email.' : 'Đã gửi thư mời qua email.' });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const parentCodeMutation = useMutation({
    mutationFn: async (studentId: string) =>
      (await api.post<{ code: string; studentName: string }>(`/onboarding/students/${studentId}/parent-link-code`)).data,
    onSuccess: (res) => {
      navigator.clipboard.writeText(res.code).catch(() => {});
      toast({
        tone: 'success',
        title: `Mã liên kết PH (${res.studentName}): ${res.code}`,
        description: locale === 'en' ? 'Copied to clipboard (valid 7 days).' : 'Đã sao chép vào clipboard (hiệu lực 7 ngày).',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  async function handleImportCsv(file: File | undefined) {
    if (!file) return;
    setImportErrors([]);
    const form = new FormData();
    form.append('file', file);
    try {
      const { data } = await api.post<{
        importedCount: number;
        invitedCount?: number;
        failedCount: number;
        errors: Array<{ rowNumber: number; message: string }>;
      }>(`/users/import?sendInvitations=${csvSendInvites}`, form, { headers: { 'Content-Type': 'multipart/form-data' } });
      if (data.failedCount > 0) {
        setImportErrors(data.errors);
      } else {
        const count = data.invitedCount || data.importedCount;
        toast({
          tone: 'success',
          title: csvSendInvites
            ? (locale === 'en' ? `Queued ${count} invitation emails.` : `Đã gửi ${count} thư mời hàng loạt.`)
            : t('users.importCsvSuccess', { count }),
        });
        void queryClient.invalidateQueries({ queryKey: ['admin-users'] });
      }
    } catch (err) {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    }
  }

  const usersQuery = useQuery({
    queryKey: ['admin-users', page, roleFilter, search],
    queryFn: async () => {
      const params = new URLSearchParams({ page: String(page), pageSize: '15' });
      if (roleFilter) params.set('role', roleFilter);
      if (search.trim()) params.set('search', search.trim());
      return (await api.get<PagedResult<UserDto>>(`/users?${params}`)).data;
    },
  });

  const createMutation = useMutation({
    mutationFn: async () => {
      await api.post('/users', {
        email: email.trim(),
        fullName: fullName.trim(),
        password,
        role,
      });
    },
    onSuccess: () => {
      setCreateOpen(false);
      setFullName('');
      setEmail('');
      setPassword('');
      setRole('Student');
      setFieldErrors({});
      setFormError(null);
      toast({ tone: 'success', title: t('users.userCreated') });
      void queryClient.invalidateQueries({ queryKey: ['admin-users'] });
    },
    onError: (err) => {
      setFieldErrors(extractFieldErrors(err));
      setFormError(extractErrorMessage(err));
    },
  });

  function handleCreate(e: FormEvent) {
    e.preventDefault();
    setFieldErrors({});
    setFormError(null);
    createMutation.mutate();
  }

  const columns: ColumnDef<UserDto>[] = [
    {
      key: 'fullName',
      header: t('users.fullName'),
      sortValue: (u) => u.fullName,
      cell: (u) => (
        <div className="flex items-center gap-2.5">
          <Avatar name={u.fullName} size="sm" />
          <div className="min-w-0">
            <div className="font-medium text-fg truncate">{u.fullName}</div>
            <div className="text-ds-xs text-fg-secondary truncate">{u.email}</div>
          </div>
        </div>
      ),
    },
    {
      key: 'role',
      header: t('users.role'),
      sortValue: (u) => u.role,
      cell: (u) => <Badge tone="info">{t(`roles.${u.role}`)}</Badge>,
    },
    {
      key: 'status',
      header: t('users.status'),
      cell: (u) => (
        <Badge
          tone={u.isActive ? 'success' : 'danger'}
          icon={u.isActive ? <CheckCircle2 className="h-3 w-3" /> : <XCircle className="h-3 w-3" />}
        >
          {u.isActive ? t('users.active') : t('users.inactive')}
        </Badge>
      ),
    },
    {
      key: 'lastLogin',
      header: t('users.lastLogin'),
      cell: (u) => (
        <span className="text-ds-xs text-fg-secondary tabular-nums">
          {u.lastLoginAt ? new Date(u.lastLoginAt).toLocaleString(intlLocale) : t('users.never')}
        </span>
      ),
    },
    {
      key: 'createdAt',
      header: t('users.createdAt'),
      align: 'right',
      sortValue: (u) => u.createdAt,
      cell: (u) => (
        <span className="text-ds-xs text-fg-secondary tabular-nums">
          {new Date(u.createdAt).toLocaleDateString(intlLocale)}
        </span>
      ),
    },
    {
      key: 'actions',
      header: '',
      cell: (u) =>
        u.role === 'Student' ? (
          <Button
            size="sm"
            variant="text"
            leftIcon={<KeyRound className="h-3.5 w-3.5" />}
            onClick={() => parentCodeMutation.mutate(u.id)}
          >
            {locale === 'en' ? 'Parent Code' : 'Mã PH'}
          </Button>
        ) : null,
    },
  ];

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('users.title') }]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('users.title')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('users.subtitle')}</p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <label className="inline-flex items-center gap-1.5 text-ds-xs text-fg-secondary cursor-pointer select-none">
            <input
              type="checkbox"
              checked={csvSendInvites}
              onChange={(e) => setCsvSendInvites(e.target.checked)}
              className="rounded border-border"
            />
            <span>{locale === 'en' ? 'CSV Invite mode' : 'CSV gửi thư mời'}</span>
          </label>
          <label className="inline-flex h-8 cursor-pointer items-center gap-1.5 rounded-pill border border-border bg-bg px-3.5 text-ds-xs font-medium text-fg hover:bg-surface-hover transition-colors">
            <Upload className="h-3.5 w-3.5" aria-hidden="true" />
            <span>{t('users.importCsv')}</span>
            <input
              type="file"
              accept=".csv"
              className="hidden"
              onChange={(e) => {
                void handleImportCsv(e.target.files?.[0]);
                e.target.value = '';
              }}
            />
          </label>
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<Mail className="h-4 w-4" />}
            onClick={() => setInviteOpen(true)}
          >
            {locale === 'en' ? 'Invite by Email' : 'Gửi thư mời'}
          </Button>
          <Button
            variant="primary"
            size="sm"
            leftIcon={<UserPlus className="h-4 w-4" />}
            onClick={() => {
              setFieldErrors({});
              setFormError(null);
              setCreateOpen(true);
            }}
          >
            {t('users.createUser')}
          </Button>
        </div>
      </div>

      {lastInviteLink && (
        <Card className="border-success/40 bg-success-bg/30 flex flex-wrap items-center justify-between gap-3">
          <div className="min-w-0">
            <p className="text-ds-xs font-semibold text-fg">
              {locale === 'en' ? 'Invitation link (also sent via email):' : 'Link thư mời (đã gửi qua Outbox email):'}
            </p>
            <p className="text-ds-xs text-fg-secondary font-mono break-all">{lastInviteLink}</p>
          </div>
          <Button
            size="sm"
            variant="secondary"
            leftIcon={<Copy className="h-3.5 w-3.5" />}
            onClick={() => {
              navigator.clipboard.writeText(lastInviteLink);
              toast({ tone: 'success', title: locale === 'en' ? 'Copied.' : 'Đã sao chép.' });
            }}
          >
            {locale === 'en' ? 'Copy' : 'Sao chép'}
          </Button>
        </Card>
      )}

      {importErrors.length > 0 && (
        <Card className="border-danger/40 bg-danger-bg/40 space-y-2">
          <div className="flex items-center justify-between gap-2">
            <div className="flex items-center gap-2 text-ds-sm font-semibold text-danger">
              <AlertCircle className="h-4 w-4" aria-hidden="true" />
              {t('users.importCsvErrors', { count: importErrors.length })}
            </div>
            <Button variant="text" size="sm" onClick={() => setImportErrors([])}>
              {t('common.close')}
            </Button>
          </div>
          <ul className="max-h-40 overflow-y-auto space-y-1 text-ds-xs text-fg">
            {importErrors.map((err, idx) => (
              <li key={`${err.rowNumber}-${idx}`}>
                <strong className="text-danger">{t('questions.rowNumber', { row: err.rowNumber })}:</strong>{' '}
                {err.message}
              </li>
            ))}
          </ul>
        </Card>
      )}

      {/* Filters */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
        <div className="w-full sm:max-w-xs">
          <Input
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPage(1);
            }}
            placeholder={t('users.searchPlaceholder')}
            leftIcon={<Search className="h-4 w-4" />}
          />
        </div>
        <div className="flex flex-wrap gap-1.5">
          {(['', 'Admin', 'Teacher', 'Student', 'Parent'] as const).map((r) => (
            <Chip
              key={r || 'all'}
              label={r ? t(`roles.${r}`) : t('common.all')}
              selected={roleFilter === r}
              onClick={() => {
                setRoleFilter(r);
                setPage(1);
              }}
            />
          ))}
        </div>
      </div>

      {usersQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(usersQuery.error)}
          onRetry={() => void usersQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : (
        <>
          <DataTable
            data={usersQuery.data?.items ?? []}
            columns={columns}
            getRowId={(u) => u.id}
            loading={usersQuery.isLoading}
            pageSize={15}
            emptyTitle={t('users.noUsers')}
          />

          {usersQuery.data && usersQuery.data.totalPages > 1 && (
            <Pagination
              page={page}
              totalPages={usersQuery.data.totalPages}
              onPageChange={setPage}
              previousLabel={t('common.previous')}
              nextLabel={t('common.next')}
              pageLabel={t('common.page')}
              ofLabel={t('common.of')}
            />
          )}
        </>
      )}

      {/* Create User Dialog */}
      <Dialog
        open={inviteOpen}
        onOpenChange={setInviteOpen}
        title={locale === 'en' ? 'Invite User by Email' : 'Gửi thư mời qua Email'}
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            inviteMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input
            label={t('auth.email')}
            type="email"
            required
            value={inviteEmail}
            onChange={(e) => setInviteEmail(e.target.value)}
            placeholder="student@domain.vn"
          />
          <Input
            label={t('users.fullName')}
            value={inviteName}
            onChange={(e) => setInviteName(e.target.value)}
            placeholder="Nguyễn Văn B"
          />
          <Select
            label={t('users.role')}
            value={inviteRole}
            onValueChange={(v) => setInviteRole(v as UserRole)}
            options={[
              { value: 'Student', label: 'Student' },
              { value: 'Teacher', label: 'Teacher' },
              { value: 'Parent', label: 'Parent' },
              { value: 'Admin', label: 'Admin' },
            ]}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={() => setInviteOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={inviteMutation.isPending}>
              {locale === 'en' ? 'Send Invitation' : 'Gửi thư mời'}
            </Button>
          </div>
        </form>
      </Dialog>

      <Dialog open={createOpen} onOpenChange={setCreateOpen} title={t('users.createUser')} size="sm">
        <form onSubmit={handleCreate} className="space-y-4">
          <Input
            label={t('users.fullName')}
            required
            value={fullName}
            error={fieldErrors.fullName}
            onChange={(e) => setFullName(e.target.value)}
          />
          <Input
            label={t('users.email')}
            type="email"
            required
            value={email}
            error={fieldErrors.email}
            onChange={(e) => setEmail(e.target.value)}
          />
          <Input
            label={t('users.password')}
            type="password"
            required
            hint={t('profile.passwordHint')}
            value={password}
            error={fieldErrors.password}
            onChange={(e) => setPassword(e.target.value)}
          />
          <Select
            label={t('users.role')}
            value={role}
            onValueChange={(v) => setRole(v as UserRole)}
            options={[
              { value: 'Student', label: t('roles.Student') },
              { value: 'Teacher', label: t('roles.Teacher') },
              { value: 'Parent', label: t('roles.Parent') },
              { value: 'Admin', label: t('roles.Admin') },
            ]}
          />
          {formError && (
            <div role="alert" className="rounded-control bg-danger-bg px-3.5 py-2.5 text-ds-sm text-danger">
              {formError}
            </div>
          )}
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setCreateOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createMutation.isPending} leftIcon={<Users className="h-4 w-4" />}>
              {t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
