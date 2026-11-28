export class ApiError extends Error {
  status: number

  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

export async function api<T>(path: string, options: RequestInit = {}): Promise<T> {
  const headers = new Headers(options.headers)
  const method = (options.method ?? 'GET').toUpperCase()
  if (method !== 'GET' && method !== 'HEAD')
    headers.set('X-Requested-With', 'XMLHttpRequest')
  if (options.body && !(options.body instanceof FormData) && !headers.has('Content-Type'))
    headers.set('Content-Type', 'application/json')

  const response = await fetch(path, { ...options, headers, credentials: 'include' })
  if (response.status === 204)
    return undefined as T

  const text = await response.text()
  const data = text ? JSON.parse(text) as { error?: string; errors?: Record<string, string[]> } : null
  if (!response.ok) {
    const details = data?.errors ? Object.values(data.errors).flat().join(' ') : ''
    throw new ApiError(response.status, data?.error || details || 'Request failed')
  }
  return data as T
}

export function formatWhen(value: string | null | undefined, language: string, timeZone: string) {
  if (!value)
    return '—'
  return new Intl.DateTimeFormat(language === 'ar' ? 'ar' : 'en-GB', {
    dateStyle: 'medium',
    timeStyle: 'short',
    timeZone: timeZone || 'Asia/Riyadh',
  }).format(new Date(value))
}

export function moduleLabel(item: { moduleNameEn?: string | null; moduleNameAr?: string | null }, language: string) {
  return language === 'ar' ? item.moduleNameAr || item.moduleNameEn || '' : item.moduleNameEn || item.moduleNameAr || ''
}

export async function downloadCsv(path: string, filename: string) {
  const response = await fetch(path, { credentials: 'include' })
  if (!response.ok)
    throw new ApiError(response.status, 'Export failed')
  const blob = await response.blob()
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = filename
  link.click()
  URL.revokeObjectURL(url)
}
