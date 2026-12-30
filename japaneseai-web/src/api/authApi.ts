import { resolveApiUrl } from './apiConfig'
import { translate as t } from '../i18n/language'

export interface AuthUser { id: string; email: string; displayName: string; roles: string[] }
export interface AuthProviders { google: boolean }

let csrf: Promise<string> | undefined
let pendingCurrentUser: Promise<AuthUser | null> | undefined
let cachedProviders: Promise<AuthProviders> | undefined

export function resetCsrf() { csrf = undefined }
export function resetAuthProviders() { cachedProviders = undefined }

export function authProviders(): Promise<AuthProviders> {
  cachedProviders ??= fetch(resolveApiUrl('/api/auth/providers'), { credentials: 'same-origin' })
    .then(async response => response.ok ? (await response.json() as AuthProviders) : { google: false })
    .catch(() => { cachedProviders = undefined; return { google: false } })
  return cachedProviders
}

export function googleLoginUrl(returnUrl?: string | null, rememberMe = false): string {
  const query = new URLSearchParams()
  if (returnUrl) query.set('returnUrl', returnUrl)
  if (rememberMe) query.set('rememberMe', 'true')
  const qs = query.toString()
  return resolveApiUrl('/api/auth/google/start' + (qs ? '?' + qs : ''))
}

async function csrfToken() {
  csrf ??= fetch(resolveApiUrl('/api/auth/csrf'), { credentials: 'same-origin', cache: 'no-store' }).then(async response => {
    if (!response.ok) throw new Error(t('Không tạo được phiên bảo mật. Hãy tải lại trang.'))
    return (await response.json() as { token: string }).token
  }).catch(error => { csrf = undefined; throw error })
  return csrf
}

function isInternalApiUrl(url: string) {
  return url.startsWith('/')
}

async function isCsrfErrorResponse(response: Response) {
  if (response.status !== 400) return false
  try {
    const cloned = response.clone()
    const data = await cloned.json() as { message?: string; code?: string } | null
    const msg = (data?.message ?? '').toLowerCase()
    return data?.code === 'invalid_csrf' || msg.includes('csrf') || msg.includes('antiforgery') || msg.includes('phiên bảo mật')
  } catch {
    return false
  }
}

export async function secureFetch(url: string, options: RequestInit = {}) {
  const method = (options.method ?? 'GET').toUpperCase()
  const isWrite = !['GET', 'HEAD', 'OPTIONS'].includes(method)
  const internal = isInternalApiUrl(url)

  const send = async () => {
    const headers = new Headers(options.headers)
    if (isWrite && internal) headers.set('X-CSRF-TOKEN', await csrfToken())
    return fetch(resolveApiUrl(url), { ...options, headers, credentials: internal ? 'same-origin' : options.credentials })
  }

  let response = await send()
  if (isWrite && internal && response.status === 400 && !(options.body instanceof ReadableStream) && await isCsrfErrorResponse(response)) {
    resetCsrf()
    response = await send()
  }

  if (response.status === 401 && internal && !url.startsWith('/api/auth/')) {
    window.dispatchEvent(new Event('auth-expired'))
  }
  return response
}

export async function authRequest<T>(route: string, body?: unknown): Promise<T> {
  const response = await secureFetch('/api/auth/' + route, {
    method: body === undefined ? 'GET' : 'POST',
    cache: 'no-store',
    headers: body === undefined ? {} : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  })
  if (!response.ok) {
    const data = await response.json().catch(() => null)
    throw new Error(
      response.status === 429
        ? t('Bạn thao tác quá nhanh. Hãy chờ một phút rồi thử lại.')
        : data?.message ?? (response.status === 400
          ? t('Thông tin chưa hợp lệ. Hãy kiểm tra các trường đã nhập.')
          : t('Không thực hiện được yêu cầu. Hãy thử lại.'))
    )
  }
  return response.status === 204 ? undefined as T : response.json()
}

export async function currentUser(): Promise<AuthUser | null> {
  if (!pendingCurrentUser) {
    pendingCurrentUser = fetch(resolveApiUrl('/api/auth/me'), { credentials: 'same-origin', cache: 'no-store' })
      .then(async response => {
        if (response.status === 401) return null
        if (!response.ok) throw new Error(t('Không tải được phiên đăng nhập.'))
        return response.json() as Promise<AuthUser>
      })
      .finally(() => { pendingCurrentUser = undefined })
  }
  return pendingCurrentUser
}

export async function login(email: string, password: string, rememberMe: boolean) {
  const user = await authRequest<AuthUser>('login', { email, password, rememberMe })
  resetCsrf()
  return user
}

export async function logout() {
  const response = await secureFetch('/api/auth/logout', { method: 'POST' })
  if (!response.ok && response.status !== 401) throw new Error(t('Chưa đăng xuất được. Hãy thử lại.'))
  resetCsrf()
}
