import { useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { useTranslation } from 'react-i18next'
import { Lock, Paperclip } from 'lucide-react'
import { ApiError, api, formatWhen, moduleLabel } from '../api/client'
import type { AppUser, Article, ModuleInfo, Organization, Paged, TicketDetail, TicketItem, TicketPriority, TicketStatus, TicketType } from '../api/types'
import { useAuth } from '../auth/AuthContext'
import { TicketTable } from '../components/TicketTable'
import { Badge, Empty, Field, Modal, Spinner, buttonClass, dangerButtonClass, fieldClass, secondaryButtonClass, useToast } from '../components/ui'

const types: TicketType[] = ['Incident', 'ServiceRequest', 'ChangeRequest', 'AccessRequest', 'IntegrationIssue', 'DataReportingIssue']
const priorities: TicketPriority[] = ['Critical', 'High', 'Medium', 'Low']
const statuses: TicketStatus[] = ['New', 'Open', 'InProgress', 'WaitingForCustomer', 'Escalated', 'Resolved', 'Closed', 'Reopened']
const environments = ['Production', 'Testing', 'Development'] as const

export function TicketListPage() {
  const { t, i18n } = useTranslation()
  const { user, isCompany } = useAuth()
  const [params, setParams] = useSearchParams()
  const [data, setData] = useState<Paged<TicketItem> | null>(null)
  const [modules, setModules] = useState<ModuleInfo[]>([])
  const [orgs, setOrgs] = useState<Organization[]>([])
  const [error, setError] = useState('')

  const query = params.toString()
  useEffect(() => {
    void api<ModuleInfo[]>('/api/lookups/modules').then(setModules).catch(() => setModules([]))
    if (isCompany)
      void api<Organization[]>('/api/organizations').then(setOrgs).catch(() => setOrgs([]))
  }, [isCompany])
  useEffect(() => {
    setData(null)
    void api<Paged<TicketItem>>(`/api/tickets?${query || 'page=1'}`).then(setData).catch((caught: Error) => setError(caught.message))
  }, [query])

  function update(key: string, value: string) {
    const next = new URLSearchParams(params)
    if (value)
      next.set(key, value)
    else
      next.delete(key)
    if (key !== 'page')
      next.set('page', '1')
    setParams(next)
  }

  if (!user)
    return null

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-semibold">{t('tickets.title')}</h1>
        {!isCompany ? <Link to="/app/tickets/new" className={buttonClass}>{t('dashboard.create')}</Link> : null}
      </div>
      <div className="grid gap-3 rounded-2xl border border-slate-200 bg-white p-4 md:grid-cols-3 xl:grid-cols-6">
        <input className={fieldClass} placeholder={t('common.search')} defaultValue={params.get('q') ?? ''} onBlur={(event) => update('q', event.target.value)} />
        <select className={fieldClass} value={params.get('status') ?? ''} onChange={(event) => update('status', event.target.value)}>
          <option value="">{t('common.status')}</option>
          {statuses.map((status) => <option key={status} value={status}>{t(`status.${status}`)}</option>)}
        </select>
        <select className={fieldClass} value={params.get('priority') ?? ''} onChange={(event) => update('priority', event.target.value)}>
          <option value="">{t('common.priority')}</option>
          {priorities.map((priority) => <option key={priority} value={priority}>{t(`priority.${priority}`)}</option>)}
        </select>
        <select className={fieldClass} value={params.get('type') ?? ''} onChange={(event) => update('type', event.target.value)}>
          <option value="">{t('common.type')}</option>
          {types.map((type) => <option key={type} value={type}>{t(`ticketType.${type}`)}</option>)}
        </select>
        <select className={fieldClass} value={params.get('moduleId') ?? ''} onChange={(event) => update('moduleId', event.target.value)}>
          <option value="">{t('common.module')}</option>
          {modules.map((module) => <option key={module.id} value={module.id}>{i18n.language === 'ar' ? module.nameAr : module.nameEn}</option>)}
        </select>
        {isCompany ? (
          <select className={fieldClass} value={params.get('organizationId') ?? ''} onChange={(event) => update('organizationId', event.target.value)}>
            <option value="">{t('common.allOrganizations')}</option>
            {orgs.map((org) => <option key={org.id} value={org.id}>{org.name}</option>)}
          </select>
        ) : null}
        <select className={fieldClass} value={params.get('sla') ?? ''} onChange={(event) => update('sla', event.target.value)}>
          <option value="">{t('tickets.sla')}</option>
          <option value="breached">{t('slaState.Breached')}</option>
          <option value="warning">{t('slaState.Warning')}</option>
          <option value="paused">{t('slaState.Paused')}</option>
        </select>
      </div>
      {error ? <p className="text-rose-700">{error}</p> : null}
      {!data ? <Spinner /> : data.items.length === 0 ? <Empty title={t('tickets.empty')} /> : (
        <section className="rounded-2xl border border-slate-200 bg-white shadow-sm">
          <TicketTable items={data.items} timeZone={user.timeZone} />
          <div className="flex items-center justify-between px-4 py-3 text-sm">
            <span>{t('common.results', { count: data.totalCount })}</span>
            <div className="flex gap-2">
              <button className={secondaryButtonClass} disabled={data.page <= 1} onClick={() => update('page', String(data.page - 1))}>{t('common.previous')}</button>
              <button className={secondaryButtonClass} disabled={data.page * data.pageSize >= data.totalCount} onClick={() => update('page', String(data.page + 1))}>{t('common.next')}</button>
            </div>
          </div>
        </section>
      )}
    </div>
  )
}

