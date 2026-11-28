import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { useTranslation } from 'react-i18next'
import { Bar, BarChart, CartesianGrid, Cell, Pie, PieChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import { api } from '../api/client'
import type { HospitalDashboard, Organization, SupportDashboard } from '../api/types'
import { useAuth } from '../auth/AuthContext'
import { TicketTable } from '../components/TicketTable'
import { Empty, Field, Spinner, buttonClass, fieldClass } from '../components/ui'

const colors = ['#0f766e', '#0369a1', '#b45309', '#be123c', '#4f46e5', '#52525b', '#c2410c', '#0e7490']

export function DashboardPage() {
  const { isCompany } = useAuth()
  return isCompany ? <SupportHome /> : <HospitalHome />
}

function HospitalHome() {
  const { t } = useTranslation()
  const { user } = useAuth()
  const [data, setData] = useState<HospitalDashboard | null>(null)
  const [error, setError] = useState('')

  useEffect(() => {
    void api<HospitalDashboard>('/api/dashboard/hospital').then(setData).catch((caught: Error) => setError(caught.message))
  }, [])

  if (error)
    return <p className="text-rose-700">{error}</p>
  if (!data || !user)
    return <Spinner />

  const cards = [
    [t('dashboard.total'), data.total, '/app/tickets'],
    [t('dashboard.open'), data.open, '/app/tickets?scope=open'],
    [t('dashboard.progress'), data.inProgress, '/app/tickets?scope=progress'],
    [t('dashboard.waiting'), data.waitingForCustomer, '/app/tickets?scope=waiting'],
    [t('dashboard.resolved'), data.resolved, '/app/tickets?scope=resolved'],
    [t('dashboard.critical'), data.criticalOrHigh, '/app/tickets?scope=critical'],
  ]

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-semibold">{t('dashboard.hospitalTitle')}</h1>
          <p className="mt-1 text-sm text-slate-500">{t('dashboard.openQuestion')} {t('dashboard.workingQuestion')} {t('dashboard.responseQuestion')}</p>
        </div>
        <Link to="/app/tickets/new" className={buttonClass}>{t('dashboard.create')}</Link>
      </div>
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
        {cards.map(([label, value, to]) => (
          <Link key={String(label)} to={String(to)} className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm hover:border-teal-300">
            <p className="text-sm text-slate-500">{label}</p>
            <p className="mt-2 text-3xl font-semibold">{value}</p>
          </Link>
        ))}
      </div>
      <section className="rounded-2xl border border-amber-200 bg-white shadow-sm">
        <header className="border-b border-amber-100 px-4 py-3 font-medium">{t('dashboard.needs')}</header>
        {data.needsResponse.length === 0 ? <div className="p-4"><Empty title={t('common.empty')} /></div> : <TicketTable items={data.needsResponse} timeZone={user.timeZone} />}
      </section>
      <section className="rounded-2xl border border-slate-200 bg-white shadow-sm">
        <header className="border-b border-slate-100 px-4 py-3 font-medium">{t('dashboard.recent')}</header>
        {data.recent.length === 0 ? <div className="p-4"><Empty title={t('common.empty')} /></div> : <TicketTable items={data.recent} timeZone={user.timeZone} />}
      </section>
    </div>
  )
}

function ticketPath(path: string, organizationId: string) {
  if (!organizationId)
    return path
  return `${path}${path.includes('?') ? '&' : '?'}organizationId=${organizationId}`
}

