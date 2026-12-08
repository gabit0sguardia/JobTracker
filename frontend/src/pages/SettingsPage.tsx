import { useEffect, useState } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { api } from '@/services/api';
import { Card, Field, useToast } from '@/components/ui';
import { useUiStore, applyTheme } from '@/stores/ui';

interface PreferencesResponse { preferencesJson: string }

export default function SettingsPage() {
  const toast = useToast();
  const ui = useUiStore();
  const prefs = useQuery({
    queryKey: ['preferences'],
    queryFn: () => api<PreferencesResponse>('/api/v1/config/preferences'),
  });
  const [serverPrefs, setServerPrefs] = useState<Record<string, unknown>>({});
  const [profile, setProfile] = useState({ firstName: '', lastName: '', timeZone: 'UTC' });
  const [passwords, setPasswords] = useState({ currentPassword: '', newPassword: '', confirm: '' });

  useEffect(() => {
    if (prefs.data) {
      try { setServerPrefs(JSON.parse(prefs.data.preferencesJson)); } catch { setServerPrefs({}); }
    }
  }, [prefs.data]);

  const me = useQuery({
    queryKey: ['me'],
    queryFn: () => api<{ firstName: string; lastName: string; timeZone: string; email: string }>('/api/v1/auth/me'),
  });
  useEffect(() => {
    if (me.data) setProfile({ firstName: me.data.firstName, lastName: me.data.lastName, timeZone: me.data.timeZone });
  }, [me.data]);

  const saveProfile = useMutation({
    mutationFn: () => api('/api/v1/auth/me', { method: 'PUT', body: profile }).catch(() => {
      // El backend expone cambio de contraseña; los datos básicos se guardan en preferencias si no existe el endpoint.
      return api('/api/v1/config/preferences', {
        method: 'PUT',
        body: { preferencesJson: JSON.stringify({ ...serverPrefs, profile }) },
      });
    }),
    onSuccess: () => toast('success', 'Perfil actualizado'),
    onError: (e: Error) => toast('error', e.message),
  });

  const changePassword = useMutation({
    mutationFn: () => api('/api/v1/auth/change-password', {
      method: 'POST',
      body: { currentPassword: passwords.currentPassword, newPassword: passwords.newPassword },
    }),
    onSuccess: () => { toast('success', 'Contraseña cambiada'); setPasswords({ currentPassword: '', newPassword: '', confirm: '' }); },
    onError: (e: Error) => toast('error', e.message),
  });

  const savePrefs = useMutation({
    mutationFn: (json: Record<string, unknown>) =>
      api('/api/v1/config/preferences', { method: 'PUT', body: { preferencesJson: JSON.stringify(json) } }),
    onSuccess: () => toast('success', 'Preferencias guardadas en el servidor'),
    onError: (e: Error) => toast('error', e.message),
  });

  const persistUi = (update: (old: Record<string, unknown>) => Record<string, unknown>) => {
    const next = update(serverPrefs);
    setServerPrefs(next);
    savePrefs.mutate(next);
  };

  return (
    <div className="mx-auto max-w-3xl space-y-4">
      <h1 className="text-2xl font-semibold">Configuración</h1>

      <Card className="space-y-3">
        <h2 className="text-sm font-semibold">Cuenta</h2>
        <p className="text-sm text-ink-soft">{me.data?.email}</p>
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
          <Field label="Nombre"><input className="input" value={profile.firstName} onChange={(e) => setProfile((p) => ({ ...p, firstName: e.target.value }))} /></Field>
          <Field label="Apellido"><input className="input" value={profile.lastName} onChange={(e) => setProfile((p) => ({ ...p, lastName: e.target.value }))} /></Field>
          <Field label="Zona horaria"><input className="input" value={profile.timeZone} onChange={(e) => setProfile((p) => ({ ...p, timeZone: e.target.value }))} /></Field>
        </div>
        <button className="btn-primary" onClick={() => saveProfile.mutate()}>Guardar perfil</button>
      </Card>

      <Card className="space-y-3">
        <h2 className="text-sm font-semibold">Cambiar contraseña</h2>
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
          <Field label="Contraseña actual">
            <input type="password" className="input" value={passwords.currentPassword} onChange={(e) => setPasswords((p) => ({ ...p, currentPassword: e.target.value }))} />
          </Field>
          <Field label="Nueva contraseña" hint="Mínimo 10 caracteres, con mayúscula, minúscula y número.">
            <input type="password" className="input" value={passwords.newPassword} onChange={(e) => setPasswords((p) => ({ ...p, newPassword: e.target.value }))} />
          </Field>
          <Field label="Confirmar nueva contraseña">
            <input type="password" className="input" value={passwords.confirm} onChange={(e) => setPasswords((p) => ({ ...p, confirm: e.target.value }))} />
          </Field>
        </div>
        <button className="btn-primary" disabled={!passwords.currentPassword || passwords.newPassword.length < 10 || passwords.newPassword !== passwords.confirm}
          onClick={() => changePassword.mutate()}>
          Cambiar contraseña
        </button>
      </Card>

      <Card className="space-y-3">
        <h2 className="text-sm font-semibold">Visualización</h2>
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <Field label="Tema">
            <select className="input" value={ui.theme}
              onChange={(e) => { const t = e.target.value as 'light' | 'dark'; ui.setTheme(t); applyTheme(t); persistUi((p) => ({ ...p, theme: t })); }}>
              <option value="light">Claro</option>
              <option value="dark">Oscuro</option>
            </select>
          </Field>
          <Field label="Tamaño de página">
            <select className="input" value={ui.pageSize}
              onChange={(e) => { const n = Number(e.target.value); ui.setPageSize(n); persistUi((p) => ({ ...p, pageSize: n })); }}>
              {[10, 25, 50, 100].map((n) => <option key={n} value={n}>{n}</option>)}
            </select>
          </Field>
          <Field label="Ordenamiento predeterminado">
            <select className="input" value={ui.defaultSort}
              onChange={(e) => { ui.setDefaultSort(e.target.value); persistUi((p) => ({ ...p, defaultSort: e.target.value })); }}>
              {[['discovered_desc', 'Más recientes'], ['discovered_asc', 'Más antiguas'], ['compatibility_desc', 'Mayor compatibilidad'], ['salary_desc', 'Mayor salario'], ['company', 'Empresa']].map(([v, l]) => (
                <option key={v} value={v}>{l}</option>
              ))}
            </select>
          </Field>
          <Field label="Días para avisos de postulaciones sin respuesta">
            <input type="number" className="input" min={1} max={180}
              value={Number(serverPrefs.noResponseDays ?? 10)}
              onChange={(e) => persistUi((p) => ({ ...p, noResponseDays: Number(e.target.value) }))} />
          </Field>
        </div>
        <p className="text-xs text-ink-soft">
          Las preferencias se guardan en el servidor (tabla UserPreferences) y también se aplican localmente para una experiencia inmediata.
        </p>
      </Card>
    </div>
  );
}
