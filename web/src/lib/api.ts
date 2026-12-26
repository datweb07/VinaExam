import axios, { AxiosError, InternalAxiosRequestConfig } from 'axios';
import i18n, { buildLocalePath, getLocaleFromPathname } from '../i18n';
import type { AuthResponse } from './types';

const STORAGE_KEY = 'vinaexam_auth';

export function getStoredAuth(): AuthResponse | null {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    return raw ? (JSON.parse(raw) as AuthResponse) : null;
  } catch {
    return null;
  }
}

export function setStoredAuth(auth: AuthResponse | null): void {
  if (auth) {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(auth));
  } else {
    localStorage.removeItem(STORAGE_KEY);
  }
}

export const api = axios.create({
  baseURL: import.meta.env.VITE_API_BASE_URL || '/api/v1',
  headers: { 'Content-Type': 'application/json' },
});

export function resolveTenantSlugFromLocation(pathname = window.location.pathname, hostname = window.location.hostname): string {
  const pathMatch = pathname.match(/^\/t\/([a-z0-9-]+)(?:\/|$)/i);
  if (pathMatch?.[1]) {
    return pathMatch[1].toLowerCase();
  }

  const host = hostname.toLowerCase();
  const isLocalOrPaaS =
    host === 'localhost' ||
    /^\d{1,3}(\.\d{1,3}){3}$/.test(host) ||
    host.endsWith('.onrender.com') ||
    host.endsWith('.vercel.app');

  if (!isLocalOrPaaS) {
    const parts = host.split('.').filter(Boolean);
    if (parts.length >= 3 && parts[0] !== 'www' && parts[0] !== 'api') {
      return parts[0];
    }
  }

  return 'default';
}

api.interceptors.request.use((config: InternalAxiosRequestConfig) => {
  const auth = getStoredAuth();
  if (auth?.accessToken && !config.headers.Authorization) {
    config.headers.Authorization = `Bearer ${auth.accessToken}`;
  }
  if (!config.headers['X-Tenant-Slug']) {
    const slug = auth?.user?.tenantSlug || resolveTenantSlugFromLocation();
    if (slug && auth?.user?.role !== 'SuperAdmin') {
      config.headers['X-Tenant-Slug'] = slug;
    }
  }
  // On an admin screen a delegated teacher asks for the center's lists instead of their own classes. The API checks the grant.
  if (auth?.user?.role === 'Teacher' && config.method === 'get' && /^(\/t\/[^/]+)?\/(vi|en)\/admin(\/|$)/.test(window.location.pathname)) {
    config.params = { ...config.params, centerScope: true };
  }
  return config;
});

// Single-flight refresh lock so parallel 401s do not trigger refresh-token reuse detection.
let refreshPromise: Promise<AuthResponse | null> | null = null;

api.interceptors.response.use(
  (response) => response,
  async (error: AxiosError) => {
    const original = error.config as (InternalAxiosRequestConfig & { _retry?: boolean }) | undefined;
    if (error.response?.status !== 401 || !original || original._retry || original.url?.includes('/auth/')) {
      return Promise.reject(error);
    }

    const current = getStoredAuth();
    if (!current?.refreshToken) {
      return Promise.reject(error);
    }

    original._retry = true;
    try {
      refreshPromise ??= axios
        .post<AuthResponse>(`${api.defaults.baseURL}/auth/refresh`, {
          refreshToken: current.refreshToken,
        })
        .then((res) => {
          setStoredAuth(res.data);
          return res.data;
        })
        .catch(() => {
          setStoredAuth(null);
          return null;
        })
        .finally(() => {
          refreshPromise = null;
        });

      const refreshed = await refreshPromise;
      if (!refreshed) {
        const locale = getLocaleFromPathname(window.location.pathname);
        window.location.href = buildLocalePath(locale, '/login');
        return Promise.reject(error);
      }

      original.headers.Authorization = `Bearer ${refreshed.accessToken}`;
      return api(original);
    } catch {
      return Promise.reject(error);
    }
  }
);

