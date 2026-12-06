import type { ReactNode } from 'react';
import { Navigate } from 'react-router-dom';
import { useLocale } from '../i18n/useLocale';
import { useAuth } from '../lib/auth';
import type { UserRole } from '../lib/types';

export function defaultRouteForRole(role: UserRole): string {
  switch (role) {
    case 'SuperAdmin':
      return '/platform/tenants';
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

  if (!user) {
    return <Navigate to={to('/login')} replace />;
  }

  if (!allowedRoles.includes(user.role)) {
    return <Navigate to={to(defaultRouteForRole(user.role))} replace />;
  }

  return <>{children}</>;
}
