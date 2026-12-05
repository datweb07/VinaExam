import { createContext, useContext, useState, type ReactNode } from 'react';
import { api, getStoredAuth, setStoredAuth } from './api';
import type { AuthResponse, AuthUser } from './types';

interface AuthContextValue {
  user: AuthUser | null;
  login: (email: string, password: string) => Promise<AuthUser>;
  logout: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<AuthUser | null>(() => getStoredAuth()?.user ?? null);

  async function login(email: string, password: string): Promise<AuthUser> {
    const { data } = await api.post<AuthResponse>('/auth/login', { email, password });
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
    setUser(null);
  }

  return <AuthContext.Provider value={{ user, login, logout }}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}