export function TicketCreatePage() {
  const { t, i18n } = useTranslation()
  const { user } = useAuth()
  const navigate = useNavigate()
  const toast = useToast()
  const [modules, setModules] = useState<ModuleInfo[]>([])
  const [articles, setArticles] = useState<Article[]>([])
  const [files, setFiles] = useState<File[]>([])
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [subject, setSubject] = useState('')
  const [type, setType] = useState<TicketType>('Incident')
  const [moduleId, setModuleId] = useState('')
  const [description, setDescription] = useState('')
  const [impact, setImpact] = useState('')
  const [affectedUsers, setAffectedUsers] = useState(1)
  const [departments, setDepartments] = useState('')
  const [environment, setEnvironment] = useState('Production')
  const [version, setVersion] = useState(user?.environments.find((item) => item.isPrimary)?.hisVersion ?? '')
  const [steps, setSteps] = useState('')
  const [expected, setExpected] = useState('')
  const [actual, setActual] = useState('')
  const [errorMessage, setErrorMessage] = useState('')
  const [priority, setPriority] = useState<TicketPriority>('Medium')

  useEffect(() => {
    void api<ModuleInfo[]>('/api/lookups/modules').then((rows) => {
      setModules(rows)
      setModuleId((current) => current || (rows[0] ? String(rows[0].id) : ''))
    })
  }, [])

  useEffect(() => {
    if (subject.trim().length < 4) {
      setArticles([])
      return
    }
    const timer = window.setTimeout(() => {
      void api<Article[]>(`/api/knowledge?q=${encodeURIComponent(subject)}`).then(setArticles).catch(() => setArticles([]))
    }, 350)
    return () => window.clearTimeout(timer)
  }, [subject])

  const diagnostic = type === 'Incident' || type === 'IntegrationIssue' || type === 'DataReportingIssue'
  const suggestedVersion = useMemo(() => user?.environments.find((item) => item.environment === environment)?.hisVersion, [environment, user])

  async function submit() {
    setBusy(true)
    setError('')
    try {
      const payload = {
        subject, type, moduleId: Number(moduleId), description, businessImpact: impact, affectedUsers,
        affectedDepartments: departments, environment, hisVersion: version || suggestedVersion, stepsToReproduce: steps,
        expectedResult: expected, actualResult: actual, errorMessage, priority,
      }
      const form = new FormData()
      form.append('data', JSON.stringify(payload))
      files.forEach((file) => form.append('files', file))
      const created = await api<TicketDetail>('/api/tickets', { method: 'POST', body: form })
      toast(created.reference)
      navigate(`/app/tickets/${created.id}`)
    } catch (caught) {
      setError(caught instanceof ApiError ? caught.message : t('common.error'))
    } finally {
      setBusy(false)
    }
  }

  return (
    <form className="mx-auto max-w-4xl space-y-5" onSubmit={(event) => { event.preventDefault(); void submit() }}>
      <div>
        <h1 className="text-2xl font-semibold">{t('ticket.newTitle')}</h1>
        <p className="mt-1 text-sm text-slate-500">{t('ticket.newHelp')}</p>
      </div>
      <div className="rounded-xl border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-950">{t('ticket.privacy')}</div>
      <div className="grid gap-4 rounded-2xl border border-slate-200 bg-white p-5 md:grid-cols-2">
        <div className="md:col-span-2"><Field label={t('common.subject')}><input className={fieldClass} value={subject} onChange={(event) => setSubject(event.target.value)} required maxLength={200} /></Field></div>
        <Field label={t('common.type')}>
          <select className={fieldClass} value={type} onChange={(event) => setType(event.target.value as TicketType)}>{types.map((item) => <option key={item} value={item}>{t(`ticketType.${item}`)}</option>)}</select>
        </Field>
        <Field label={t('common.module')}>
          <select className={fieldClass} value={moduleId} onChange={(event) => setModuleId(event.target.value)} required>
            {modules.map((module) => <option key={module.id} value={module.id}>{i18n.language === 'ar' ? module.nameAr : module.nameEn}</option>)}
          </select>
        </Field>
        <div className="md:col-span-2"><Field label={t('common.description')}><textarea className={`${fieldClass} min-h-32`} value={description} onChange={(event) => setDescription(event.target.value)} required /></Field></div>
        <div className="md:col-span-2"><Field label={t('ticket.impact')}><textarea className={`${fieldClass} min-h-20`} value={impact} onChange={(event) => setImpact(event.target.value)} required /></Field></div>
        <Field label={t('ticket.affectedUsers')}><input className={fieldClass} type="number" min={0} value={affectedUsers} onChange={(event) => setAffectedUsers(Number(event.target.value))} required /></Field>
        <Field label={t('ticket.departments')}><input className={fieldClass} value={departments} onChange={(event) => setDepartments(event.target.value)} /></Field>
        <Field label={t('ticket.environment')}>
          <select className={fieldClass} value={environment} onChange={(event) => { setEnvironment(event.target.value); const match = user?.environments.find((item) => item.environment === event.target.value); if (match?.hisVersion) setVersion(match.hisVersion) }}>
            {environments.map((item) => <option key={item} value={item}>{t(`environment.${item}`)}</option>)}
          </select>
        </Field>
        <Field label={t('common.priority')}>
          <select className={fieldClass} value={priority} onChange={(event) => setPriority(event.target.value as TicketPriority)}>{priorities.map((item) => <option key={item} value={item}>{t(`priority.${item}`)}</option>)}</select>
        </Field>
        <Field label={t('ticket.version')}><input className={fieldClass} value={version} onChange={(event) => setVersion(event.target.value)} /></Field>
        <div className="md:col-span-2"><Field label={t('ticket.steps')}><textarea className={fieldClass} value={steps} onChange={(event) => setSteps(event.target.value)} required={diagnostic} /></Field></div>
        <Field label={t('ticket.expected')}><textarea className={fieldClass} value={expected} onChange={(event) => setExpected(event.target.value)} required={diagnostic} /></Field>
        <Field label={t('ticket.actual')}><textarea className={fieldClass} value={actual} onChange={(event) => setActual(event.target.value)} required={diagnostic} /></Field>
        <div className="md:col-span-2"><Field label={t('ticket.errorMessage')}><textarea className={fieldClass} value={errorMessage} onChange={(event) => setErrorMessage(event.target.value)} /></Field></div>
        <div className="md:col-span-2">
          <Field label={t('ticket.attachments')}>
            <input className={fieldClass} type="file" multiple accept=".png,.jpg,.jpeg,.gif,.webp,.pdf,.txt,.log,.csv,.json,.xml,.zip" onChange={(event) => setFiles(Array.from(event.target.files ?? []))} />
          </Field>
          <p className="mt-1 text-xs text-slate-500">{t('ticket.attachmentHint')}</p>
          {files.length > 0 ? <ul className="mt-2 text-sm text-slate-600">{files.map((file) => <li key={file.name}>{file.name}</li>)}</ul> : null}
        </div>
      </div>
      {articles.length > 0 ? (
        <section className="rounded-2xl border border-slate-200 bg-white p-4">
          <h2 className="font-medium">{t('ticket.suggestions')}</h2>
          <ul className="mt-3 space-y-2">
            {articles.slice(0, 3).map((article) => <li key={article.id}><Link className="text-teal-800 hover:underline" to={`/app/knowledge/${article.id}`}>{article.title}</Link></li>)}
          </ul>
        </section>
      ) : null}
      {error ? <p className="text-sm text-rose-700">{error}</p> : null}
      <button className={buttonClass} disabled={busy}>{busy ? t('common.loading') : t('common.submit')}</button>
    </form>
  )
}

