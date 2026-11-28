import { createContext, useContext, useState, type FormEvent, type ReactNode } from 'react'
import { X } from 'lucide-react'

export const fieldClass = 'w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm outline-none transition focus:border-teal-700 focus:ring-2 focus:ring-teal-100'
export const buttonClass = 'inline-flex items-center justify-center gap-2 rounded-lg bg-teal-700 px-3.5 py-2 text-sm font-medium text-white transition hover:bg-teal-800 disabled:cursor-not-allowed disabled:opacity-50'
export const secondaryButtonClass = 'inline-flex items-center justify-center gap-2 rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-sm font-medium text-slate-800 transition hover:bg-slate-50 disabled:opacity-50'
export const dangerButtonClass = 'inline-flex items-center justify-center gap-2 rounded-lg bg-rose-700 px-3.5 py-2 text-sm font-medium text-white hover:bg-rose-800 disabled:opacity-50'

const statusStyles: Record<string, string> = {
  New: 'bg-slate-100 text-slate-700',
  Open: 'bg-sky-100 text-sky-800',
  InProgress: 'bg-indigo-100 text-indigo-800',
  WaitingForCustomer: 'bg-amber-100 text-amber-900',
  Escalated: 'bg-rose-100 text-rose-800',
  Resolved: 'bg-emerald-100 text-emerald-800',
  Closed: 'bg-zinc-200 text-zinc-700',
  Reopened: 'bg-orange-100 text-orange-800',
  Critical: 'bg-rose-100 text-rose-800',
  High: 'bg-orange-100 text-orange-800',
  Medium: 'bg-amber-100 text-amber-900',
  Low: 'bg-slate-100 text-slate-700',
  Breached: 'bg-rose-100 text-rose-800',
  Warning: 'bg-amber-100 text-amber-900',
  Paused: 'bg-sky-100 text-sky-800',
  Met: 'bg-emerald-100 text-emerald-800',
  OnTrack: 'bg-teal-50 text-teal-800',
  None: 'bg-slate-100 text-slate-500',
}

export function Badge({ value, label }: { value: string; label: string }) {
  return <span className={`inline-flex rounded-full px-2 py-0.5 text-xs font-medium ${statusStyles[value] ?? 'bg-slate-100 text-slate-700'}`}>{label}</span>
}

export function Spinner() {
  return <div className="mx-auto h-8 w-8 animate-spin rounded-full border-2 border-teal-700 border-t-transparent" role="status" />
}

export function Empty({ title, body }: { title: string; body?: string }) {
  return (
    <div className="rounded-xl border border-dashed border-slate-300 bg-white px-6 py-12 text-center">
      <p className="font-medium text-slate-800">{title}</p>
      {body ? <p className="mt-1 text-sm text-slate-500">{body}</p> : null}
    </div>
  )
}

export function Modal({ title, children, onClose }: { title: string; children: ReactNode; onClose: () => void }) {
  return (
    <div className="fixed inset-0 z-50 flex items-end justify-center bg-slate-950/40 p-4 sm:items-center" role="dialog" aria-modal="true">
      <div className="max-h-[90vh] w-full max-w-lg overflow-auto rounded-2xl bg-white p-5 shadow-xl">
        <div className="mb-4 flex items-start justify-between gap-4">
          <h2 className="text-lg font-semibold">{title}</h2>
          <button type="button" className="rounded-lg p-1 text-slate-500 hover:bg-slate-100" onClick={onClose} aria-label="Close">
            <X size={18} />
          </button>
        </div>
        {children}
      </div>
    </div>
  )
}

type ToastItem = { id: number; message: string; tone: 'ok' | 'error' }
const ToastContext = createContext<(message: string, tone?: 'ok' | 'error') => void>(() => undefined)

export function ToastProvider({ children }: { children: ReactNode }) {
  const [items, setItems] = useState<ToastItem[]>([])
  function push(message: string, tone: 'ok' | 'error' = 'ok') {
    const id = Date.now()
    setItems((current) => [...current, { id, message, tone }])
    window.setTimeout(() => setItems((current) => current.filter((item) => item.id !== id)), 4000)
  }
  return (
    <ToastContext.Provider value={push}>
      {children}
      <div className="fixed bottom-4 end-4 z-50 flex w-[min(100%-2rem,22rem)] flex-col gap-2">
        {items.map((item) => (
          <div key={item.id} className={`rounded-xl px-4 py-3 text-sm text-white shadow-lg ${item.tone === 'error' ? 'bg-rose-700' : 'bg-slate-900'}`}>
            {item.message}
          </div>
        ))}
      </div>
    </ToastContext.Provider>
  )
}

export function useToast() {
  return useContext(ToastContext)
}

export function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <label className="block space-y-1.5 text-sm">
      <span className="font-medium text-slate-700">{label}</span>
      {children}
    </label>
  )
}

export function onSubmit(handler: () => Promise<void> | void) {
  return (event: FormEvent) => {
    event.preventDefault()
    void handler()
  }
}
