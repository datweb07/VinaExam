import { createContext, useContext, useState, type ReactNode } from 'react';
import { api, getStoredAuth, setStoredAuth } from './api';
import { clearAllStudentOfflineCaches } from './studentOfflineCache';
import type { AuthResponse, AuthUser } from './types';

interface AuthContextValue {
  user: AuthUser | null;
  login: (email: string, password: string, tenantSlug?: string) => Promise<AuthUser>;
  loginWithGoogle: (idToken: string, tenantSlug: string, desiredRole?: string, acceptedTerms?: boolean) => Promise<AuthUser>;
  logout: () => Promise<void>;
  updateUser: (next: AuthUser) => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<AuthUser | null>(() => getStoredAuth()?.user ?? null);

  async function login(email: string, password: string, tenantSlug?: string): Promise<AuthUser> {
    const slug = tenantSlug?.trim().toLowerCase() || undefined;
    const { data } = await api.post<AuthResponse>(
      '/auth/login',
      { email, password, tenantSlug: slug },
      slug ? { headers: { 'X-Tenant-Slug': slug } } : undefined
    );
    setStoredAuth(data);
    setUser(data.user);
    return data.user;
  }

  async function loginWithGoogle(idToken: string, tenantSlug: string, desiredRole?: string, acceptedTerms?: boolean): Promise<AuthUser> {
    const slug = tenantSlug.trim().toLowerCase();
    const { data } = await api.post<AuthResponse>('/auth/google',
      { idToken, tenantSlug: slug, desiredRole, acceptedTerms },
      { headers: { 'X-Tenant-Slug': slug } });
    setStoredAuth(data);
    setUser(data.user);
    return data.user;
  }

  async function logout(): Promise<void> {
    const stored = getStoredAuth();
    if (stored?.refreshToken) {
      await api.post('/auth/logout', { refreshToken: stored.refreshToken }).catch(() => {});
    }
    setStoredAuth(null);
    clearAllStudentOfflineCaches();
    setUser(null);
  }

  function updateUser(next: AuthUser): void {
    setUser(next);
    const stored = getStoredAuth();
    if (stored) {
      setStoredAuth({ ...stored, user: next });
    }
  }

  return (
    <AuthContext.Provider value={{ user, login, loginWithGoogle, logout, updateUser }}>
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}
