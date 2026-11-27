import React, { createContext, useCallback, useContext, useEffect, useState } from 'react';
import { api, hasSessionHint, refreshSession } from '../api/client';
import type { UserProfile } from '../types';

interface AuthContextValue {
  user: UserProfile | null;
  loading: boolean;
  login: (email: string, password: string) => Promise<void>;
  register: (payload: {
    email: string;
    password: string;
    fullName: string;
    workspaceName?: string;
    inviteToken?: string;
  }) => Promise<void>;
  logout: () => Promise<void>;
  switchWorkspace: (workspaceId: string) => Promise<void>;
  refreshProfile: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export const AuthProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const [user, setUser] = useState<UserProfile | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let mounted = true;
    (async () => {
      if (!hasSessionHint()) {
        if (mounted) setLoading(false);
        return;
      }
      const auth = await refreshSession();
      if (mounted) {
        setUser(auth?.user ?? null);
        setLoading(false);
      }
    })();
    return () => {
      mounted = false;
    };
  }, []);

  const login = useCallback(async (email: string, password: string) => {
    const auth = await api.auth.login(email, password);
    setUser(auth.user);
  }, []);

  const register = useCallback(
    async (payload: {
      email: string;
      password: string;
      fullName: string;
      workspaceName?: string;
      inviteToken?: string;
    }) => {
      const auth = await api.auth.register(payload);
      setUser(auth.user);
    },
    []
  );

  const logout = useCallback(async () => {
    await api.auth.logout();
    setUser(null);
  }, []);

  const switchWorkspace = useCallback(async (workspaceId: string) => {
    const auth = await api.auth.switchWorkspace(workspaceId);
    setUser(auth.user);
  }, []);

  const refreshProfile = useCallback(async () => {
    const profile = await api.auth.me();
    setUser(profile);
  }, []);

  return (
    <AuthContext.Provider value={{ user, loading, login, register, logout, switchWorkspace, refreshProfile }}>
      {children}
    </AuthContext.Provider>
  );
};

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) {
    throw new Error('useAuth must be used inside AuthProvider');
  }
  return ctx;
}
