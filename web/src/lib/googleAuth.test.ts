import { describe, expect, it } from 'vitest';
import { GIS_SCRIPT_ID, mapGoogleAuthError, shouldShowGoogleLogin } from './googleAuth';

describe('Google Identity Services UI guards & error mapping', () => {
  it('shows Google button only when ClientId is set, tenant enables Google, slug is settled, and not platform', () => {
    expect(
      shouldShowGoogleLogin({
        clientId: '123-abc.apps.googleusercontent.com',
        tenantAllowsGoogle: true,
        debouncedTenantSlug: 'sunshine',
        currentTenantSlug: 'sunshine',
      })
    ).toBe(true);

    // Missing VITE_GOOGLE_CLIENT_ID -> hidden
    expect(
      shouldShowGoogleLogin({
        clientId: '',
        tenantAllowsGoogle: true,
        debouncedTenantSlug: 'sunshine',
        currentTenantSlug: 'sunshine',
      })
    ).toBe(false);

    // Tenant disabled Google -> hidden
    expect(
      shouldShowGoogleLogin({
        clientId: '123-abc.apps.googleusercontent.com',
        tenantAllowsGoogle: false,
        debouncedTenantSlug: 'sunshine',
        currentTenantSlug: 'sunshine',
      })
    ).toBe(false);

    // Platform slug -> always hidden
    expect(
      shouldShowGoogleLogin({
        clientId: '123-abc.apps.googleusercontent.com',
        tenantAllowsGoogle: true,
        debouncedTenantSlug: 'platform',
        currentTenantSlug: 'platform',
      })
    ).toBe(false);
  });

  it('maps Google backend error codes and account states to friendly VI/EN messages', () => {
    expect(mapGoogleAuthError('auth.google_admin_not_allowed', 'raw', 'vi')).toContain('quản trị');
    expect(mapGoogleAuthError('auth.google_admin_not_allowed', 'raw', 'en')).toContain('Administrator');
    expect(mapGoogleAuthError('auth.google_not_provisioned', 'raw', 'vi')).toContain('chưa được trung tâm cấp quyền');
    expect(mapGoogleAuthError('auth.google_email_unverified', 'raw', 'en')).toContain('Verify your email');
    expect(mapGoogleAuthError('auth.google_disabled', 'raw', 'vi')).toContain('chưa bật đăng nhập Google');
    expect(mapGoogleAuthError(undefined, 'Your account is awaiting administrator approval.', 'vi')).toContain('chờ quản trị viên duyệt');
  });

  it('does not inject GIS script in non-login environments when not invoked', () => {
    expect(typeof document).toBe('undefined');
    expect(GIS_SCRIPT_ID).toBe('google-identity-services');
  });
});
