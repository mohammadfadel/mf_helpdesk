import { createContext, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { api, ApiError } from '../api/client'
import type { Me } from '../api/types'
import { applyLanguage } from '../i18n'

interface AuthValue {
  user: Me | null
  loading: boolean
  login: (email: string, password: string) => Promise<void>
  logout: () => Promise<void>
  refresh: () => Promise<void>
  has: (permission: string) => boolean
  isCompany: boolean
}

const AuthContext = createContext<AuthValue | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<Me | null>(null)
  const [loading, setLoading] = useState(true)

  async function refresh() {
    try {
      const me = await api<Me>('/api/auth/me')
      setUser(me)
      applyLanguage(me.preferredLanguage)
    } catch (error) {
      if (!(error instanceof ApiError) || error.status === 401)
        setUser(null)
    }
  }

  useEffect(() => {
    void refresh().finally(() => setLoading(false))
  }, [])

  const value = useMemo<AuthValue>(() => ({
    user,
    loading,
    isCompany: user?.role === 'SupportAgent' || user?.role === 'SupportManager' || user?.role === 'SystemAdmin',
    has: (permission) => Boolean(user?.permissions.includes(permission)),
    login: async (email, password) => {
      const me = await api<Me>('/api/auth/login', { method: 'POST', body: JSON.stringify({ email, password }) })
      setUser(me)
      applyLanguage(me.preferredLanguage)
    },
    logout: async () => {
      await api('/api/auth/logout', { method: 'POST' })
      setUser(null)
    },
    refresh,
  }), [user, loading])

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth() {
  const value = useContext(AuthContext)
  if (!value)
    throw new Error('AuthProvider is missing')
  return value
}
