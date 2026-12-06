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
  errors?: Record<string, string[]>;
}

export function extractErrorMessage(err: unknown): string {
  if (axios.isAxiosError(err)) {
    const data = err.response?.data as ProblemDetailsPayload | undefined;
    if (data?.detail) return data.detail;
    if (data?.errors) {
      const first = Object.values(data.errors).flat()[0];
      if (first) return first;
    }
    if (data?.title) return data.title;
  }
  return err instanceof Error ? err.message : i18n.t('common.errorFallback');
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
