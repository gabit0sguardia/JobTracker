/**
 * Estrategia de sesión (docs/SECURITY.md, sección "Gestión de tokens"):
 * - accessToken: SOLO en memoria (zustand sin persist). Ventana XSS mínima; se pierde al
 *   recargar y se recupera con un refresh silencioso durante el arranque de la app.
 * - refreshToken: respaldo en localStorage + cookie HttpOnly del backend (modo híbrido).
 *   Con dominios distintos (Cloudflare Pages ↔ MonsterASP.NET) la cookie es de terceros;
 *   cuando el navegador la bloquea (Safari/iOS, fase de eliminación de cookies de terceros),
 *   el cliente usa el token del respaldo; cuando la cookie funciona, el backend no devuelve
 *   el token en el cuerpo y el respaldo se limpia.
 *
 * sessionEpoch (v1.2): contador en memoria que incrementa en cada logout. Las renovaciones
 * asíncronas capturan la época al iniciar y DESCARTAN su resultado si la época cambió
 * (el usuario cerró sesión mientras la renovación volaba): una renovación concurrente nunca
 * restaura una sesión cerrada. No se persiste: tras recargar la página la época es 0 y el
 * refresh de respaldo se cancela porque logout limpió el refreshToken persistido.
 */
import { create } from 'zustand';
import { persist } from 'zustand/middleware';
import type { LoginResponse } from '@/types';

interface AuthState {
  accessToken: string | null;
  refreshToken: string | null;
  fullName: string | null;
  email: string | null;
  /** Época de sesión: se incrementa en cada logout; guard de renovaciones concurrentes. */
  sessionEpoch: number;
  /** Guardado solo como respaldo cuando el backend lo devuelve (modo cookie bloqueado). */
  login: (data: LoginResponse) => void;
  setAccessToken: (accessToken: string) => void;
  /** null = modo cookie confirmado (limpia el respaldo local). */
  setSession: (accessToken: string, refreshToken: string | null) => void;
  logout: () => void;
}

export const useAuthStore = create<AuthState>()(
  persist(
    (set) => ({
      accessToken: null,
      refreshToken: null,
      fullName: null,
      email: null,
      sessionEpoch: 0,
      login: (data) =>
        set({
          accessToken: data.accessToken,
          refreshToken: data.refreshToken || null,
          fullName: data.fullName,
          email: data.email,
        }),
      setAccessToken: (accessToken) => set({ accessToken }),
      setSession: (accessToken, refreshToken) =>
        set((state) => ({
          accessToken,
          refreshToken,
          fullName: state.fullName,
          email: state.email,
        })),
      logout: () =>
        set((state) => ({
          accessToken: null,
          refreshToken: null,
          fullName: null,
          email: null,
          sessionEpoch: state.sessionEpoch + 1,
        })),
    }),
    {
      name: 'jobtracker-auth',
      // El access token y la época NUNCA se persisten: solo sesión (memoria) + refresh de respaldo.
      partialize: (state) => ({ refreshToken: state.refreshToken, fullName: state.fullName, email: state.email }) as never,
    }
  )
);
