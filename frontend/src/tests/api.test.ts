import { beforeEach, describe, expect, it, vi } from 'vitest';
import { api, ApiError } from '@/services/api';
import { useAuthStore } from '@/stores/auth';

type FetchMock = ReturnType<typeof vi.fn>;

/** Helper: rutas/headers de cada fetch simulado. */
function callInfo(init?: RequestInit) {
  const headers = (init?.headers ?? {}) as Record<string, string>;
  return { auth: headers.Authorization, xrw: headers['X-Requested-With'] };
}

function jsonResponse(status: number, body: unknown) {
  return {
    ok: status >= 200 && status < 300,
    status,
    json: async () => body,
  } as Response;
}

describe('api.ts — renovación de tokens', () => {
  let fetchMock: FetchMock;

  beforeEach(() => {
    vi.restoreAllMocks();
    useAuthStore.getState().logout();
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  it('Token vencido → renovación exitosa → reintento con el token NUEVO (no el vencido)', async () => {
    useAuthStore.getState().setSession('token-vencido', 'refresh-guardado');
    fetchMock.mockImplementation(async (url: string, init?: RequestInit) => {
      const { auth } = callInfo(init);
      if (url.endsWith('/api/v1/auth/refresh')) {
        return jsonResponse(200, { accessToken: 'token-nuevo', refreshToken: null }); // modo cookie: sin token en el cuerpo
      }
      if (auth === 'Bearer token-nuevo') return jsonResponse(200, { ok: true });
      return jsonResponse(401, { title: 'No autorizado' }); // token vencido
    });

    const result = await api<{ ok: boolean }>('/api/v1/job-offers');

    expect(result.ok).toBe(true);
    // El primer intento usó el token vencido; el reintento usó el nuevo.
    const dataCalls = fetchMock.mock.calls.filter((c) => String(c[0]).includes('/api/v1/job-offers'));
    expect(dataCalls).toHaveLength(2);
    expect(callInfo(dataCalls[0][1]).auth).toBe('Bearer token-vencido');
    expect(callInfo(dataCalls[1][1]).auth).toBe('Bearer token-nuevo');
    // Modo cookie confirmado: el respaldo local se limpió.
    expect(useAuthStore.getState().accessToken).toBe('token-nuevo');
    expect(useAuthStore.getState().refreshToken).toBeNull();
  });

  it('Múltiples solicitudes concurrentes comparten UNA sola renovación (single-flight)', async () => {
    useAuthStore.getState().setSession('vencido', 'refresh-guardado');
    let refreshCalls = 0;
    fetchMock.mockImplementation(async (url: string, init?: RequestInit) => {
      const { auth } = callInfo(init);
      if (url.endsWith('/api/v1/auth/refresh')) {
        refreshCalls++;
        // La renovación tarda un poco para que las dos solicitudes la alcancen en paralelo.
        await new Promise((r) => setTimeout(r, 20));
        return jsonResponse(200, { accessToken: 'token-nuevo', refreshToken: null });
      }
      return auth === 'Bearer token-nuevo'
        ? jsonResponse(200, { ok: true })
        : jsonResponse(401, { title: 'No autorizado' });
    });

    const [a, b] = await Promise.all([
      api<{ ok: boolean }>('/api/v1/job-offers'),
      api<{ ok: boolean }>('/api/v1/applications'),
    ]);

    expect(a.ok).toBe(true);
    expect(b.ok).toBe(true);
    expect(refreshCalls).toBe(1);
  });

  it('Refresh token inválido → cierre de sesión y error 401 sin reintentos adicionales', async () => {
    useAuthStore.getState().setSession('vencido', 'refresh-invalido');
    fetchMock.mockImplementation(async (url: string) => {
      if (url.endsWith('/api/v1/auth/refresh')) return jsonResponse(401, { title: 'No autorizado' });
      return jsonResponse(401, { title: 'No autorizado' });
    });

    await expect(api('/api/v1/job-offers')).rejects.toMatchObject({ status: 401 });
    const refreshCalls = fetchMock.mock.calls.filter((c) => String(c[0]).includes('/api/v1/auth/refresh'));
    expect(refreshCalls).toHaveLength(1);
    // La petición de refresh incluyó el header anti-CSRF exigido por el backend.
    expect(callInfo(refreshCalls[0][1]).xrw).toBe('XMLHttpRequest');
    const state = useAuthStore.getState();
    expect(state.accessToken).toBeNull();
    expect(state.refreshToken).toBeNull();
    expect(state.email).toBeNull();
  });

  it('Cierre de sesión: limpia access token, refresh token y datos de usuario', () => {
    useAuthStore.getState().login({
      accessToken: 'a', refreshToken: 'r', userId: 'u', email: 'e@x.com',
      fullName: 'Nombre', accessTokenExpiresAt: new Date().toISOString(),
    });
    expect(useAuthStore.getState().accessToken).toBe('a');
    useAuthStore.getState().logout();
    const s = useAuthStore.getState();
    expect(s.accessToken).toBeNull();
    expect(s.refreshToken).toBeNull();
    expect(s.fullName).toBeNull();
    expect(s.email).toBeNull();
  });

  it('Ausencia de reintentos infinitos: 401 persistente tras renovar → exactamente 2 solicitudes + 1 refresh', async () => {
    useAuthStore.getState().setSession('vencido', 'refresh-guardado');
    fetchMock.mockImplementation(async (url: string) => {
      if (url.endsWith('/api/v1/auth/refresh')) return jsonResponse(200, { accessToken: 'token-nuevo', refreshToken: null });
      return jsonResponse(401, { title: 'No autorizado' }); // incluso el token nuevo es rechazado
    });

    await expect(api('/api/v1/job-offers')).rejects.toBeInstanceOf(ApiError);
    const dataCalls = fetchMock.mock.calls.filter((c) => !String(c[0]).includes('/api/v1/auth/refresh'));
    const refreshCalls = fetchMock.mock.calls.filter((c) => String(c[0]).includes('/api/v1/auth/refresh'));
    expect(dataCalls).toHaveLength(2); // intento original + único reintento
    expect(refreshCalls).toHaveLength(1);
  });

  it('Sin access token: la solicitud no envía Authorization y se renueva si hay sesión guardada', async () => {
    // Acceso en memoria vacío (p. ej. tras recargar la página) pero con refresh de respaldo.
    useAuthStore.setState({ accessToken: null, refreshToken: 'refresh-guardado' });
    fetchMock.mockImplementation(async (url: string, init?: RequestInit) => {
      const { auth } = callInfo(init);
      if (url.endsWith('/api/v1/auth/refresh')) return jsonResponse(200, { accessToken: 'token-nuevo', refreshToken: null });
      if (url.endsWith('/api/v1/auth/me') && auth === 'Bearer token-nuevo')
        return jsonResponse(200, { id: 'u', email: 'e@x.com' });
      return jsonResponse(401, { title: 'No autorizado' });
    });

    const me = await api<{ id: string }>('/api/v1/auth/me');
    expect(me.id).toBe('u');
    const firstDataCall = fetchMock.mock.calls.filter((c) => !String(c[0]).includes('/api/v1/auth/refresh'))[0];
    expect(callInfo(firstDataCall[1]).auth).toBeUndefined();
  });

  it('Login no dispara renovación ni reintento: los 401 del propio login se propagan', async () => {
    fetchMock.mockImplementation(() => jsonResponse(401, { title: 'Credenciales inválidas' }));
    await expect(api('/api/v1/auth/login', { method: 'POST', body: { email: 'a@b.c', password: 'x' } }))
      .rejects.toMatchObject({ status: 401 });
    const refreshCalls = fetchMock.mock.calls.filter((c) => String(c[0]).includes('/api/v1/auth/refresh'));
    expect(refreshCalls).toHaveLength(0);
  });
});
