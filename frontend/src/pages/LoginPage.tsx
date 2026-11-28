import { useState, type FormEvent } from 'react'
import { Navigate } from 'react-router-dom'
import { useTranslation } from 'react-i18next'
import { ApiError } from '../api/client'
import { useAuth } from '../auth/AuthContext'
import { buttonClass, fieldClass, Field } from '../components/ui'

const accounts = [
  ['noura.ali@cityhospital.local', 'Hospital IT user'],
  ['it.admin@cityhospital.local', 'Hospital IT administrator'],
  ['layla.hassan@hissupport.local', 'Support agent'],
  ['manager@hissupport.local', 'Support manager'],
  ['admin@hissupport.local', 'System administrator'],
]

export function LoginPage() {
  const { t } = useTranslation()
  const { user, login } = useAuth()
  const [email, setEmail] = useState('noura.ali@cityhospital.local')
  const [password, setPassword] = useState('HelpDesk!2026')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  if (user)
    return <Navigate to="/app" replace />

  async function submit(event: FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError('')
    try {
      await login(email, password)
    } catch (caught) {
      setError(caught instanceof ApiError ? caught.message : t('common.error'))
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="grid min-h-screen lg:grid-cols-2">
      <section className="hidden bg-[#0e1c2f] p-12 text-white lg:flex lg:flex-col lg:justify-between">
        <div>
          <img src="/logo.png" alt="Bee Informatic Technology" className="h-16 w-auto rounded-xl bg-white px-3 py-2" />
          <h1 className="mt-8 max-w-md text-4xl font-semibold leading-tight">{t('app.name')}</h1>
          <p className="mt-4 max-w-md text-lg text-slate-300">{t('app.tagline')}</p>
        </div>
        <p className="text-sm text-slate-400">Registration · Clinical care · Laboratory · Pharmacy · Billing · NPHIES</p>
      </section>
      <section className="flex items-center justify-center px-5 py-10">
        <form onSubmit={(event) => void submit(event)} className="w-full max-w-md space-y-5">
          <img src="/logo.png" alt="Bee Informatic Technology" className="h-14 w-auto lg:hidden" />
          <div>
            <h2 className="text-2xl font-semibold">{t('auth.signIn')}</h2>
            <p className="mt-1 text-sm text-slate-500">{t('auth.welcome')}</p>
          </div>
          <Field label={t('auth.email')}>
            <input className={fieldClass} type="email" autoComplete="username" value={email} onChange={(event) => setEmail(event.target.value)} required />
          </Field>
          <Field label={t('auth.password')}>
            <input className={fieldClass} type="password" autoComplete="current-password" value={password} onChange={(event) => setPassword(event.target.value)} required />
          </Field>
          {error ? <p className="rounded-lg bg-rose-50 px-3 py-2 text-sm text-rose-700">{error}</p> : null}
          <button className={`${buttonClass} w-full`} disabled={busy}>{busy ? t('auth.signingIn') : t('auth.signIn')}</button>
          <details className="rounded-xl border border-slate-200 bg-white p-4 text-sm">
            <summary className="cursor-pointer font-medium">{t('auth.demo')}</summary>
            <p className="mt-2 text-slate-500">{t('auth.demoPassword')}</p>
            <ul className="mt-3 space-y-1 text-slate-700">
              {accounts.map(([address, label]) => <li key={address}><button type="button" className="text-teal-800 hover:underline" onClick={() => setEmail(address)}>{label}</button> · {address}</li>)}
            </ul>
          </details>
        </form>
      </section>
    </div>
  )
}