function SupportHome() {
  const { t } = useTranslation()
  const [data, setData] = useState<SupportDashboard | null>(null)
  const [orgs, setOrgs] = useState<Organization[]>([])
  const [organizationId, setOrganizationId] = useState('')
  const [error, setError] = useState('')
  useEffect(() => {
    void api<Organization[]>('/api/organizations').then(setOrgs).catch(() => setOrgs([]))
  }, [])
  useEffect(() => {
    const suffix = organizationId ? `?organizationId=${organizationId}` : ''
    void api<SupportDashboard>(`/api/dashboard/support${suffix}`).then(setData).catch((caught: Error) => setError(caught.message))
  }, [organizationId])
  if (error)
    return <p className="text-rose-700">{error}</p>
  if (!data)
    return <Spinner />

  const cards = [
    [t('dashboard.unassigned'), data.unassigned, ticketPath('/app/tickets?scope=queue', organizationId)],
    [t('dashboard.mine'), data.myAssigned, ticketPath('/app/tickets?scope=assigned', organizationId)],
    [t('dashboard.criticalOnly'), data.critical, ticketPath('/app/tickets?priority=Critical', organizationId)],
    [t('dashboard.overdue'), data.overdue, ticketPath('/app/tickets?sla=breached', organizationId)],
    [t('dashboard.waiting'), data.waitingForCustomer, ticketPath('/app/tickets?scope=waiting', organizationId)],
    [t('dashboard.approaching'), data.approachingSla, ticketPath('/app/tickets?sla=warning', organizationId)],
    [t('dashboard.recentResolved'), data.recentlyResolved, ticketPath('/app/tickets?scope=resolved', organizationId)],
  ]

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-semibold">{t('dashboard.supportTitle')}</h1>
          <p className="mt-1 text-sm text-slate-500">{t('dashboard.compliance')}: {data.resolvedSample === 0 ? t('dashboard.noResolved') : `${data.slaComplianceRate}%`} · {t('dashboard.avgResolution')}: {t('dashboard.hours', { count: data.averageResolutionHours })}</p>
        </div>
        <Field label={t('common.organization')}>
          <select className={fieldClass} value={organizationId} onChange={(event) => { setData(null); setOrganizationId(event.target.value) }}>
            <option value="">{t('common.allOrganizations')}</option>
            {orgs.map((org) => <option key={org.id} value={org.id}>{org.name}</option>)}
          </select>
        </Field>
      </div>
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        {cards.map(([label, value, to]) => (
          <Link key={String(label)} to={String(to)} className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm hover:border-teal-300">
            <p className="text-sm text-slate-500">{label}</p>
            <p className="mt-2 text-3xl font-semibold">{value}</p>
          </Link>
        ))}
      </div>
      <div className="grid gap-4 xl:grid-cols-5">
        <section className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm xl:col-span-3" dir="ltr">
          <h2 className="mb-3 font-medium">{t('dashboard.volume')}</h2>
          <div className="h-64">
            <ResponsiveContainer width="100%" height="100%">
              <BarChart data={data.volume}>
                <CartesianGrid strokeDasharray="3 3" vertical={false} />
                <XAxis dataKey="date" tick={{ fontSize: 11 }} />
                <YAxis allowDecimals={false} width={32} />
                <Tooltip />
                <Bar dataKey="count" fill="#0f766e" radius={[6, 6, 0, 0]} />
              </BarChart>
            </ResponsiveContainer>
          </div>
        </section>
        <section className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm xl:col-span-2" dir="ltr">
          <h2 className="mb-3 font-medium">{t('dashboard.distribution')}</h2>
          <div className="h-64">
            <ResponsiveContainer width="100%" height="100%">
              <PieChart>
                <Pie data={data.statusDistribution} dataKey="count" nameKey="name" innerRadius={48} outerRadius={80}>
                  {data.statusDistribution.map((entry, index) => <Cell key={entry.name} fill={colors[index % colors.length]} />)}
                </Pie>
                <Tooltip />
              </PieChart>
            </ResponsiveContainer>
          </div>
        </section>
      </div>
      <section className="overflow-x-auto rounded-2xl border border-slate-200 bg-white shadow-sm">
        <h2 className="border-b border-slate-100 px-4 py-3 font-medium">{t('dashboard.workload')}</h2>
        <table className="w-full min-w-[640px] text-sm">
          <thead className="text-xs uppercase text-slate-500">
            <tr>
              <th className="px-4 py-3 text-start">{t('common.agent')}</th>
              <th className="px-4 py-3 text-start">{t('dashboard.open')}</th>
              <th className="px-4 py-3 text-start">{t('dashboard.resolved')}</th>
              <th className="px-4 py-3 text-start">{t('dashboard.avgResolution')}</th>
            </tr>
          </thead>
          <tbody>
            {data.workload.map((agent) => (
              <tr key={agent.userId} className="border-t border-slate-100">
                <td className="px-4 py-3">{agent.name}</td>
                <td className="px-4 py-3">{agent.openTickets}</td>
                <td className="px-4 py-3">{agent.resolvedTickets}</td>
                <td className="px-4 py-3">{t('dashboard.hours', { count: agent.averageResolutionHours })}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </section>
    </div>
  )
}
