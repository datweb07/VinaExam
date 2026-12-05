import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, Search, UserPlus, Users, XCircle } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Avatar,
  Badge,
  Breadcrumb,
  Button,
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
