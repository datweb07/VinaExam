import { useQuery } from '@tanstack/react-query';
import { useCallback } from 'react';
import { api } from './api';
import { useAuth } from './auth';

export interface MyStaffPermissions {
  twoFactorEnabled: boolean;
  permissions: Array<{ permission: string; branchIds: string[] | null; requiresTwoFactor: boolean }>;
}

/** Admin screens a permission opens for delegated staff. Any one of the listed permissions is enough. */
export const STAFF_PATHS: Record<string, string[]> = {
  '/admin/users': ['users.read', 'users.manage'],
  '/admin/leads': ['leads.manage'],
  '/admin/classes': ['academic.classes.manage'],
  '/admin/enrollment-requests': ['academic.classes.manage'],
  '/admin/schedule': ['academic.schedule.manage'],
  '/admin/catalog': ['academic.catalog.manage'],
  '/admin/invoices': ['finance.invoices.read'],
  '/admin/ledger': ['finance.ledger.read'],
  '/admin/cash-book': ['finance.ledger.read'],
  '/admin/payroll': ['finance.payroll.manage'],
  '/admin/announcements': ['announcements.send'],
  '/admin/reports': ['reports.read'],
  '/admin/quality': ['reports.read'],
};

/** Removes the locale (and tenant) prefix, so /vi/admin/users becomes /admin/users. */
export function barePath(path: string): string {
  return path.replace(/^(\/t\/[^/]+)?\/(vi|en)(?=\/|$)/, '') || '/';
}

export function permissionsForPath(path: string): string[] | null {
  return STAFF_PATHS[barePath(path)] ?? null;
}

export function useStaffAccess() {
  const { user } = useAuth();
  const isTeacher = user?.role === 'Teacher';
  const query = useQuery({
    queryKey: ['my-staff-permissions', user?.id],
    queryFn: async () => (await api.get<MyStaffPermissions>('/staff-permissions/mine')).data,
    enabled: isTeacher,
    staleTime: 60_000,
  });
  const mine = query.data;

  const has = useCallback(
    (permission: string) => user?.role === 'Admin' || Boolean(mine?.permissions.some((p) => p.permission === permission)),
    [mine, user?.role]
  );
  const canOpen = useCallback(
    (path: string) => user?.role === 'Admin' || (permissionsForPath(path)?.some(has) ?? false),
    [has, user?.role]
  );
  /** True when the screen is granted but stays closed until the person turns on two-step sign-in. */
  const needsTwoFactor = useCallback(
    (path: string) =>
      Boolean(mine && !mine.twoFactorEnabled) &&
      Boolean(mine?.permissions.some((p) => p.requiresTwoFactor && permissionsForPath(path)?.includes(p.permission))),
    [mine]
  );

  return { isLoading: isTeacher && query.isLoading, isError: query.isError, refetch: query.refetch, has, canOpen, needsTwoFactor };
}
