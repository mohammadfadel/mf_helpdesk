import { useEffect, useState } from 'react'
import { Link, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { useTranslation } from 'react-i18next'
import {
  BarChart3, Bell, BookOpen, Building2, Inbox, LayoutDashboard, LifeBuoy,
  LogOut, PanelLeftClose, PanelLeftOpen, Plus, ScrollText, Search, Settings, Ticket, Timer, UserRound, Users,
} from 'lucide-react'
import { api } from '../api/client'
import type { AppNotification } from '../api/types'
import { useAuth } from '../auth/AuthContext'
import { applyLanguage } from '../i18n'

function navActive(to: string, pathname: string, search: string) {
  const url = new URL(to, 'http://localhost')
  if (pathname !== url.pathname)
    return false
  const wanted = new URLSearchParams(url.search)
  const current = new URLSearchParams(search)
  if ([...wanted.keys()].length === 0)
    return [...current.keys()].length === 0
  for (const [key, value] of wanted) {
    if (current.get(key) !== value)
      return false
  }
  return true
}

interface NavItem {
  to: string
  label: string
  icon: typeof LayoutDashboard
  show: boolean
  end?: boolean
}

export function AppShell() {
  const { t, i18n } = useTranslation()
  const { user, has, isCompany, logout } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [navOpen, setNavOpen] = useState(() => window.matchMedia('(min-width: 1024px)').matches)
  const [query, setQuery] = useState('')
  const [unread, setUnread] = useState(0)

  useEffect(() => {
    let active = true
    async function load() {
      try {
        const data = await api<{ items: AppNotification[]; unread: number }>('/api/notifications')
        if (active)
          setUnread(data.unread)
      } catch {
        if (active)
          setUnread(0)
      }
    }
    void load()
    const timer = window.setInterval(() => void load(), 60000)
    return () => {
      active = false
      window.clearInterval(timer)
    }
  }, [])

  if (!user)
    return null

  const account = user
  const items: NavItem[] = isCompany
    ? [
        { to: '/app', label: t('nav.dashboard'), icon: LayoutDashboard, show: true, end: true },
        { to: '/app/tickets?scope=queue', label: t('nav.queue'), icon: Inbox, show: true },
        { to: '/app/tickets?scope=assigned', label: t('nav.assigned'), icon: Ticket, show: true },
        { to: '/app/tickets', label: t('nav.allTickets'), icon: LifeBuoy, show: true },
        { to: '/app/organizations', label: t('nav.organizations'), icon: Building2, show: has('orgs.view') || has('orgs.manage') },
        { to: '/app/team', label: t('nav.team'), icon: Users, show: has('team.view') || has('team.manage') },
        { to: '/app/sla', label: t('nav.sla'), icon: Timer, show: has('sla.view') || has('sla.manage') },
        { to: '/app/reports', label: t('nav.reports'), icon: BarChart3, show: has('reports.all') },
        { to: '/app/knowledge', label: t('nav.knowledge'), icon: BookOpen, show: has('kb.view') || has('kb.manage') },
        { to: '/app/audit', label: t('nav.audit'), icon: ScrollText, show: has('audit.view') },
        { to: '/app/admin', label: t('nav.admin'), icon: Settings, show: has('settings.manage') },
      ]
    : [
        { to: '/app', label: t('nav.dashboard'), icon: LayoutDashboard, show: true, end: true },
        { to: '/app/tickets/new', label: t('nav.create'), icon: Plus, show: has('tickets.create') },
        { to: '/app/tickets?scope=mine', label: t('nav.myTickets'), icon: Ticket, show: true },
        { to: '/app/tickets', label: t('nav.orgTickets'), icon: Building2, show: true },
        { to: '/app/notifications', label: t('nav.notifications'), icon: Bell, show: true },
        { to: '/app/knowledge', label: t('nav.knowledge'), icon: BookOpen, show: has('kb.view') },
        { to: '/app/reports', label: t('nav.reports'), icon: BarChart3, show: has('reports.org') },
        { to: '/app/organization', label: t('nav.organizations'), icon: Users, show: has('users.manage.org') },
      ]

  async function switchLanguage() {
    const next = i18n.language === 'ar' ? 'en' : 'ar'
    applyLanguage(next)
    await api('/api/auth/me', { method: 'PUT', body: JSON.stringify({ fullName: account.fullName, phone: account.phone, preferredLanguage: next }) })
  }

  return (
    <div className="min-h-screen bg-[#f3f6fb] text-slate-900">
      {navOpen ? <button className="fixed inset-0 z-30 bg-slate-950/40 lg:hidden" aria-label={t('nav.hideMenu')} onClick={() => setNavOpen(false)} /> : null}
      <aside className={`fixed inset-y-0 start-0 z-40 flex w-72 flex-col bg-[#0e1c2f] text-slate-200 transition-transform duration-200 ${navOpen ? 'translate-x-0' : '-translate-x-full rtl:translate-x-full'}`}>
        <div className="px-5 py-5">
          <img src="/logo.png" alt="Bee Informatic Technology" className="h-12 w-auto max-w-full rounded-lg bg-white px-2 py-1" />
          <p className="mt-3 text-sm font-semibold text-white">{user.portalName || t('app.name')}</p>
          <p className="text-xs text-slate-400">{isCompany ? t('auth.company') : user.organizationName}</p>
        </div>
        <nav className="flex-1 space-y-1 overflow-auto px-3 pb-4">
          {items.filter((item) => item.show).map((item) => (
            <Link
              key={item.to}
              to={item.to}
              aria-current={navActive(item.to, location.pathname, location.search) ? 'page' : undefined}
              onClick={() => { if (window.matchMedia('(max-width: 1023px)').matches) setNavOpen(false) }}
              className={`flex items-center gap-3 rounded-xl px-3 py-2.5 text-sm ${navActive(item.to, location.pathname, location.search) ? 'bg-white/10 text-white' : 'text-slate-300 hover:bg-white/5 hover:text-white'}`}
            >
              <item.icon size={18} />
              {item.label}
            </Link>
          ))}
        </nav>
        <div className="border-t border-white/10 p-3">
          <NavLink to="/app/profile" onClick={() => { if (window.matchMedia('(max-width: 1023px)').matches) setNavOpen(false) }} className="flex items-center gap-3 rounded-xl px-3 py-2 text-sm hover:bg-white/5">
            <UserRound size={18} />
            <span className="min-w-0">
              <span className="block truncate font-medium text-white">{user.fullName}</span>
              <span className="block truncate text-xs text-slate-400">{t(`common.role`)} · {user.role}</span>
            </span>
          </NavLink>
        </div>
      </aside>

      <div className={`transition-[padding] duration-200 ${navOpen ? 'lg:ps-72' : ''}`}>
        <header className="sticky top-0 z-20 flex items-center gap-3 border-b border-slate-200 bg-white/90 px-4 py-3 backdrop-blur">
          <button type="button" className="rounded-lg p-2 text-slate-700 hover:bg-slate-100" onClick={() => setNavOpen((value) => !value)} aria-expanded={navOpen} aria-label={navOpen ? t('nav.hideMenu') : t('nav.showMenu')}>
            {navOpen ? <PanelLeftClose size={18} className="rtl:scale-x-[-1]" /> : <PanelLeftOpen size={18} className="rtl:scale-x-[-1]" />}
          </button>
          <form className="relative min-w-0 flex-1" onSubmit={(event) => { event.preventDefault(); navigate(`/app/tickets?q=${encodeURIComponent(query)}`) }}>
            <Search className="pointer-events-none absolute start-3 top-2.5 text-slate-400" size={16} />
            <input value={query} onChange={(event) => setQuery(event.target.value)} placeholder={t('common.search')} className="w-full rounded-xl border border-slate-200 bg-slate-50 py-2 ps-9 pe-3 text-sm outline-none focus:border-teal-700 focus:bg-white" />
          </form>
          <button type="button" className="rounded-lg px-2 py-1 text-sm font-medium text-slate-600 hover:bg-slate-100" onClick={() => void switchLanguage()}>
            {i18n.language === 'ar' ? 'EN' : 'عربي'}
          </button>
          <button type="button" className="relative rounded-lg p-2 hover:bg-slate-100" onClick={() => navigate('/app/notifications')} aria-label={t('nav.notifications')}>
            <Bell size={18} />
            {unread > 0 ? <span className="absolute end-1 top-1 grid h-4 min-w-4 place-items-center rounded-full bg-rose-600 px-1 text-[10px] text-white">{unread}</span> : null}
          </button>
          <button type="button" className="rounded-lg p-2 hover:bg-slate-100" onClick={() => void logout().then(() => navigate('/login'))} aria-label={t('common.signOut')}>
            <LogOut size={18} />
          </button>
        </header>
        <main className="px-4 py-5 md:px-6 md:py-6">
          <Outlet />
        </main>
      </div>
    </div>
  )
}
