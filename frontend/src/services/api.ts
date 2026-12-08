/**
 * Cliente HTTP de JobTracker AI.
 *
 * Correcciones clave (CHANGELOG v1.1):
 * - doFetch lee el accessToken ACTUAL en cada ejecución (antes capturaba el token vencido y
 *   reintentaba con él después de renovar).
 * - Un solo intento de refresh por solicitud (no hay reintentos infinitos) y refresh
 *   "single-flight": todas las solicitudes concurrentes comparten la misma promesa de
 *   renovación y reintentan con el token nuevo.
 * - Refresh inválido/vencido → cierre de sesión y error 401 (sin bucles).
 * - Envía credenciales (cookie HttpOnly de refresh) y el header X-Requested-With exigido
 *   por el backend como defensa CSRF del flujo con cookie.
 */
import { useAuthStore } from '@/stores/auth';

const BASE = import.meta.env.VITE_API_BASE_URL ?? '';

export class ApiError extends Error {
  constructor(public status: number, public title: string, public detail?: string, public errors?: Record<string, string[]>) {
    super(detail || title);
  }
}

/** Promesa de renovación compartida por todas las solicitudes concurrentes (single-flight). */
let refreshing: Promise<boolean> | null = null;

async function tryRefresh(): Promise<boolean> {
  refreshing ??= (async () => {
    const { refreshToken, setSession, logout, sessionEpoch } = useAuthStore.getState();
    try {
      // El body puede ir vacío: si la cookie HttpOnly está disponible, el backend la usa.
      const res = await fetch(`${BASE}/api/v1/auth/refresh`, {
        method: 'POST',
        credentials: 'include',
        headers: {
          'Content-Type': 'application/json',
          'X-Requested-With': 'XMLHttpRequest', // defensa CSRF exigida por el backend
        },
        body: JSON.stringify({ refreshToken: refreshToken ?? '' }),
      });
      if (!res.ok) {
        logout();
        return false;
      }
      const body = (await res.json()) as { accessToken: string; refreshToken?: string | null };
      // GUARD de época: si el usuario cerró sesión mientras esta renovación volaba, el
      // resultado se descarta (no restaura una sesión cerrada).
      if (useAuthStore.getState().sessionEpoch !== sessionEpoch) {
        logout();
        return false;
      }
      // refreshToken null/ausente = modo cookie confirmado: limpiar el respaldo local.
      setSession(body.accessToken, body.refreshToken ?? null);
      return true;
    } catch {
      logout();
      return false;
    } finally {
      refreshing = null;
    }
  })();
  return refreshing;
}

/**
 * Solicitud de cierre de sesión SIEMPRE contra el backend: en modo cookie el refresh token
 * solo vive en la cookie HttpOnly (el store no lo tiene), así que este request es la única
 * vía de revocación y de borrado de la cookie. Incluye credentials (envía la cookie) y el
 * header X-Requested-With (defensa CSRF exigida por el backend). Funciona igualmente en modo
 * respaldo: envía el refreshToken del store en el cuerpo.
 */
export async function logoutApi(): Promise<{ revoked: boolean }> {
  const { refreshToken } = useAuthStore.getState();
  const res = await fetch(`${BASE}/api/v1/auth/logout`, {
    method: 'POST',
    credentials: 'include',
    headers: {
      'Content-Type': 'application/json',
      'X-Requested-With': 'XMLHttpRequest',
    },
    body: JSON.stringify({ refreshToken: refreshToken ?? '' }),
  });
  if (!res.ok) return { revoked: false };
  return (await res.json()) as { revoked: boolean };
}

interface RequestOptions {
  method?: string;
  body?: unknown;
  raw?: boolean;
  signal?: AbortSignal;
}

/** Construye la solicitud leyendo el token ACTUAL del store en cada llamada. */
function doFetch(path: string, options: RequestOptions): Promise<Response> {
  const { accessToken } = useAuthStore.getState();
  return fetch(`${BASE}${path}`, {
    method: options.method ?? 'GET',
    credentials: 'include',
    headers: {
      ...(options.body !== undefined ? { 'Content-Type': 'application/json' } : {}),
      ...(accessToken ? { Authorization: `Bearer ${accessToken}` } : {}),
    },
    body: options.body !== undefined ? JSON.stringify(options.body) : undefined,
    signal: options.signal,
  });
}

async function throwApiError(res: Response, path: string): Promise<never> {
  let title = `Error ${res.status}`;
  let detail: string | undefined;
  let errors: Record<string, string[]> | undefined;
  try {
    const problem = await res.json();
    title = problem.title ?? title;
    detail = problem.detail;
    errors = problem.errors;
  } catch {
    /* respuesta sin cuerpo JSON */
  }
  if (res.status === 401 && path !== '/api/v1/auth/login') {
    useAuthStore.getState().logout();
  }
  throw new ApiError(res.status, title, detail, errors);
}

export async function api<T>(path: string, options: RequestOptions = {}): Promise<T> {
  let res = await doFetch(path, options);

  // Un único intento de renovación por solicitud; el reintento usa el token nuevo
  // porque doFetch lo lee nuevamente del store.
  if (res.status === 401 && path !== '/api/v1/auth/login' && path !== '/api/v1/auth/refresh') {
    if (await tryRefresh()) {
      res = await doFetch(path, options);
      if (res.status === 401) {
        // El token recién renovado tampoco sirvió: cerrar sesión y no reintentar más.
        useAuthStore.getState().logout();
        await throwApiError(res, path);
      }
    } else if (res.status === 401) {
      await throwApiError(res, path);
    }
  }

  if (options.raw) return res as unknown as T;

  if (!res.ok) {
    await throwApiError(res, path);
  }
  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}

export const apiBase = BASE;
