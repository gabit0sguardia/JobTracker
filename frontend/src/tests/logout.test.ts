import { beforeEach, describe, expect, it, vi } from 'vitest';
import { api, logoutApi } from '@/services/api';
import { useAuthStore } from '@/stores/auth';

type FetchMock = ReturnType<typeof vi.fn>;

function jsonResponse(status: number, body: unknown) {
  return {
    ok: status >= 200 && status < 300,
    status,
    json: async () => body,
  } as Response;
}

/** Extrar headers de un RequestInit simulado. */
function headersOf(init?: RequestInit): Record<string, string> {
  return (init?.headers ?? {}) as Record<string, string>;
}

describe('logout — modo cookie HttpOnly (el store NO tiene refreshToken)', () => {
  let fetchMock: FetchMock;

  beforeEach(() => {
    vi.restoreAllMocks();
    useAuthStore.getState().logout();
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  it('logoutApi llama SIEMPRE al backend aunque no haya refreshToken en el store', async () => {
    // Modo cookie puro: sin refresh token en memoria ni respaldo (el token solo vive en la cookie).
    useAuthStore.setState({ accessToken: 'a-token', refreshToken: null, email: 'e@x.com' });

    fetchMock.mockImplementation(async (url: string, init?: RequestInit) => {
      if (url.endsWith('/api/v1/auth/logout')) {
        expect(init?.credentials).toBe('include'); // envía la cookie HttpOnly
        expect(headersOf(init)['X-Requested-With']).toBe('XMLHttpRequest'); // defensa CSRF
        // El cuerpo puede ir vacío: el backend usa la cookie.
        expect(JSON.parse(String(init?.body)).refreshToken).toBe('');
        return jsonResponse(200, { revoked: true });
      }
      return jsonResponse(404, { title: 'no' });
    });

    const result = await logoutApi();
    expect(result.revoked).toBe(true);
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it('logout() limpia el store y sube la época: al recargar la página no hay re-autenticación automática', () => {
    useAuthStore.setState({ accessToken: 'a', refreshToken: null, email: 'e@x.com', sessionEpoch: 0 });
    const epochBefore = useAuthStore.getState().sessionEpoch;
    useAuthStore.getState().logout();
    const s = useAuthStore.getState();
    expect(s.accessToken).toBeNull();
    expect(s.refreshToken).toBeNull();
    expect(s.email).toBeNull();
    // El guard de arranque de main.tsx (if (refreshToken)) ya no se cumple: sin
    // refreshToken persistido, recargar la página NO dispara refresh silencioso.
    expect(s.refreshToken).toBeNull();
    expect(s.sessionEpoch).toBe(epochBefore + 1);
  });
});

describe('logout — modo respaldo (LocalStorage)', () => {
  let fetchMock: FetchMock;

  beforeEach(() => {
    vi.restoreAllMocks();
    useAuthStore.getState().logout();
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  it('envía el refreshToken del store en el cuerpo (revocación server-side del respaldo)', async () => {
    useAuthStore.setState({ accessToken: 'a', refreshToken: 'refresh-respaldo', email: 'e@x.com' });
    fetchMock.mockImplementation(async (url: string, init?: RequestInit) => {
      expect(init?.credentials).toBe('include');
      expect(headersOf(init)['X-Requested-With']).toBe('XMLHttpRequest');
      expect(JSON.parse(String(init?.body)).refreshToken).toBe('refresh-respaldo');
      return jsonResponse(200, { revoked: true });
    });
    const result = await logoutApi();
    expect(result.revoked).toBe(true);
    useAuthStore.getState().logout();
    expect(useAuthStore.getState().refreshToken).toBeNull();
  });

  it('si el backend falla, la sesión local se cierra igualmente (sin access token vivo)', async () => {
    useAuthStore.setState({ accessToken: 'a', refreshToken: 'r' });
    fetchMock.mockImplementation(async () => jsonResponse(500, { title: 'error' }));
    await expect(logoutApi()).resolves.toEqual({ revoked: false });
    useAuthStore.getState().logout();
    expect(useAuthStore.getState().accessToken).toBeNull();
    expect(useAuthStore.getState().refreshToken).toBeNull();
  });
});

describe('logout — renovación concurrente NO restaura una sesión cerrada', () => {
  let fetchMock: FetchMock;

  beforeEach(() => {
    vi.restoreAllMocks();
    useAuthStore.getState().logout();
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  it('una renovación en vuelo cuyo resultado llega después del logout se descarta (guard de época)', async () => {
    useAuthStore.setState({ accessToken: 'vencido', refreshToken: 'refresh-guardado', sessionEpoch: 0 });
    let resolveRefresh: (value: Response) => void = () => undefined;
    fetchMock.mockImplementation(async (url: string) => {
      if (url.endsWith('/api/v1/auth/refresh')) {
        // La renovación queda "en vuelo" hasta que el test la libera tras el logout.
        await new Promise<Response>((r) => { resolveRefresh = r; });
        return jsonResponse(200, { accessToken: 'token-nuevo', refreshToken: null });
      }
      return jsonResponse(401, { title: 'No autorizado' });
    });

    const promise = api('/api/v1/job-offers'); // dispara el 401 → tryRefresh en vuelo
    // Esperar a que la renovación esté en vuelo, cerrar sesión, liberar la renovación.
    await vi.waitFor(() => expect(resolveRefresh).not.toBeNull());
    const epochBefore = useAuthStore.getState().sessionEpoch;
    useAuthStore.getState().logout();
    resolveRefresh(jsonResponse(200, { accessToken: 'token-nuevo', refreshToken: null }));

    await expect(promise).rejects.toBeTruthy();
    const s = useAuthStore.getState();
    // La sesión NO se restaura: tokens vacíos y época incrementada (una vez por el logout
    // del test + una por el guard de la renovación).
    expect(s.accessToken).toBeNull();
    expect(s.refreshToken).toBeNull();
    expect(s.sessionEpoch).toBeGreaterThan(epochBefore);
  });
});
