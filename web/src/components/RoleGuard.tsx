import { ShieldAlert } from 'lucide-react';
import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, Navigate, useLocation } from 'react-router-dom';
import { useLocale } from '../i18n/useLocale';
import { useAuth } from '../lib/auth';
import { permissionsForPath, useStaffAccess } from '../lib/staffAccess';
import type { UserRole } from '../lib/types';
import { Card, CardSkeleton, EmptyState, ErrorState } from './ui';

export function defaultRouteForRole(role: UserRole): string {
  switch (role) {
    case 'SuperAdmin':
      return '/platform';
    case 'Admin':
      return '/admin';
    case 'Teacher':
      return '/teacher';
    case 'Student':
      return '/student';
    case 'Parent':
      return '/parent';
  }
}

export function RoleGuard({
  allowedRoles,
  children,
}: {
  allowedRoles: UserRole[];
  children: ReactNode;
}) {
  const { user } = useAuth();
  const { to } = useLocale();
  const { pathname } = useLocation();

  if (!user) {
    return <Navigate to={to('/login')} replace />;
  }

  if (user.role === 'Teacher' && allowedRoles.includes('Admin') && !allowedRoles.includes('Teacher') && permissionsForPath(pathname)) {
    return <StaffGate path={pathname}>{children}</StaffGate>;
  }

  if (!allowedRoles.includes(user.role)) {
    return <Navigate to={to(defaultRouteForRole(user.role))} replace />;
  }

  return <>{children}</>;
}

/** Opens an admin screen for a teacher who was granted the matching permission. The API checks the same grant again. */
function StaffGate({ path, children }: { path: string; children: ReactNode }) {
  const { t } = useTranslation();
  const { to } = useLocale();
  const access = useStaffAccess();

  if (access.isLoading) return <CardSkeleton rows={4} />;
  if (access.isError) {
    return <ErrorState title={t('common.somethingWentWrong')} onRetry={() => void access.refetch()} retryLabel={t('common.retry')} />;
  }
  if (!access.canOpen(path)) return <Navigate to={to('/teacher')} replace />;
  if (access.needsTwoFactor(path)) {
    return (
      <Card>
        <EmptyState
          icon={<ShieldAlert className="h-5 w-5" />}
          title={t('center.staff.twoFactorTitle')}
          description={t('center.staff.twoFactorBody')}
          action={
            <Link to={to('/profile')} className="text-ds-sm font-medium text-accent underline">
              {t('center.staff.twoFactorAction')}
            </Link>
          }
        />
      </Card>
    );
  }
  return <>{children}</>;
}