interface ProblemDetailsPayload {
  detail?: string;
  title?: string;
  errorCode?: string;
  traceId?: string;
  retryAfterSeconds?: number;
  errors?: Record<string, string[]>;
}

/**
 * Extracts the server correlation identifier (<c>X-Request-Id</c> header or ProblemDetails <c>traceId</c>)
 * so users can quote it when reporting errors to support.
 */
export function extractRequestId(err: unknown): string | null {
  if (!axios.isAxiosError(err)) return null;
  const headerId = err.response?.headers?.['x-request-id'];
  if (typeof headerId === 'string' && headerId.trim().length > 0) {
    return headerId.trim();
  }
  const data = err.response?.data as ProblemDetailsPayload | undefined;
  if (typeof data?.traceId === 'string' && data.traceId.trim().length > 0) {
    return data.traceId.trim();
  }
  return null;
}

/**
 * TanStack Query retry policy: never retry 4xx client / auth / validation / conflict / rate-limit errors.
 * Only retry transient network or 5xx errors once.
 */
export function shouldRetryQuery(failureCount: number, error: unknown): boolean {
  if (failureCount >= 1) return false;
  if (axios.isAxiosError(error)) {
    const status = error.response?.status;
    if (status !== undefined && status >= 400 && status < 500) {
      return false;
    }
  }
  return true;
}

export function extractErrorMessage(err: unknown): string {
  const requestId = extractRequestId(err);
  const appendRef = (message: string) =>
    requestId ? `${message} (${i18n.t('common.requestRef', { defaultValue: 'Request ID' })}: ${requestId})` : message;

  if (axios.isAxiosError(err)) {
    const status = err.response?.status;
    const data = err.response?.data as ProblemDetailsPayload | undefined;

    if (status === 429) {
      const headerRetry = err.response?.headers?.['retry-after'];
      const parsedHeader = typeof headerRetry === 'string' ? Number.parseInt(headerRetry, 10) : Number.NaN;
      const seconds =
        Number.isFinite(parsedHeader) && parsedHeader > 0
          ? parsedHeader
          : data?.retryAfterSeconds && data.retryAfterSeconds > 0
            ? data.retryAfterSeconds
            : 15;
      return appendRef(
        i18n.t('common.rateLimited', {
          seconds,
          defaultValue: `Too many requests. Please wait ${seconds} seconds before trying again.`,
        })
      );
    }

    if (status === 412 || (status === 409 && data?.errorCode === 'CONCURRENCY_CONFLICT')) {
      return appendRef(
        i18n.t('common.concurrencyConflict', {
          defaultValue: 'This record was modified by another user. Please refresh the page before saving.',
        })
      );
    }

    if (status === 409) {
      return appendRef(
        data?.detail ||
          i18n.t('common.conflictError', {
            defaultValue: 'The request conflicts with the current data state.',
          })
      );
    }

    if (data?.detail) return appendRef(data.detail);
    if (data?.errors) {
      const first = Object.values(data.errors).flat()[0];
      if (first) return appendRef(first);
    }
    if (data?.title) return appendRef(data.title);
  }
  const fallback = err instanceof Error ? err.message : i18n.t('common.errorFallback');
  return appendRef(fallback);
}

/**
 * Extracts per-field validation messages from an ASP.NET Core ProblemDetails response,
 * normalizing keys to camelCase so they match React form field names.
 */
export function extractFieldErrors(err: unknown): Record<string, string> {
  if (!axios.isAxiosError(err)) return {};
  const data = err.response?.data as ProblemDetailsPayload | undefined;
  if (!data?.errors) return {};

  const mapped: Record<string, string> = {};
  for (const [key, messages] of Object.entries(data.errors)) {
    const first = messages?.[0];
    if (!first) continue;
    const camel = key.length > 0 ? key[0].toLowerCase() + key.slice(1) : key;
    mapped[camel] = first;
  }
  return mapped;
}
