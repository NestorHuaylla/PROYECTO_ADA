const viteEnv = (import.meta as ImportMeta & { env?: Record<string, string | undefined> }).env;

export const API_BASE_URL = (viteEnv?.VITE_API_URL ?? 'http://localhost:5000/api').replace(
  /\/+$/,
  ''
);

export interface HttpRequestOptions extends Omit<RequestInit, 'body'> {
  body?: unknown;
  timeoutMs?: number;
}

export class ApiHttpError extends Error {
  readonly status: number;
  readonly payload: unknown;

  constructor(status: number, message: string, payload?: unknown) {
    super(message);
    this.name = 'ApiHttpError';
    this.status = status;
    this.payload = payload;
  }
}

async function request<T>(endpoint: string, options: HttpRequestOptions = {}): Promise<T> {
  const { body, timeoutMs = 30000, headers, ...rest } = options;
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), timeoutMs);

  const normalizedPath = endpoint.startsWith('/') ? endpoint : `/${endpoint}`;
  const url = `${API_BASE_URL}${normalizedPath}`;

  try {
    const response = await fetch(url, {
      ...rest,
      signal: controller.signal,
      headers: {
        Accept: 'application/json',
        ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}),
        ...headers,
      },
      body: body !== undefined ? JSON.stringify(body) : undefined,
    });

    const contentType = response.headers.get('content-type') ?? '';
    const parsed = contentType.includes('application/json')
      ? await response.json()
      : await response.text();

    if (!response.ok) {
      throw new ApiHttpError(
        response.status,
        `Error HTTP ${response.status} al consultar ${normalizedPath}`,
        parsed
      );
    }

    return parsed as T;
  } finally {
    clearTimeout(timer);
  }
}

export const httpClient = {
  baseUrl: API_BASE_URL,
  get: <T>(endpoint: string, options?: HttpRequestOptions) =>
    request<T>(endpoint, { ...options, method: 'GET' }),
  post: <T>(endpoint: string, body?: unknown, options?: HttpRequestOptions) =>
    request<T>(endpoint, { ...options, method: 'POST', body }),
  put: <T>(endpoint: string, body?: unknown, options?: HttpRequestOptions) =>
    request<T>(endpoint, { ...options, method: 'PUT', body }),
  patch: <T>(endpoint: string, body?: unknown, options?: HttpRequestOptions) =>
    request<T>(endpoint, { ...options, method: 'PATCH', body }),
  checkHealth: () => request<{ status: string }>('/health', { method: 'GET', timeoutMs: 3000 }),
};
