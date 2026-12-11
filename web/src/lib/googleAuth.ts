/**
 * Pure Google Identity Services (GIS) UI helpers: visibility gating, error code localization,
 * and lazy script loading (only injected on Login/Profile when Google login is active).
 */

export const GIS_SCRIPT_ID = 'google-identity-services';
export const GIS_SCRIPT_SRC = 'https://accounts.google.com/gsi/client';

export function shouldShowGoogleLogin(params: {
  clientId: string | undefined;
  tenantAllowsGoogle: boolean | undefined;
  debouncedTenantSlug: string;
  currentTenantSlug: string;
}): boolean {
  const { clientId, tenantAllowsGoogle, debouncedTenantSlug, currentTenantSlug } = params;
  const normalizedCurrent = currentTenantSlug.trim().toLowerCase();
  return Boolean(
    clientId?.trim() &&
      tenantAllowsGoogle &&
      debouncedTenantSlug.length >= 2 &&
      debouncedTenantSlug === normalizedCurrent &&
      debouncedTenantSlug !== 'platform'
  );
}

export function mapGoogleAuthError(
  errorCode: string | undefined,
  fallbackDetail: string,
  locale: 'vi' | 'en'
): string {
  const isEn = locale === 'en';
  const messages: Record<string, string> = {
    'auth.google_admin_not_allowed': isEn
      ? 'Administrator accounts must sign in with email and password.'
      : 'Tài khoản quản trị vui lòng đăng nhập bằng email và mật khẩu',
    'auth.google_not_provisioned': isEn
      ? 'Your center has not authorized this account. Please contact an administrator.'
      : 'Tài khoản chưa được trung tâm cấp quyền, vui lòng liên hệ quản trị viên',
    'auth.google_email_unverified': isEn
      ? 'Verify your email with Google and try again.'
      : 'Vui lòng xác minh email Google rồi thử lại.',
    'auth.google_disabled': isEn
      ? 'Google sign-in is not enabled for this center.'
      : 'Trung tâm chưa bật đăng nhập Google.',
    'auth.google_invalid_token': isEn
      ? 'Google sign-in session expired or is invalid. Please try again.'
      : 'Phiên đăng nhập Google không hợp lệ hoặc đã hết hạn. Vui lòng thử lại.',
    'auth.google_already_linked': isEn
      ? 'This Google account is already linked to another user.'
      : 'Tài khoản Google này đã được liên kết với người dùng khác.',
    'auth.password_not_set': isEn
      ? 'Set a password through Forgot Password before unlinking Google.'
      : 'Hãy đặt mật khẩu qua chức năng Quên mật khẩu trước khi hủy liên kết Google.',
    TWO_FACTOR_REQUIRED: isEn
      ? 'This account requires email and password with its two-factor code.'
      : 'Tài khoản này cần đăng nhập bằng email, mật khẩu và mã xác thực hai lớp.',
  };

  if (errorCode && messages[errorCode]) {
    return messages[errorCode];
  }

  const normalizedDetail = fallbackDetail.toLowerCase();
  if (normalizedDetail.includes('awaiting administrator approval')) {
    return isEn ? 'Your account is awaiting administrator approval.' : 'Tài khoản đang chờ quản trị viên duyệt.';
  }
  if (normalizedDetail.includes('verify your email address')) {
    return isEn ? 'Verify your email address before signing in.' : 'Vui lòng xác minh email trước khi đăng nhập.';
  }
  if (normalizedDetail.includes('declined')) {
    return isEn ? 'Your registration request was declined.' : 'Yêu cầu đăng ký của bạn đã bị từ chối.';
  }
  if (normalizedDetail.includes('suspended or deactivated')) {
    return isEn ? 'This account is suspended or deactivated.' : 'Tài khoản đã bị tạm ngưng hoặc vô hiệu hóa.';
  }

  return fallbackDetail;
}
