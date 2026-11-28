import { FormEvent, useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { useTranslation } from 'react-i18next'
import { ApiError, api, downloadCsv, formatWhen } from '../api/client'
import type { AppUser, Article, AuditRow, BusinessHour, ModuleInfo, Organization, Paged, PermissionMatrix, Report, Role, SlaMonitor, SlaPolicy, Team } from '../api/types'
import { useAuth } from '../auth/AuthContext'
import { TicketTable } from '../components/TicketTable'
import { Empty, Field, Modal, Spinner, buttonClass, fieldClass, secondaryButtonClass, useToast } from '../components/ui'

export function NotificationsPage() {
  const { t, i18n } = useTranslation()
  const { user } = useAuth()
  const [items, setItems] = useState<Awaited<ReturnType<typeof load>>['items']>([])
  async function load() {
    return api<{ items: { id: number; type: string; ticketId?: number | null; ticketReference?: string | null; actorName?: string | null; extra?: string | null; isRead: boolean; createdAt: string }[]; unread: number }>('/api/notifications')
  }
  useEffect(() => { void load().then((data) => setItems(data.items)) }, [])
  if (!user)
    return null
  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-semibold">{t('notifications.title')}</h1>
        <button className={secondaryButtonClass} onClick={() => void api('/api/notifications/read-all', { method: 'POST' }).then(() => load().then((data) => setItems(data.items)))}>{t('notifications.markAll')}</button>
      </div>
      {items.length === 0 ? <Empty title={t('notifications.empty')} /> : (
        <ul className="space-y-2">
          {items.map((item) => (
            <li key={item.id}>
              <Link to={item.ticketId ? `/app/tickets/${item.ticketId}` : '/app/notifications'} onClick={() => void api(`/api/notifications/${item.id}/read`, { method: 'POST' })} className={`block rounded-2xl border px-4 py-3 ${item.isRead ? 'border-slate-200 bg-white' : 'border-teal-200 bg-teal-50'}`}>
                <p>{t(`notifications.types.${item.type}`, { actor: item.actorName ?? '', reference: item.ticketReference ?? '', extra: item.extra ? t(item.type === 'TypeChanged' ? `ticketType.${item.extra}` : item.type === 'PriorityChanged' ? `priority.${item.extra}` : `status.${item.extra}`, { defaultValue: item.extra }) : '' })}</p>
                <p className="mt-1 text-xs text-slate-500">{formatWhen(item.createdAt, i18n.language, user.timeZone)}</p>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}

export function KnowledgePage() {
  const { t, i18n } = useTranslation()
  const { has } = useAuth()
  const [q, setQ] = useState('')
  const [articles, setArticles] = useState<Article[] | null>(null)
  useEffect(() => {
    const timer = window.setTimeout(() => {
      void api<Article[]>(`/api/knowledge?q=${encodeURIComponent(q)}&manage=${has('kb.manage')}`).then(setArticles)
    }, 250)
    return () => window.clearTimeout(timer)
  }, [q, has])
  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-semibold">{t('kb.title')}</h1>
          <p className="text-sm text-slate-500">{t('kb.search')}</p>
        </div>
        {has('kb.manage') ? <Link to="/app/knowledge/new" className={buttonClass}>{t('kb.new')}</Link> : null}
      </div>
      <input className={fieldClass} value={q} onChange={(event) => setQ(event.target.value)} placeholder={t('common.search')} />
      {!articles ? <Spinner /> : articles.length === 0 ? <Empty title={t('kb.empty')} /> : (
        <div className="grid gap-3">
          {articles.map((article) => (
            <Link key={article.id} to={`/app/knowledge/${article.id}`} className="rounded-2xl border border-slate-200 bg-white p-4 hover:border-teal-300">
              <div className="flex items-center justify-between gap-3">
                <h2 className="font-medium">{article.title}</h2>
                <span className="text-xs text-slate-500">{t(`kb.${article.status.toLowerCase()}`)} · {i18n.language === 'ar' ? article.moduleNameAr : article.moduleNameEn}</span>
              </div>
              <p className="mt-2 line-clamp-2 text-sm text-slate-600">{article.problemDescription}</p>
            </Link>
          ))}
        </div>
      )}
    </div>
  )
}

export function KnowledgeArticlePage() {
  const { id } = useParams()
  const { t } = useTranslation()
  const { has } = useAuth()
  const [article, setArticle] = useState<Article | null>(null)
  useEffect(() => { void api<Article>(`/api/knowledge/${id}`).then(setArticle) }, [id])
  if (!article)
    return <Spinner />
  return (
    <article className="mx-auto max-w-3xl space-y-4 rounded-2xl border border-slate-200 bg-white p-6">
      <div className="flex items-start justify-between gap-3">
        <h1 className="text-2xl font-semibold">{article.title}</h1>
        {has('kb.manage') ? <Link className={secondaryButtonClass} to={`/app/knowledge/${article.id}/edit`}>{t('kb.edit')}</Link> : null}
      </div>
      <section><h2 className="font-medium">{t('kb.problem')}</h2><p className="mt-2 whitespace-pre-wrap text-sm leading-6">{article.problemDescription}</p></section>
      <section><h2 className="font-medium">{t('kb.resolution')}</h2><p className="mt-2 whitespace-pre-wrap text-sm leading-6">{article.resolutionSteps}</p></section>
    </article>
  )
}

export function KnowledgeEditorPage() {
  const { id } = useParams()
  const { t } = useTranslation()
  const navigate = useNavigate()
  const [modules, setModules] = useState<ModuleInfo[]>([])
  const [title, setTitle] = useState('')
  const [category, setCategory] = useState('')
  const [moduleId, setModuleId] = useState('')
  const [problem, setProblem] = useState('')
  const [steps, setSteps] = useState('')
  const [status, setStatus] = useState('Draft')
  const [language, setLanguage] = useState('en')
  useEffect(() => { void api<ModuleInfo[]>('/api/lookups/modules').then(setModules) }, [])
  useEffect(() => {
    if (!id || id === 'new')
      return
    void api<Article>(`/api/knowledge/${id}`).then((article) => {
      setTitle(article.title)
      setCategory(article.category ?? '')
      setModuleId(article.moduleId ? String(article.moduleId) : '')
      setProblem(article.problemDescription)
      setSteps(article.resolutionSteps)
      setStatus(article.status)
      setLanguage(article.language)
    })
  }, [id])
  async function save() {
    const payload = { title, category, moduleId: moduleId ? Number(moduleId) : null, problemDescription: problem, resolutionSteps: steps, status, language }
    const saved = id && id !== 'new'
      ? await api<Article>(`/api/knowledge/${id}`, { method: 'PUT', body: JSON.stringify(payload) })
      : await api<Article>('/api/knowledge', { method: 'POST', body: JSON.stringify(payload) })
    navigate(`/app/knowledge/${saved.id}`)
  }
  return (
    <form className="mx-auto max-w-3xl space-y-4" onSubmit={(event) => { event.preventDefault(); void save() }}>
      <h1 className="text-2xl font-semibold">{id && id !== 'new' ? title : t('kb.new')}</h1>
      <Field label={t('common.subject')}><input className={fieldClass} value={title} onChange={(event) => setTitle(event.target.value)} required /></Field>
      <div className="grid gap-3 md:grid-cols-3">
        <Field label={t('kb.category')}><input className={fieldClass} value={category} onChange={(event) => setCategory(event.target.value)} /></Field>
        <Field label={t('common.module')}><select className={fieldClass} value={moduleId} onChange={(event) => setModuleId(event.target.value)}><option value="" /><option value="">{t('common.all')}</option>{modules.map((module) => <option key={module.id} value={module.id}>{module.nameEn}</option>)}</select></Field>
        <Field label={t('kb.publish')}><select className={fieldClass} value={status} onChange={(event) => setStatus(event.target.value)}><option value="Draft">{t('kb.draft')}</option><option value="Published">{t('kb.published')}</option><option value="Archived">{t('kb.archived')}</option></select></Field>
      </div>
      <Field label={t('kb.language')}><select className={fieldClass} value={language} onChange={(event) => setLanguage(event.target.value)}><option value="en">{t('profile.english')}</option><option value="ar">{t('profile.arabic')}</option></select></Field>
      <Field label={t('kb.problem')}><textarea className={`${fieldClass} min-h-28`} value={problem} onChange={(event) => setProblem(event.target.value)} required /></Field>
      <Field label={t('kb.resolution')}><textarea className={`${fieldClass} min-h-40`} value={steps} onChange={(event) => setSteps(event.target.value)} required /></Field>
      <button className={buttonClass}>{t('common.save')}</button>
    </form>
  )
}

export function ProfilePage() {
  const { t } = useTranslation()
  const { user, refresh } = useAuth()
  const toast = useToast()
  const [name, setName] = useState(user?.fullName ?? '')
  const [phone, setPhone] = useState(user?.phone ?? '')
  const [language, setLanguage] = useState(user?.preferredLanguage ?? 'en')
  const [currentPassword, setCurrentPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  if (!user)
    return null
  return (
    <div className="mx-auto grid max-w-3xl gap-4">
      <h1 className="text-2xl font-semibold">{t('profile.title')}</h1>
      <form className="space-y-3 rounded-2xl border border-slate-200 bg-white p-5" onSubmit={(event) => { event.preventDefault(); void api('/api/auth/me', { method: 'PUT', body: JSON.stringify({ fullName: name, phone, preferredLanguage: language }) }).then(() => refresh()).then(() => toast(t('profile.saved'))) }}>
        <Field label={t('common.name')}><input className={fieldClass} value={name} onChange={(event) => setName(event.target.value)} required /></Field>
        <Field label={t('common.phone')}><input className={fieldClass} value={phone ?? ''} onChange={(event) => setPhone(event.target.value)} /></Field>
        <Field label={t('profile.language')}><select className={fieldClass} value={language} onChange={(event) => setLanguage(event.target.value)}><option value="en">{t('profile.english')}</option><option value="ar">{t('profile.arabic')}</option></select></Field>
        <button className={buttonClass}>{t('common.save')}</button>
      </form>
      <form className="space-y-3 rounded-2xl border border-slate-200 bg-white p-5" onSubmit={(event) => { event.preventDefault(); void api('/api/auth/password', { method: 'POST', body: JSON.stringify({ currentPassword, newPassword }) }).then(() => { setCurrentPassword(''); setNewPassword(''); toast(t('profile.passwordSaved')) }) }}>
        <Field label={t('profile.currentPassword')}><input className={fieldClass} type="password" value={currentPassword} onChange={(event) => setCurrentPassword(event.target.value)} required /></Field>
        <Field label={t('profile.newPassword')}><input className={fieldClass} type="password" value={newPassword} onChange={(event) => setNewPassword(event.target.value)} required /></Field>
        <p className="text-xs text-slate-500">{t('profile.passwordHint')}</p>
        <button className={buttonClass}>{t('common.save')}</button>
      </form>
    </div>
  )
}

type EnvDraft = { key: string; name: string; environment: string; hisVersion: string; isPrimary: boolean }
type OrgDraft = {
  id: number | null
  name: string
  code: string
  type: string
  city: string
  address: string
  contactName: string
  contactEmail: string
  contactPhone: string
  contractName: string
  timeZone: string
  visibility: string
  isActive: boolean
  assignedTeamId: string
  environments: EnvDraft[]
  approverIds: number[]
}

function emptyOrgDraft(): OrgDraft {
  return {
    id: null,
    name: '',
    code: '',
    type: 'Hospital',
    city: '',
    address: '',
    contactName: '',
    contactEmail: '',
    contactPhone: '',
    contractName: '',
    timeZone: 'Asia/Riyadh',
    visibility: 'AllMembers',
    isActive: true,
    assignedTeamId: '',
    environments: [{ key: crypto.randomUUID(), name: '', environment: 'Production', hisVersion: '', isPrimary: true }],
    approverIds: [],
  }
}

function orgDraftFrom(org: Organization): OrgDraft {
  return {
    id: org.id,
    name: org.name,
    code: org.code,
    type: org.type,
    city: org.city ?? '',
    address: org.address ?? '',
    contactName: org.contactName ?? '',
    contactEmail: org.contactEmail ?? '',
    contactPhone: org.contactPhone ?? '',
    contractName: org.contractName ?? '',
    timeZone: org.timeZone || 'Asia/Riyadh',
    visibility: org.ticketVisibility || 'AllMembers',
    isActive: org.isActive,
    assignedTeamId: org.assignedTeamId ? String(org.assignedTeamId) : '',
    environments: org.environments.length
      ? org.environments.map((environment) => ({
          key: String(environment.id),
          name: environment.name,
          environment: environment.environment,
          hisVersion: environment.hisVersion ?? '',
          isPrimary: environment.isPrimary,
        }))
      : [{ key: crypto.randomUUID(), name: '', environment: 'Production', hisVersion: '', isPrimary: true }],
    approverIds: (org.changeApprovers ?? []).map((person) => person.id),
  }
}

function OrganizationForm({ draft, teams, users, busy, onChange, onEnvironment, onSubmit, onCancel }: {
  draft: OrgDraft
  teams: Team[]
  users: AppUser[]
  busy: boolean
  onChange: (draft: OrgDraft) => void
  onEnvironment: (key: string, patch: Partial<EnvDraft>) => void
  onSubmit: (event: FormEvent) => void
  onCancel: () => void
}) {
  const { t } = useTranslation()
  return (
    <form className="grid gap-3 rounded-2xl border border-slate-200 bg-slate-50 p-4 md:grid-cols-2" onSubmit={onSubmit}>
      <Field label={t('common.name')}><input className={fieldClass} value={draft.name} onChange={(event) => onChange({ ...draft, name: event.target.value })} required /></Field>
      <Field label={t('orgs.code')}><input className={fieldClass} value={draft.code} onChange={(event) => onChange({ ...draft, code: event.target.value.toUpperCase() })} pattern="[A-Za-z0-9-]{2,12}" required /></Field>
      <Field label={t('common.type')}>
        <select className={fieldClass} value={draft.type} onChange={(event) => onChange({ ...draft, type: event.target.value })}>
          {['Hospital', 'Clinic', 'MedicalCenter', 'Dispensary'].map((item) => <option key={item} value={item}>{t(`orgType.${item}`)}</option>)}
        </select>
      </Field>
      <Field label={t('orgs.city')}><input className={fieldClass} value={draft.city} onChange={(event) => onChange({ ...draft, city: event.target.value })} /></Field>
      <Field label={t('orgs.address')}><input className={fieldClass} value={draft.address} onChange={(event) => onChange({ ...draft, address: event.target.value })} /></Field>
      <Field label={t('orgs.contact')}><input className={fieldClass} value={draft.contactName} onChange={(event) => onChange({ ...draft, contactName: event.target.value })} /></Field>
      <Field label={t('common.email')}><input className={fieldClass} type="email" value={draft.contactEmail} onChange={(event) => onChange({ ...draft, contactEmail: event.target.value })} /></Field>
      <Field label={t('common.phone')}><input className={fieldClass} value={draft.contactPhone} onChange={(event) => onChange({ ...draft, contactPhone: event.target.value })} /></Field>
      <Field label={t('orgs.contract')}><input className={fieldClass} value={draft.contractName} onChange={(event) => onChange({ ...draft, contractName: event.target.value })} /></Field>
      <Field label={t('orgs.timeZone')}><input className={fieldClass} value={draft.timeZone} onChange={(event) => onChange({ ...draft, timeZone: event.target.value })} required /></Field>
      <Field label={t('team.title')}>
        <select className={fieldClass} value={draft.assignedTeamId} onChange={(event) => onChange({ ...draft, assignedTeamId: event.target.value })}>
          <option value="">{t('common.optional')}</option>
          {teams.map((team) => <option key={team.id} value={team.id}>{team.name}</option>)}
        </select>
      </Field>
      <Field label={t('orgs.visibility')}>
        <select className={fieldClass} value={draft.visibility} onChange={(event) => onChange({ ...draft, visibility: event.target.value })}>
          <option value="AllMembers">{t('orgs.allMembers')}</option>
          <option value="OwnAndShared">{t('orgs.ownShared')}</option>
        </select>
      </Field>
      <div className="space-y-2 md:col-span-2">
        <div className="flex items-center justify-between gap-3">
          <h3 className="font-medium">{t('orgs.environments')}</h3>
          <button type="button" className={secondaryButtonClass} onClick={() => onChange({ ...draft, environments: [...draft.environments, { key: crypto.randomUUID(), name: '', environment: 'Testing', hisVersion: '', isPrimary: draft.environments.length === 0 }] })}>{t('orgs.addEnvironment')}</button>
        </div>
        {draft.environments.map((environment) => (
          <div key={environment.key} className="grid gap-2 rounded-xl border border-slate-200 bg-white p-3 md:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)_minmax(0,1fr)_auto]">
            <input className={fieldClass} aria-label={t('orgs.envName')} placeholder={t('orgs.envName')} value={environment.name} onChange={(event) => onEnvironment(environment.key, { name: event.target.value })} />
            <select className={fieldClass} aria-label={t('ticket.environment')} value={environment.environment} onChange={(event) => onEnvironment(environment.key, { environment: event.target.value })}>
              {['Production', 'Testing', 'Development'].map((item) => <option key={item} value={item}>{t(`environment.${item}`)}</option>)}
            </select>
            <input className={fieldClass} aria-label={t('ticket.version')} placeholder={t('ticket.version')} value={environment.hisVersion} onChange={(event) => onEnvironment(environment.key, { hisVersion: event.target.value })} />
            <div className="flex items-center gap-3">
              <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={environment.isPrimary} onChange={(event) => onEnvironment(environment.key, { isPrimary: event.target.checked })} />{t('orgs.primary')}</label>
              <button type="button" className="text-sm text-rose-700" onClick={() => onChange({ ...draft, environments: draft.environments.filter((item) => item.key !== environment.key) })}>{t('orgs.removeEnvironment')}</button>
            </div>
          </div>
        ))}
      </div>
      <div className="space-y-2 md:col-span-2">
        <h3 className="font-medium">{t('orgs.changeApprovers')}</h3>
        <p className="text-sm text-slate-500">{t('orgs.changeApproversHint')}</p>
        {users.filter((person) => person.isActive).length === 0 ? <p className="text-sm text-slate-500">{t('orgs.noApprovers')}</p> : (
          <div className="grid gap-2 sm:grid-cols-2">
            {users.filter((person) => person.isActive).map((person) => (
              <label key={person.id} className="flex items-center gap-2 rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm">
                <input
                  type="checkbox"
                  checked={draft.approverIds.includes(person.id)}
                  onChange={(event) => onChange({
                    ...draft,
                    approverIds: event.target.checked ? [...draft.approverIds, person.id] : draft.approverIds.filter((id) => id !== person.id),
                  })}
                />
                <span>{person.fullName}<span className="block text-xs text-slate-500">{person.email} · {t(`roles.${person.role}`)}</span></span>
              </label>
            ))}
          </div>
        )}
      </div>
      <label className="flex items-center gap-2 text-sm md:col-span-2">
        <input type="checkbox" checked={draft.isActive} onChange={(event) => onChange({ ...draft, isActive: event.target.checked })} />
        {t('orgs.activeOrg')}
      </label>
      <div className="flex gap-2 md:col-span-2">
        <button className={buttonClass} disabled={busy}>{t('common.save')}</button>
        <button type="button" className={secondaryButtonClass} onClick={onCancel}>{t('common.cancel')}</button>
      </div>
    </form>
  )
}

const hospitalRoles: Role[] = ['HospitalUser', 'HospitalAdmin']
const companyRoles: Role[] = ['SupportAgent', 'SupportManager', 'SystemAdmin']

function UserEditor({ person, canManageAll, currentUserId, organizations, teams, onClose, onSaved }: {
  person: AppUser
  canManageAll: boolean
  currentUserId?: number
  organizations: Organization[]
  teams: Team[]
  onClose: () => void
  onSaved: (user: AppUser) => void
}) {
  const { t } = useTranslation()
  const toast = useToast()
  const [fullName, setFullName] = useState(person.fullName)
  const [email, setEmail] = useState(person.email)
  const [phone, setPhone] = useState(person.phone ?? '')
  const [role, setRole] = useState<Role>(person.role)
  const [organizationId, setOrganizationId] = useState(person.organizationId ? String(person.organizationId) : '')
  const [supportTeamId, setSupportTeamId] = useState(person.supportTeamId ? String(person.supportTeamId) : '')
  const [language, setLanguage] = useState(person.preferredLanguage === 'ar' ? 'ar' : 'en')
  const [isActive, setIsActive] = useState(person.isActive)
  const [password, setPassword] = useState('')
  const [busy, setBusy] = useState(false)
  const isSelf = person.id === currentUserId
  const roles = canManageAll ? [...hospitalRoles, ...companyRoles] : hospitalRoles
  const hospitalRole = role === 'HospitalUser' || role === 'HospitalAdmin'

  async function save(event: FormEvent) {
    event.preventDefault()
    setBusy(true)
    try {
      const saved = await api<AppUser>(`/api/users/${person.id}`, {
        method: 'PUT',
        body: JSON.stringify({
          fullName,
          email,
          phone: phone || null,
          role,
          organizationId: hospitalRole ? Number(organizationId) : null,
          supportTeamId: hospitalRole || !supportTeamId ? null : Number(supportTeamId),
          preferredLanguage: language,
          isActive,
          password: password || null,
        }),
      })
      toast(t('admin.userSaved'))
      onSaved(saved)
    } catch (error) {
      toast(error instanceof ApiError ? error.message : t('common.error'), 'error')
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title={t('admin.editUser')} onClose={onClose}>
      <form className="grid gap-3" onSubmit={(event) => void save(event)}>
        <Field label={t('common.name')}><input className={fieldClass} value={fullName} onChange={(event) => setFullName(event.target.value)} required /></Field>
        <Field label={t('common.email')}><input className={fieldClass} type="email" value={email} onChange={(event) => setEmail(event.target.value)} required /></Field>
        <Field label={t('common.phone')}><input className={fieldClass} value={phone} onChange={(event) => setPhone(event.target.value)} /></Field>
        <Field label={t('common.role')}>
          <select className={fieldClass} value={role} disabled={isSelf} onChange={(event) => setRole(event.target.value as Role)}>
            {roles.map((item) => <option key={item} value={item}>{t(`roles.${item}`)}</option>)}
          </select>
        </Field>
        {hospitalRole && canManageAll ? (
          <Field label={t('common.organization')}>
            <select className={fieldClass} value={organizationId} onChange={(event) => setOrganizationId(event.target.value)} required>
              <option value="">{t('common.organization')}</option>
              {organizations.map((org) => <option key={org.id} value={org.id}>{org.name}</option>)}
            </select>
          </Field>
        ) : null}
        {!hospitalRole && canManageAll ? (
          <Field label={t('team.title')}>
            <select className={fieldClass} value={supportTeamId} onChange={(event) => setSupportTeamId(event.target.value)}>
              <option value="">{t('common.optional')}</option>
              {teams.map((team) => <option key={team.id} value={team.id}>{team.name}</option>)}
            </select>
          </Field>
        ) : null}
        <Field label={t('profile.language')}>
          <select className={fieldClass} value={language} onChange={(event) => setLanguage(event.target.value)}>
            <option value="en">{t('profile.english')}</option>
            <option value="ar">{t('profile.arabic')}</option>
          </select>
        </Field>
        <Field label={t('admin.newPassword')}>
          <input className={fieldClass} type="password" autoComplete="new-password" value={password} onChange={(event) => setPassword(event.target.value)} />
          <span className="block text-xs text-slate-500">{t('admin.passwordOptional')}</span>
        </Field>
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" checked={isActive} disabled={isSelf} onChange={(event) => setIsActive(event.target.checked)} />
          {t('admin.activeAccount')}
        </label>
        <div className="flex gap-2">
          <button className={buttonClass} disabled={busy}>{t('common.save')}</button>
          <button type="button" className={secondaryButtonClass} onClick={onClose}>{t('common.cancel')}</button>
        </div>
      </form>
    </Modal>
  )
}

export function OrganizationsPage() {
  const { t } = useTranslation()
  const toast = useToast()
  const { has, user } = useAuth()
  const [orgs, setOrgs] = useState<Organization[] | null>(null)
  const [teams, setTeams] = useState<Team[]>([])
  const [users, setUsers] = useState<AppUser[]>([])
  const [supportUsers, setSupportUsers] = useState<AppUser[]>([])
  const [selected, setSelected] = useState<number | null>(user?.organizationId ?? null)
  const [editing, setEditing] = useState<AppUser | null>(null)
  const [orgDraft, setOrgDraft] = useState<OrgDraft | null>(null)
  const [busy, setBusy] = useState(false)
  const [name, setName] = useState('')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [role, setRole] = useState<Role>('HospitalUser')
  const canManageUsers = has('users.manage.org') || has('users.manage.all')
  const canManageAll = has('users.manage.all')
  const canManageOrgs = has('orgs.manage')
  useEffect(() => { void api<Organization[]>('/api/organizations').then(setOrgs) }, [])
  useEffect(() => {
    if (canManageAll)
      void api<Team[]>('/api/teams').then(setTeams).catch(() => setTeams([]))
  }, [canManageAll])
  useEffect(() => {
    if (!canManageOrgs)
      return
    void api<AppUser[]>('/api/users')
      .then((rows) => setSupportUsers(rows.filter((person) => person.role === 'SupportAgent' || person.role === 'SupportManager' || person.role === 'SystemAdmin')))
      .catch(() => setSupportUsers([]))
  }, [canManageOrgs])
  const current = orgs?.find((org) => org.id === selected) ?? orgs?.[0]
  const currentId = current?.id
  useEffect(() => {
    if (!currentId || !canManageUsers)
      return
    void api<AppUser[]>(`/api/users?organizationId=${currentId}`).then(setUsers).catch(() => setUsers([]))
  }, [currentId, canManageUsers])

  function updateEnvironment(key: string, patch: Partial<EnvDraft>) {
    setOrgDraft((draft) => draft && {
      ...draft,
      environments: draft.environments.map((environment) => {
        if (patch.isPrimary && environment.key !== key)
          return { ...environment, isPrimary: false }
        return environment.key === key ? { ...environment, ...patch } : environment
      }),
    })
  }

  async function saveOrganization(event: FormEvent) {
    event.preventDefault()
    if (!orgDraft)
      return
    setBusy(true)
    try {
      const environments = orgDraft.environments
        .filter((environment) => environment.name.trim())
        .map((environment) => ({
          name: environment.name,
          environment: environment.environment,
          hisVersion: environment.hisVersion || null,
          isPrimary: environment.isPrimary,
        }))
      if (environments.length > 0 && !environments.some((environment) => environment.isPrimary))
        environments[0].isPrimary = true
      const saved = await api<Organization>(orgDraft.id ? `/api/organizations/${orgDraft.id}` : '/api/organizations', {
        method: orgDraft.id ? 'PUT' : 'POST',
        body: JSON.stringify({
          name: orgDraft.name,
          code: orgDraft.code.toUpperCase(),
          type: orgDraft.type,
          city: orgDraft.city || null,
          address: orgDraft.address || null,
          contactName: orgDraft.contactName || null,
          contactEmail: orgDraft.contactEmail || null,
          contactPhone: orgDraft.contactPhone || null,
          contractName: orgDraft.contractName || null,
          isActive: orgDraft.isActive,
          assignedTeamId: orgDraft.assignedTeamId ? Number(orgDraft.assignedTeamId) : null,
          ticketVisibility: orgDraft.visibility,
          timeZone: orgDraft.timeZone || 'Asia/Riyadh',
          environments,
          changeApproverIds: supportUsers.length
            ? orgDraft.approverIds.filter((id) => supportUsers.some((person) => person.id === id && person.isActive))
            : orgDraft.approverIds,
        }),
      })
      setOrgs(await api<Organization[]>('/api/organizations'))
      setSelected(saved.id)
      setOrgDraft(null)
      toast(t(orgDraft.id ? 'orgs.updated' : 'orgs.created'))
    } catch (error) {
      toast(error instanceof ApiError ? error.message : t('common.error'), 'error')
    } finally {
      setBusy(false)
    }
  }

  async function createUser(event: FormEvent) {
    event.preventDefault()
    if (!current)
      return
    try {
      await api('/api/users', { method: 'POST', body: JSON.stringify({ fullName: name, email, password, role, organizationId: current.id, preferredLanguage: 'en', isActive: true }) })
      setUsers(await api<AppUser[]>(`/api/users?organizationId=${current.id}`))
      setName('')
      setEmail('')
      setPassword('')
      toast(t('admin.userSaved'))
    } catch (error) {
      toast(error instanceof ApiError ? error.message : t('common.error'), 'error')
    }
  }

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-semibold">{t('orgs.title')}</h1>
        {has('orgs.manage') ? <button type="button" className={buttonClass} onClick={() => setOrgDraft((draft) => draft && draft.id == null ? null : emptyOrgDraft())}>{t('orgs.newOrg')}</button> : null}
      </div>
      {orgDraft && orgDraft.id == null && has('orgs.manage') ? (
        <OrganizationForm draft={orgDraft} teams={teams} users={supportUsers} busy={busy} onChange={setOrgDraft} onEnvironment={updateEnvironment} onSubmit={saveOrganization} onCancel={() => setOrgDraft(null)} />
      ) : null}
      {!orgs ? <Spinner /> : (
        <div className="grid gap-4 lg:grid-cols-[280px_minmax(0,1fr)]">
          <div className="space-y-2">
            {orgs.map((org) => (
              <button key={org.id} type="button" className={`w-full rounded-xl border px-3 py-3 text-start ${current?.id === org.id ? 'border-teal-600 bg-white' : 'border-slate-200 bg-white'}`} onClick={() => setSelected(org.id)}>
                <span className="block font-medium">{org.name}</span>
                <span className="text-xs text-slate-500">{org.code} · {t(`orgType.${org.type}`)} · {org.openTickets}</span>
              </button>
            ))}
          </div>
          {current ? (
            <section className="space-y-4 rounded-2xl border border-slate-200 bg-white p-5">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div>
                  <h2 className="text-xl font-semibold">{current.name}</h2>
                  <p className="text-sm text-slate-500">{current.city} · {current.contactName} · {current.contactEmail}</p>
                  <p className="mt-2 text-sm">{t('orgs.visibility')}: {current.ticketVisibility === 'AllMembers' ? t('orgs.allMembers') : t('orgs.ownShared')}</p>
                </div>
                {has('orgs.manage') ? <button type="button" className={secondaryButtonClass} onClick={() => setOrgDraft(orgDraftFrom(current))}>{t('orgs.editOrg')}</button> : null}
              </div>
              {orgDraft && orgDraft.id === current.id ? (
                <OrganizationForm draft={orgDraft} teams={teams} users={supportUsers} busy={busy} onChange={setOrgDraft} onEnvironment={updateEnvironment} onSubmit={saveOrganization} onCancel={() => setOrgDraft(null)} />
              ) : null}
              <div>
                <h3 className="font-medium">{t('orgs.changeApprovers')}</h3>
                <p className="mt-2 text-sm text-slate-500">{t('orgs.adminAlwaysApproves')}</p>
                {(current.changeApprovers ?? []).length === 0
                  ? <p className="mt-2 text-sm text-slate-500">{t('orgs.noApprovers')}</p>
                  : <ul className="mt-2 text-sm">{current.changeApprovers.map((person) => <li key={person.id}>{person.fullName} · {person.email}</li>)}</ul>}
              </div>
              <div>
                <h3 className="font-medium">{t('orgs.environments')}</h3>
                <ul className="mt-2 text-sm">{current.environments.map((environment) => <li key={environment.id}>{environment.name} · {t(`environment.${environment.environment}`)} · {environment.hisVersion}</li>)}</ul>
              </div>
              {canManageUsers ? (
                <div>
                  <h3 className="font-medium">{t('orgs.users')}</h3>
                  <ul className="mt-2 divide-y text-sm">
                    {users.map((person) => (
                      <li key={person.id} className="flex flex-wrap items-center justify-between gap-2 py-2">
                        <span>{person.fullName} · {person.email} · {t(`roles.${person.role}`)} · {person.isActive ? t('common.active') : t('common.inactive')}</span>
                        <button type="button" className={secondaryButtonClass} onClick={() => setEditing(person)}>{t('admin.editUser')}</button>
                      </li>
                    ))}
                  </ul>
                  <form className="mt-4 grid gap-2 md:grid-cols-2" onSubmit={(event) => void createUser(event)}>
                    <input className={fieldClass} placeholder={t('common.name')} value={name} onChange={(event) => setName(event.target.value)} required />
                    <input className={fieldClass} placeholder={t('common.email')} value={email} onChange={(event) => setEmail(event.target.value)} required />
                    <input className={fieldClass} type="password" autoComplete="new-password" placeholder={t('orgs.temporaryPassword')} value={password} onChange={(event) => setPassword(event.target.value)} required />
                    <select className={fieldClass} value={role} onChange={(event) => setRole(event.target.value as Role)}>
                      <option value="HospitalUser">{t('roles.HospitalUser')}</option>
                      <option value="HospitalAdmin">{t('roles.HospitalAdmin')}</option>
                    </select>
                    <button className={buttonClass}>{t('orgs.newUser')}</button>
                  </form>
                </div>
              ) : null}
            </section>
          ) : null}
        </div>
      )}
      {editing && current ? (
        <UserEditor
          person={editing}
          canManageAll={canManageAll}
          currentUserId={user?.id}
          organizations={orgs ?? []}
          teams={teams}
          onClose={() => setEditing(null)}
          onSaved={(saved) => {
            setUsers((items) => items.map((item) => item.id === saved.id ? saved : item).filter((item) => item.organizationId === current.id))
            setEditing(null)
          }}
        />
      ) : null}
    </div>
  )
}

export function TeamPage() {
  const { t } = useTranslation()
  const { has } = useAuth()
  const [teams, setTeams] = useState<Team[] | null>(null)
  const [name, setName] = useState('HIS Product Support')
  const [description, setDescription] = useState('')
  useEffect(() => { void api<Team[]>('/api/teams').then(setTeams) }, [])
  if (!teams)
    return <Spinner />
  return (
    <div className="space-y-4">
      <h1 className="text-2xl font-semibold">{t('team.title')}</h1>
      {teams.map((team) => (
        <section key={team.id} className="rounded-2xl border border-slate-200 bg-white p-5">
          <h2 className="text-lg font-semibold">{team.name}</h2>
          <p className="text-sm text-slate-500">{team.description}</p>
          <ul className="mt-3 text-sm">{team.members.map((member) => <li key={member.id}>{member.fullName} · {member.role}</li>)}</ul>
        </section>
      ))}
      {has('team.manage') ? (
        <form className="grid gap-3 rounded-2xl border border-slate-200 bg-white p-5 md:grid-cols-2" onSubmit={(event) => { event.preventDefault(); void api('/api/teams', { method: 'POST', body: JSON.stringify({ name, description, isActive: true, memberIds: [] }) }).then(() => api<Team[]>('/api/teams')).then(setTeams) }}>
          <input className={fieldClass} value={name} onChange={(event) => setName(event.target.value)} />
          <input className={fieldClass} value={description} onChange={(event) => setDescription(event.target.value)} placeholder={t('team.description')} />
          <button className={buttonClass}>{t('team.saveMembers')}</button>
        </form>
      ) : null}
    </div>
  )
}

export function SlaPage() {
  const { t } = useTranslation()
  const { user, has } = useAuth()
  const [policies, setPolicies] = useState<SlaPolicy[] | null>(null)
  const [hours, setHours] = useState<BusinessHour[]>([])
  const [monitor, setMonitor] = useState<SlaMonitor | null>(null)
  useEffect(() => {
    void api<SlaPolicy[]>('/api/sla/policies').then(setPolicies)
    void api<BusinessHour[]>('/api/sla/hours').then(setHours)
    void api<SlaMonitor>('/api/sla/monitor').then(setMonitor)
  }, [])
  if (!policies || !monitor || !user)
    return <Spinner />
  return (
    <div className="space-y-5">
      <div>
        <h1 className="text-2xl font-semibold">{t('sla.title')}</h1>
        <p className="mt-1 max-w-3xl text-sm text-slate-500">{t('sla.note')}</p>
      </div>
      <section className="overflow-x-auto rounded-2xl border border-slate-200 bg-white">
        <h2 className="px-4 py-3 font-medium">{t('sla.policies')}</h2>
        <table className="w-full min-w-[720px] text-sm">
          <thead className="text-xs uppercase text-slate-500"><tr><th className="px-3 py-2 text-start">{t('common.name')}</th><th className="px-3 py-2 text-start">{t('common.priority')}</th><th className="px-3 py-2 text-start">{t('sla.responseMinutes')}</th><th className="px-3 py-2 text-start">{t('sla.resolutionMinutes')}</th><th className="px-3 py-2 text-start">{t('sla.businessHours')}</th></tr></thead>
          <tbody>
            {policies.map((policy) => (
              <tr key={policy.id} className="border-t">
                <td className="px-3 py-2">{policy.name}</td>
                <td className="px-3 py-2">{t(`priority.${policy.priority}`)}</td>
                <td className="px-3 py-2">{has('sla.manage') ? <input className={fieldClass} type="number" defaultValue={policy.responseMinutes} onBlur={(event) => void api(`/api/sla/policies/${policy.id}`, { method: 'PUT', body: JSON.stringify({ ...policy, responseMinutes: Number(event.target.value) }) })} /> : policy.responseMinutes}</td>
                <td className="px-3 py-2">{has('sla.manage') ? <input className={fieldClass} type="number" defaultValue={policy.resolutionMinutes} onBlur={(event) => void api(`/api/sla/policies/${policy.id}`, { method: 'PUT', body: JSON.stringify({ ...policy, resolutionMinutes: Number(event.target.value) }) })} /> : policy.resolutionMinutes}</td>
                <td className="px-3 py-2">{policy.useBusinessHours ? t('common.yes') : t('common.no')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </section>
      <section className="rounded-2xl border border-slate-200 bg-white p-4">
        <h2 className="font-medium">{t('sla.hours')}</h2>
        <div className="mt-3 grid gap-2">
          {hours.map((hour, index) => (
            <div key={hour.dayOfWeek} className="grid items-center gap-2 md:grid-cols-4">
              <span>{t(`days.${hour.dayOfWeek}`)}</span>
              <input className={fieldClass} value={hour.startTime} onChange={(event) => setHours((current) => current.map((item, itemIndex) => itemIndex === index ? { ...item, startTime: event.target.value } : item))} />
              <input className={fieldClass} value={hour.endTime} onChange={(event) => setHours((current) => current.map((item, itemIndex) => itemIndex === index ? { ...item, endTime: event.target.value } : item))} />
              <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={hour.isWorkingDay} onChange={(event) => setHours((current) => current.map((item, itemIndex) => itemIndex === index ? { ...item, isWorkingDay: event.target.checked } : item))} />{t('sla.working')}</label>
            </div>
          ))}
        </div>
        {has('sla.manage') ?         <button className={`${buttonClass} mt-3`} onClick={() => void api('/api/sla/hours', { method: 'PUT', body: JSON.stringify(hours) })}>{t('sla.saveHours')}</button> : null}
      </section>
      <MonitorList title={t('sla.breached')} items={monitor.breached} timeZone={user.timeZone} />
      <MonitorList title={t('sla.warning')} items={monitor.warning} timeZone={user.timeZone} />
      <MonitorList title={t('sla.paused')} items={monitor.paused} timeZone={user.timeZone} />
    </div>
  )
}

function MonitorList({ title, items, timeZone }: { title: string; items: SlaMonitor['breached']; timeZone: string }) {
  return <section className="rounded-2xl border border-slate-200 bg-white"><h2 className="border-b px-4 py-3 font-medium">{title}</h2>{items.length === 0 ? <div className="p-4"><Empty title="—" /></div> : <TicketTable items={items} timeZone={timeZone} />}</section>
}

export function ReportsPage() {
  const { t, i18n } = useTranslation()
  const { user, has } = useAuth()
  const canChooseOrg = has('reports.all')
  const [from, setFrom] = useState(new Date(Date.now() - 30 * 86400000).toISOString().slice(0, 10))
  const [to, setTo] = useState(new Date().toISOString().slice(0, 10))
  const [organizationId, setOrganizationId] = useState('')
  const [orgs, setOrgs] = useState<Organization[]>([])
  const [report, setReport] = useState<Report | null>(null)
  useEffect(() => {
    if (canChooseOrg)
      void api<Organization[]>('/api/organizations').then(setOrgs).catch(() => setOrgs([]))
  }, [canChooseOrg])
  function query() {
    const start = new Date(`${from}T00:00:00`).toISOString()
    const end = new Date(`${to}T23:59:59`).toISOString()
    const org = organizationId ? `&organizationId=${encodeURIComponent(organizationId)}` : ''
    return `from=${encodeURIComponent(start)}&to=${encodeURIComponent(end)}${org}`
  }
  useEffect(() => { setReport(null); void api<Report>(`/api/reports?${query()}`).then(setReport) }, [from, to, organizationId])
  if (!report || !user)
    return <Spinner />
  const blocks = [
    [t('reports.firstResponse'), `${report.averageFirstResponseHours} h`],
    [t('reports.resolution'), `${report.averageResolutionHours} h`],
    [t('reports.compliance'), `${report.slaComplianceRate}%`],
    [t('reports.reopen'), `${report.reopenRate}%`],
  ]
  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <h1 className="text-2xl font-semibold">{t('reports.title')}</h1>
        <button className={secondaryButtonClass} onClick={() => void downloadCsv(`/api/reports/export?${query()}`, 'help-desk-report.csv')}>{t('common.export')}</button>
      </div>
      <div className="flex flex-wrap gap-3">
        <Field label={t('reports.from')}><input className={fieldClass} type="date" value={from} onChange={(event) => setFrom(event.target.value)} /></Field>
        <Field label={t('reports.to')}><input className={fieldClass} type="date" value={to} onChange={(event) => setTo(event.target.value)} /></Field>
        {canChooseOrg ? (
          <Field label={t('common.organization')}>
            <select className={fieldClass} value={organizationId} onChange={(event) => setOrganizationId(event.target.value)}>
              <option value="">{t('common.allOrganizations')}</option>
              {orgs.map((org) => <option key={org.id} value={org.id}>{org.name}</option>)}
            </select>
          </Field>
        ) : null}
      </div>
      <div className="grid gap-3 md:grid-cols-4">{blocks.map(([label, value]) => <div key={label} className="rounded-2xl bg-white p-4 shadow-sm"><p className="text-sm text-slate-500">{label}</p><p className="mt-1 text-2xl font-semibold">{value}</p></div>)}</div>
      <CountTable title={t('reports.byOrg')} rows={report.byOrganization} />
      <CountTable title={t('reports.byModule')} rows={report.byModule} />
      <CountTable title={t('reports.byStatus')} rows={report.byStatus.map((row) => ({ ...row, name: t(`status.${row.name}`, { defaultValue: row.name }) }))} />
      <section className="rounded-2xl border border-slate-200 bg-white p-4">
        <h2 className="font-medium">{t('reports.agents')}</h2>
        <ul className="mt-2 text-sm">{report.agents.map((agent) => <li key={agent.userId}>{agent.name}: {agent.openTickets} / {agent.resolvedTickets} / {agent.averageResolutionHours}h</li>)}</ul>
        <p className="mt-3 text-xs text-slate-400">{formatWhen(report.from, i18n.language, user.timeZone)} – {formatWhen(report.to, i18n.language, user.timeZone)}</p>
      </section>
    </div>
  )
}

function CountTable({ title, rows }: { title: string; rows: { name: string; count: number }[] }) {
  return <section className="rounded-2xl border border-slate-200 bg-white p-4"><h2 className="font-medium">{title}</h2><ul className="mt-2 text-sm">{rows.map((row) => <li key={row.name} className="flex justify-between border-b border-slate-100 py-1"><span>{row.name}</span><span>{row.count}</span></li>)}</ul></section>
}

export function AuditPage() {
  const { t, i18n } = useTranslation()
  const { user } = useAuth()
  const [q, setQ] = useState('')
  const [data, setData] = useState<Paged<AuditRow> | null>(null)
  useEffect(() => { void api<Paged<AuditRow>>(`/api/audit?q=${encodeURIComponent(q)}`).then(setData) }, [q])
  if (!user)
    return null
  return (
    <div className="space-y-4">
      <h1 className="text-2xl font-semibold">{t('audit.title')}</h1>
      <input className={fieldClass} value={q} onChange={(event) => setQ(event.target.value)} placeholder={t('common.search')} />
      {!data ? <Spinner /> : data.items.length === 0 ? <Empty title={t('audit.empty')} /> : (
        <div className="overflow-x-auto rounded-2xl border border-slate-200 bg-white">
          <table className="w-full min-w-[760px] text-sm">
            <thead className="text-xs uppercase text-slate-500"><tr><th className="px-3 py-2 text-start">{t('audit.when')}</th><th className="px-3 py-2 text-start">{t('common.name')}</th><th className="px-3 py-2 text-start">{t('audit.action')}</th><th className="px-3 py-2 text-start">{t('audit.entity')}</th><th className="px-3 py-2 text-start">{t('audit.ip')}</th></tr></thead>
            <tbody>{data.items.map((row) => <tr key={row.id} className="border-t"><td className="px-3 py-2 whitespace-nowrap">{formatWhen(row.createdAt, i18n.language, user.timeZone)}</td><td className="px-3 py-2">{row.actorName || '—'}</td><td className="px-3 py-2">{row.action}</td><td className="px-3 py-2">{row.entityType} {row.entityId}</td><td className="px-3 py-2">{row.ipAddress}</td></tr>)}</tbody>
          </table>
        </div>
      )}
    </div>
  )
}

export function AdminPage() {
  const { t } = useTranslation()
  const { user } = useAuth()
  const [settings, setSettings] = useState<Record<string, string> | null>(null)
  const [matrix, setMatrix] = useState<PermissionMatrix | null>(null)
  const [users, setUsers] = useState<AppUser[]>([])
  const [orgs, setOrgs] = useState<Organization[]>([])
  const [teams, setTeams] = useState<Team[]>([])
  const [editing, setEditing] = useState<AppUser | null>(null)
  useEffect(() => {
    void api<Record<string, string>>('/api/settings').then(setSettings)
    void api<PermissionMatrix>('/api/permissions').then(setMatrix)
    void api<AppUser[]>('/api/users').then(setUsers)
    void api<Organization[]>('/api/organizations').then(setOrgs)
    void api<Team[]>('/api/teams').then(setTeams)
  }, [])
  if (!settings || !matrix)
    return <Spinner />
  const fields: [string, string][] = [
    ['PortalName', t('admin.portalName')],
    ['DefaultTimeZone', t('admin.timeZone')],
    ['ReopenWindowDays', t('admin.reopenDays')],
    ['MaxAttachmentMb', t('admin.maxFile')],
    ['SlaWarningMinutes', t('admin.warningMinutes')],
    ['AttachmentRetentionDays', t('admin.attachmentRetention')],
    ['AuditRetentionDays', t('admin.auditRetention')],
    ['AllowHospitalReopen', t('admin.allowReopen')],
  ]
  return (
    <div className="space-y-5">
      <h1 className="text-2xl font-semibold">{t('admin.title')}</h1>
      <form className="grid gap-3 rounded-2xl border border-slate-200 bg-white p-5 md:grid-cols-2" onSubmit={(event) => { event.preventDefault(); void api('/api/settings', { method: 'PUT', body: JSON.stringify(settings) }) }}>
        <h2 className="md:col-span-2 font-medium">{t('admin.settings')}</h2>
        {fields.map(([key, label]) => <Field key={key} label={label}><input className={fieldClass} value={settings[key] ?? ''} onChange={(event) => setSettings({ ...settings, [key]: event.target.value })} /></Field>)}
        <button className={buttonClass}>{t('common.save')}</button>
      </form>
      <section className="overflow-x-auto rounded-2xl border border-slate-200 bg-white p-4">
        <h2 className="font-medium">{t('admin.users')}</h2>
        <ul className="mt-2 text-sm">
          {users.map((person) => (
            <li key={person.id} className="flex flex-wrap items-center justify-between gap-2 border-b py-2">
              <span>{person.fullName} · {person.email} · {t(`roles.${person.role}`)} · {person.organizationName || t('auth.company')} · {person.isActive ? t('common.active') : t('common.inactive')}</span>
              <button type="button" className={secondaryButtonClass} onClick={() => setEditing(person)}>{t('admin.editUser')}</button>
            </li>
          ))}
        </ul>
      </section>
      {editing ? (
        <UserEditor
          person={editing}
          canManageAll
          currentUserId={user?.id}
          organizations={orgs}
          teams={teams}
          onClose={() => setEditing(null)}
          onSaved={(saved) => {
            setUsers((items) => items.map((item) => item.id === saved.id ? saved : item))
            setEditing(null)
          }}
        />
      ) : null}
      <form className="overflow-x-auto rounded-2xl border border-slate-200 bg-white p-4" onSubmit={(event) => { event.preventDefault(); void api('/api/permissions', { method: 'PUT', body: JSON.stringify(matrix.permissions) }) }}>
        <h2 className="font-medium">{t('admin.permissions')}</h2>
        <table className="mt-3 w-full min-w-[760px] text-xs">
          <thead><tr><th className="p-2 text-start">{t('common.role')}</th>{matrix.roles.map((role) => <th key={role} className="p-2">{role}</th>)}</tr></thead>
          <tbody>
            {matrix.permissions.map((permission, index) => (
              <tr key={permission.code} className="border-t">
                <td className="p-2">{permission.code}</td>
                {matrix.roles.map((role) => (
                  <td key={role} className="p-2 text-center">
                    <input type="checkbox" checked={permission.roles.includes(role)} onChange={(event) => {
                      const roles = event.target.checked ? [...permission.roles, role] : permission.roles.filter((item) => item !== role)
                      setMatrix({ ...matrix, permissions: matrix.permissions.map((item, itemIndex) => itemIndex === index ? { ...item, roles } : item) })
                    }} />
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
        <button className={`${buttonClass} mt-3`}>{t('common.save')}</button>
      </form>
    </div>
  )
}
