import { ref } from 'vue'

const API_BASE_URL = import.meta.env.VITE_API_BASE_URL || 'http://localhost:5505'
const TOKEN_KEY = 'webAuthToken'

/**
 * checking：正在确认登录状态
 * loggedIn：已登录，显示控制台
 * loggedOut：未登录或登录已失效，转到登录页
 * notConfigured：服务端没有配置登录密码，转到登录页并说明原因
 * unavailable：连不上服务端，或服务端版本过旧，转到登录页并说明原因
 */
export type AuthState = 'checking' | 'loggedIn' | 'loggedOut' | 'notConfigured' | 'unavailable'

export const authState = ref<AuthState>('checking')

export function getAuthToken(): string {
  return uni.getStorageSync(TOKEN_KEY) || ''
}

function clearAuthToken() {
  uni.removeStorageSync(TOKEN_KEY)
}

function buildUrl(path: string) {
  return `${API_BASE_URL}${path}`
}

async function readJson(response: Response) {
  try {
    return await response.json()
  }
  catch {
    return null
  }
}

/**
 * 带登录令牌的请求。未登录或登录失效（401）时清除令牌、把状态切回未登录，并返回 null。
 */
export async function apiFetch(path: string, init: RequestInit = {}): Promise<Response | null> {
  const token = getAuthToken()
  const headers = new Headers(init.headers)
  if (token) {
    headers.set('Authorization', `Bearer ${token}`)
  }

  const response = await fetch(buildUrl(path), { ...init, headers })
  if (response.status === 401) {
    clearAuthToken()
    if (authState.value === 'loggedIn') {
      authState.value = 'loggedOut'
    }
    return null
  }
  return response
}

/** 服务端是否配置了登录密码。连不上或版本过旧时返回 null。 */
export async function fetchAuthStatus(): Promise<{ configured: boolean } | null> {
  try {
    const response = await fetch(buildUrl('/api/auth/status'))
    if (!response.ok) {
      return null
    }
    const data = await readJson(response)
    return { configured: Boolean(data?.configured) }
  }
  catch {
    return null
  }
}

/**
 * 登录页的地址。登录页是随构建产物一起发布的静态页（src/static/login.html，发布后在 static/login.html），
 * 和控制台同源；服务端地址放在 ?api= 里带过去。未登录时控制台自己不显示登录界面。
 */
export function loginPageUrl(): string {
  const page = new URL('static/login.html', location.href)
  page.searchParams.set('api', API_BASE_URL)
  const notice = authState.value === 'notConfigured' || authState.value === 'unavailable' ? authState.value : ''
  if (notice) {
    // 把刚才没进成控制台的原因带过去，登录页一打开就说明
    page.searchParams.set('state', notice)
  }
  return page.href
}

/** 去登录页。登录成功后登录页会回到控制台的根地址。 */
export function goToLoginPage(): void {
  location.replace(loginPageUrl())
}

/** 注销。网络异常时也照样清除本地令牌。 */
export async function logout(): Promise<void> {
  try {
    await apiFetch('/api/auth/logout', { method: 'POST' })
  }
  catch {
    // 服务端不可达时本地照样退出
  }
  clearAuthToken()
}

/** 确认当前的登录状态，并更新 authState。页面加载时调用。 */
export async function checkSession(): Promise<void> {
  const status = await fetchAuthStatus()
  if (!status) {
    authState.value = 'unavailable'
    return
  }

  if (!status.configured) {
    authState.value = 'notConfigured'
    return
  }

  if (getAuthToken()) {
    try {
      const response = await apiFetch('/api/auth/me')
      if (response?.ok) {
        authState.value = 'loggedIn'
        return
      }
    }
    catch {
      // 网络异常时按未登录处理，让用户重新登录
    }
  }

  clearAuthToken()
  authState.value = 'loggedOut'
}
