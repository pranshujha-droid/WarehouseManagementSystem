import React, { createContext, useContext, useState } from 'react';
import { apiFetch } from '../api/client';
import type { AuthResponse, UserProfile } from '../types/wms';

interface AuthContextValue {
  user: UserProfile | null;
  login: (username: string, password: string) => Promise<void>;
  logout: () => void;
  hasRole: (...roles: UserProfile['role'][]) => boolean;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [user, setUser] = useState<UserProfile | null>(() => {
    const raw = localStorage.getItem('pharma_user');
    return raw ? (JSON.parse(raw) as UserProfile) : null;
  });

  const login = async (username: string, password: string) => {
    const res = await apiFetch<AuthResponse>('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ username, password })
    });
    localStorage.setItem('pharma_access_token', res.accessToken);
    localStorage.setItem('pharma_refresh_token', res.refreshToken);
    localStorage.setItem('pharma_user', JSON.stringify(res.user));
    setUser(res.user);
  };

  const logout = () => {
    localStorage.removeItem('pharma_access_token');
    localStorage.removeItem('pharma_refresh_token');
    localStorage.removeItem('pharma_user');
    setUser(null);
  };

  const hasRole = (...roles: UserProfile['role'][]) =>
    user !== null && roles.includes(user.role);

  return (
    <AuthContext.Provider value={{ user, login, logout, hasRole }}>
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}