export function TicketDetailPage() {
  const { id } = useParams()
  const { t, i18n } = useTranslation()
  const { user, isCompany, has } = useAuth()
  const toast = useToast()
  const [ticket, setTicket] = useState<TicketDetail | null>(null)
  const [error, setError] = useState('')
  const [body, setBody] = useState('')
  const [internal, setInternal] = useState(false)
  const [files, setFiles] = useState<File[]>([])
  const [agents, setAgents] = useState<AppUser[]>([])
  const [dialog, setDialog] = useState<'resolve' | 'info' | 'escalate' | 'reopen' | 'close' | 'priority' | 'type' | 'approve' | 'rate' | 'followers' | null>(null)
  const [reason, setReason] = useState('')
  const [summary, setSummary] = useState('')
  const [rootCause, setRootCause] = useState('')
  const [steps, setSteps] = useState('')
  const [priority, setPriority] = useState<TicketPriority>('Medium')
  const [ticketType, setTicketType] = useState<TicketType>('Incident')
  const [agentId, setAgentId] = useState('')
  const [rating, setRating] = useState(5)
  const [orgUsers, setOrgUsers] = useState<AppUser[]>([])
  const [selectedFollowers, setSelectedFollowers] = useState<number[]>([])

  async function load() {
    const detail = await api<TicketDetail>(`/api/tickets/${id}`)
    setTicket(detail)
    setPriority(detail.priority)
    setTicketType(detail.type)
    setAgentId(detail.assignedAgentId ? String(detail.assignedAgentId) : '')
    setSelectedFollowers(detail.followers.map((follower) => follower.userId))
  }

  useEffect(() => {
    void load().catch((caught: Error) => setError(caught.message))
    if (isCompany)
      void api<AppUser[]>('/api/users').then(setAgents).catch(() => setAgents([]))
  }, [id, isCompany])

  async function act(path: string, payload?: unknown, form?: FormData) {
    try {
      const updated = await api<TicketDetail>(path, form
        ? { method: 'POST', body: form }
        : { method: path.endsWith('/followers') ? 'PUT' : 'POST', body: payload ? JSON.stringify(payload) : '{}' })
      setTicket(updated)
      setAgentId(updated.assignedAgentId ? String(updated.assignedAgentId) : '')
      setPriority(updated.priority)
      setTicketType(updated.type)
      setDialog(null)
      setBody('')
      setFiles([])
      setReason('')
      toast(updated.reference)
    } catch (caught) {
      toast(caught instanceof ApiError ? caught.message : t('common.error'), 'error')
    }
  }

  async function send() {
    const form = new FormData()
    form.append('body', body)
    files.forEach((file) => form.append('files', file))
    await act(`/api/tickets/${id}/${internal ? 'notes' : 'replies'}`, undefined, form)
  }

  if (error)
    return <p className="text-rose-700">{error}</p>
  if (!ticket || !user)
    return <Spinner />

  function labeled(eventType: string, value?: string | null) {
    if (!value)
      return ''
    const key = eventType === 'TypeChanged' ? `ticketType.${value}` : eventType === 'PriorityChanged' ? `priority.${value}` : `status.${value}`
    return t(key, { defaultValue: value })
  }

  const timeline = [
    ...ticket.messages.map((message) => ({ kind: 'message' as const, at: message.createdAt, message })),
    ...ticket.events.map((event) => ({ kind: 'event' as const, at: event.createdAt, event })),
  ].sort((a, b) => a.at.localeCompare(b.at))

  return (
    <div className="grid gap-5 xl:grid-cols-[minmax(0,1fr)_320px]">
      <div className="space-y-4">
        <div className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
          <p className="text-sm font-medium text-teal-800">{ticket.reference}</p>
          <h1 className="mt-1 text-2xl font-semibold">{ticket.subject}</h1>
          {ticket.awaitingChangeApproval ? <p className="mt-3 rounded-xl border border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-900">{t('ticket.awaitingApproval')}</p> : null}
          {ticket.changeApprovedAt && ticket.changeApprovedByName ? <p className="mt-3 text-sm text-slate-600">{t('ticket.approvedBy', { name: ticket.changeApprovedByName })}</p> : null}
          <div className="mt-3 flex flex-wrap gap-2">
            <Badge value={ticket.status} label={t(`status.${ticket.status}`)} />
            <Badge value={ticket.priority} label={t(`priority.${ticket.priority}`)} />
            <Badge value="None" label={t(`ticketType.${ticket.type}`)} />
            <Badge value={ticket.responseSla} label={`${t('slaState.response')}: ${t(`slaState.${ticket.responseSla}`)}`} />
            <Badge value={ticket.resolutionSla} label={`${t('slaState.resolution')}: ${t(`slaState.${ticket.resolutionSla}`)}`} />
          </div>
          <dl className="mt-4 grid gap-3 text-sm sm:grid-cols-2 lg:grid-cols-3">
            <Info label={t('common.organization')} value={ticket.organizationName} />
            <Info label={t('common.module')} value={moduleLabel(ticket, i18n.language)} />
            <Info label={t('common.agent')} value={ticket.assignedAgentName || t('ticket.noAgent')} />
            <Info label={t('common.created')} value={formatWhen(ticket.createdAt, i18n.language, user.timeZone)} />
            <Info label={t('common.updated')} value={formatWhen(ticket.updatedAt, i18n.language, user.timeZone)} />
            <Info label={t('ticket.environment')} value={t(`environment.${ticket.environment}`)} />
            <Info label={t('ticket.version')} value={ticket.hisVersion || '—'} />
          </dl>
        </div>

        <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
          <h2 className="font-semibold">{t('ticket.original')}</h2>
          <p className="mt-3 whitespace-pre-wrap text-sm leading-6">{ticket.description}</p>
          <div className="mt-4 grid gap-3 text-sm md:grid-cols-2">
            <Info label={t('ticket.impact')} value={ticket.businessImpact} />
            <Info label={t('ticket.affectedUsers')} value={String(ticket.affectedUsers)} />
            <Info label={t('ticket.departments')} value={ticket.affectedDepartments || '—'} />
            <Info label={t('ticket.steps')} value={ticket.stepsToReproduce || '—'} />
            <Info label={t('ticket.expected')} value={ticket.expectedResult || '—'} />
            <Info label={t('ticket.actual')} value={ticket.actualResult || '—'} />
            <Info label={t('ticket.errorMessage')} value={ticket.errorMessage || '—'} />
          </div>
          {ticket.resolutionSummary ? (
            <div className="mt-4 rounded-xl bg-emerald-50 p-4 text-sm">
              <p className="font-medium">{t('ticket.resolution')}</p>
              <p className="mt-1 whitespace-pre-wrap">{ticket.resolutionSummary}</p>
              {ticket.rootCause ? <p className="mt-2"><span className="font-medium">{t('ticket.rootCause')}: </span>{ticket.rootCause}</p> : null}
            </div>
          ) : null}
        </section>

        <section className="space-y-3">
          <h2 className="font-semibold">{t('ticket.conversation')}</h2>
          {timeline.map((item) => item.kind === 'message' ? (
            <article key={`m-${item.message.id}`} className={`rounded-2xl border p-4 ${item.message.visibility === 'Internal' ? 'border-dashed border-amber-300 bg-amber-50' : 'border-slate-200 bg-white'}`}>
              <div className="flex flex-wrap items-center justify-between gap-2 text-sm">
                <p className="font-medium">{item.message.authorName}</p>
                <div className="flex items-center gap-2 text-slate-500">
                  {item.message.visibility === 'Internal' ? <span className="inline-flex items-center gap-1 text-amber-800"><Lock size={14} />{t('ticket.internalNote')}</span> : null}
                  <time>{formatWhen(item.message.createdAt, i18n.language, user.timeZone)}</time>
                </div>
              </div>
              <p className="mt-2 whitespace-pre-wrap text-sm leading-6">{item.message.body}</p>
            </article>
          ) : (
            <div key={`e-${item.event.id}`} className="px-2 text-sm text-slate-500">
              <span className="font-medium text-slate-700">{item.event.actorName || t('app.name')}</span>
              {' · '}
              {t(`events.${item.event.eventType}`, { oldValue: labeled(item.event.eventType, item.event.oldValue), newValue: labeled(item.event.eventType, item.event.newValue), defaultValue: item.event.eventType })}
              {item.event.reason ? ` — ${item.event.reason}` : ''}
              <span className="ms-2">{formatWhen(item.event.createdAt, i18n.language, user.timeZone)}</span>
            </div>
          ))}
          {ticket.attachments.length > 0 ? (
            <div className="flex flex-wrap gap-2">
              {ticket.attachments.map((file) => (
                <a key={file.id} href={`/api/attachments/${file.id}`} className="inline-flex items-center gap-2 rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm hover:border-teal-300">
                  <Paperclip size={14} />
                  {file.fileName}
                  {file.contentType.startsWith('image/') ? <img alt="" src={`/api/attachments/${file.id}`} className="h-10 w-10 rounded object-cover" /> : null}
                </a>
              ))}
            </div>
          ) : null}
        </section>

        {ticket.actions.reply || ticket.actions.internalNote ? (
          <form className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm" onSubmit={(event) => { event.preventDefault(); void send() }}>
            <div className="mb-3 flex gap-2">
              {ticket.actions.reply ? <button type="button" className={internal ? secondaryButtonClass : buttonClass} onClick={() => setInternal(false)}>{t('ticket.publicReply')}</button> : null}
              {ticket.actions.internalNote ? <button type="button" className={internal ? buttonClass : secondaryButtonClass} onClick={() => setInternal(true)}>{t('ticket.internalNote')}</button> : null}
            </div>
            {internal ? <p className="mb-2 text-xs text-amber-800">{t('ticket.internalHint')}</p> : null}
            <textarea className={`${fieldClass} min-h-28`} value={body} onChange={(event) => setBody(event.target.value)} placeholder={internal ? t('ticket.notePlaceholder') : t('ticket.replyPlaceholder')} />
            <div className="mt-3 flex flex-wrap items-center justify-between gap-3">
              <input type="file" multiple accept=".png,.jpg,.jpeg,.gif,.webp,.pdf,.txt,.log,.csv,.json,.xml,.zip" onChange={(event) => setFiles(Array.from(event.target.files ?? []))} />
              <button className={buttonClass}>{internal ? t('ticket.addNote') : t('ticket.send')}</button>
            </div>
          </form>
        ) : null}
      </div>

      <aside className="space-y-3">
        <div className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm">
          <h2 className="font-semibold">{t('common.actions')}</h2>
          <div className="mt-3 grid gap-2">
            {ticket.actions.assign ? (
              <div className="grid gap-2">
                <select className={fieldClass} value={agentId} onChange={(event) => setAgentId(event.target.value)}>
                  <option value="">{t('ticket.noAgent')}</option>
                  {agents.filter((agent) => (agent.role === 'SupportAgent' || agent.role === 'SupportManager') && (has('tickets.assign') || agent.id === user.id)).map((agent) => <option key={agent.id} value={agent.id}>{agent.fullName}</option>)}
                </select>
                <button className={secondaryButtonClass} onClick={() => void act(`/api/tickets/${ticket.id}/assign`, { agentId: Number(agentId || user.id), reason })}>{agentId ? t('ticket.assign') : t('ticket.accept')}</button>
              </div>
            ) : null}
            {ticket.actions.changeStatus ? (
              <select className={fieldClass} defaultValue="" onChange={(event) => { if (event.target.value) void act(`/api/tickets/${ticket.id}/status`, { status: event.target.value, reason }) }}>
                <option value="">{t('ticket.changeStatus')}</option>
                {ticket.actions.statuses.map((status) => <option key={status} value={status}>{t(`status.${status}`, { defaultValue: status })}</option>)}
              </select>
            ) : null}
            {ticket.actions.approve ? <button className={buttonClass} onClick={() => setDialog('approve')}>{t('ticket.approveChange')}</button> : null}
            {ticket.actions.changePriority ? <button className={secondaryButtonClass} onClick={() => setDialog('priority')}>{t('ticket.changePriority')}</button> : null}
            {ticket.actions.changeType ? <button className={secondaryButtonClass} onClick={() => { setTicketType(ticket.type); setDialog('type') }}>{t('ticket.changeType')}</button> : null}
            {ticket.actions.requestInfo ? <button className={secondaryButtonClass} onClick={() => setDialog('info')}>{t('ticket.requestInfo')}</button> : null}
            {ticket.actions.escalate ? <button className={secondaryButtonClass} onClick={() => setDialog('escalate')}>{t('ticket.escalate')}</button> : null}
            {ticket.actions.resolve ? <button className={buttonClass} onClick={() => setDialog('resolve')}>{t('ticket.resolve')}</button> : null}
            {ticket.actions.reopen ? <button className={secondaryButtonClass} onClick={() => setDialog('reopen')}>{t('ticket.reopen')}</button> : null}
            {ticket.actions.close ? <button className={secondaryButtonClass} onClick={() => setDialog('close')}>{t('ticket.closeTicket')}</button> : null}
            {ticket.actions.rate ? <button className={secondaryButtonClass} onClick={() => setDialog('rate')}>{t('ticket.rate')}</button> : null}
            {ticket.actions.manageFollowers ? <button className={secondaryButtonClass} onClick={() => { setDialog('followers'); void api<AppUser[]>(`/api/users?organizationId=${ticket.organizationId}`).then(setOrgUsers) }}>{t('ticket.followers')}</button> : null}
          </div>
        </div>
      </aside>

      {dialog ? (
        <Modal title={t(`ticket.${dialog === 'info' ? 'requestInfo' : dialog === 'priority' ? 'changePriority' : dialog === 'type' ? 'changeType' : dialog === 'approve' ? 'approveChange' : dialog === 'close' ? 'closeTicket' : dialog}`)} onClose={() => setDialog(null)}>
          <form className="space-y-3" onSubmit={(event) => {
            event.preventDefault()
            if (dialog === 'resolve') void act(`/api/tickets/${ticket.id}/resolve`, { resolutionSummary: summary, rootCause, troubleshootingSteps: steps })
            if (dialog === 'info') void act(`/api/tickets/${ticket.id}/request-info`, { body: reason })
            if (dialog === 'escalate') void act(`/api/tickets/${ticket.id}/escalate`, { reason })
            if (dialog === 'reopen') void act(`/api/tickets/${ticket.id}/status`, { status: 'Reopened', reason })
            if (dialog === 'close') void act(`/api/tickets/${ticket.id}/status`, { status: 'Closed', reason })
            if (dialog === 'priority') void act(`/api/tickets/${ticket.id}/priority`, { priority, reason })
            if (dialog === 'type') void act(`/api/tickets/${ticket.id}/type`, { type: ticketType, reason })
            if (dialog === 'approve') void act(`/api/tickets/${ticket.id}/approve`, { reason })
            if (dialog === 'rate') void act(`/api/tickets/${ticket.id}/rate`, { rating, comment: reason })
            if (dialog === 'followers') void act(`/api/tickets/${ticket.id}/followers`, { userIds: selectedFollowers })
          }}>
            {dialog === 'priority' ? <select className={fieldClass} value={priority} onChange={(event) => setPriority(event.target.value as TicketPriority)}>{priorities.map((item) => <option key={item} value={item}>{t(`priority.${item}`)}</option>)}</select> : null}
            {dialog === 'type' ? <select className={fieldClass} value={ticketType} onChange={(event) => setTicketType(event.target.value as TicketType)}>{types.map((item) => <option key={item} value={item}>{t(`ticketType.${item}`)}</option>)}</select> : null}
            {dialog === 'resolve' ? (
              <>
                <textarea className={fieldClass} placeholder={t('ticket.resolution')} value={summary} onChange={(event) => setSummary(event.target.value)} required />
                <textarea className={fieldClass} placeholder={t('ticket.rootCause')} value={rootCause} onChange={(event) => setRootCause(event.target.value)} />
                <textarea className={fieldClass} placeholder={t('ticket.troubleshooting')} value={steps} onChange={(event) => setSteps(event.target.value)} />
              </>
            ) : null}
            {dialog === 'rate' ? <input className={fieldClass} type="number" min={1} max={5} value={rating} onChange={(event) => setRating(Number(event.target.value))} /> : null}
            {dialog === 'followers' ? (
              <div className="max-h-64 space-y-2 overflow-auto">
                {orgUsers.map((person) => (
                  <label key={person.id} className="flex items-center gap-2 text-sm">
                    <input type="checkbox" checked={selectedFollowers.includes(person.id)} onChange={(event) => setSelectedFollowers((current) => event.target.checked ? [...current, person.id] : current.filter((value) => value !== person.id))} />
                    {person.fullName}
                  </label>
                ))}
              </div>
            ) : null}
            {dialog !== 'resolve' && dialog !== 'followers' ? <textarea className={fieldClass} placeholder={dialog === 'approve' ? t('ticket.approvalComment') : t('common.reason')} value={reason} onChange={(event) => setReason(event.target.value)} required={dialog !== 'close' && dialog !== 'reopen' && dialog !== 'rate' && dialog !== 'approve'} /> : null}
            <div className="flex justify-end gap-2">
              <button type="button" className={secondaryButtonClass} onClick={() => setDialog(null)}>{t('common.cancel')}</button>
              <button className={dialog === 'close' ? dangerButtonClass : buttonClass}>{t('common.confirm')}</button>
            </div>
          </form>
        </Modal>
      ) : null}
    </div>
  )
}

function Info({ label, value }: { label: string; value: string }) {
  return <div><dt className="text-xs uppercase tracking-wide text-slate-500">{label}</dt><dd className="mt-1 whitespace-pre-wrap">{value}</dd></div>
}
