export function resolveApiBaseUrl(rawApiUrl = import.meta.env.VITE_API_URL as string | undefined): string {
  const trimmed = rawApiUrl?.trim();
  if (!trimmed) {
    return import.meta.env.DEV ? '/api' : 'http://localhost:5111/api';
  }

  if (trimmed.startsWith('/')) {
    const cleaned = trimmed.replace(/\/+$/, '');
    return cleaned || '/api';
  }

  try {
    const parsed = new URL(trimmed);
    const cleanedPath = parsed.pathname.replace(/\/+$/, '');
    return cleanedPath ? `${parsed.origin}${cleanedPath}` : `${parsed.origin}/api`;
  } catch {
    return trimmed.replace(/\/+$/, '');
  }
}

const BASE_URL = resolveApiBaseUrl();
export const TOKEN_KEY = 'ooad_jwt_token';

export function getAuthToken(): string | null {
  return localStorage.getItem(TOKEN_KEY);
}

export function setAuthToken(token: string | null): void {
  if (token) {
    localStorage.setItem(TOKEN_KEY, token);
  } else {
    localStorage.removeItem(TOKEN_KEY);
  }
}

export function isApiNetworkError(err: unknown): boolean {
  if (err instanceof TypeError) return true;
  if (err instanceof Error) {
    const msg = err.message.toLowerCase();
    return (
      msg.includes('failed to fetch') ||
      msg.includes('networkerror') ||
      msg.includes('load failed') ||
      msg.includes('err_connection_refused') ||
      msg.includes('network request failed')
    );
  }
  return false;
}

export async function request<T>(endpoint: string, options?: RequestInit): Promise<T> {
  const url = `${BASE_URL}${endpoint.startsWith('/') ? endpoint : `/${endpoint}`}`;
  const token = getAuthToken();

  const headers: Record<string, string> = {
    'Content-Type': 'application/json',
    ...(token ? { Authorization: `Bearer ${token}` } : {}),
    ...((options?.headers as Record<string, string>) || {}),
  };

  const response = await fetch(url, {
    cache: 'no-store',
    ...options,
    headers,
  });

  // Đọc response body dưới dạng text đúng 1 lần duy nhất để tránh lỗi stream already read
  const responseText = await response.text();
  let data: unknown = null;

  if (responseText) {
    try {
      data = JSON.parse(responseText) as unknown;
    } catch {
      data = responseText;
    }
  }

  if (!response.ok) {
    let errorMessage = response.statusText;
    let errorType: string | undefined;

    if (data) {
      if (typeof data === 'object' && data !== null) {
        const obj = data as Record<string, unknown>;
        errorType = typeof obj.type === 'string' ? obj.type : undefined;
        if (typeof obj.message === 'string' && obj.message) {
          errorMessage = obj.message;
        } else if (typeof obj.title === 'string' && obj.title) {
          errorMessage = obj.title;
        } else {
          errorMessage = JSON.stringify(data);
        }
      } else if (typeof data === 'string') {
        errorMessage = data;
      }
    }

    if (response.status === 401 || (response.status === 403 && errorType === 'AccountLocked')) {
      setAuthToken(null);
      localStorage.removeItem('ooad_api_user');
      window.dispatchEvent(new CustomEvent('dfgym:auth-invalidated', { detail: { message: errorMessage } }));
    }

    throw new Error(errorMessage || `API Error [${response.status}]`);
  }

  if (response.status === 204 || !responseText) {
    return {} as T;
  }

  return data as T;
}
