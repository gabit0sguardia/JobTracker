import { NavLink, Outlet, useNavigate } from 'react-router-dom';
import {
  BarChart3, Bot, Briefcase, Calendar, Download, FileSearch, History, Inbox,
  LayoutDashboard, LogOut, Moon, Star, Settings, Sun, Trello, Users,
} from 'lucide-react';
import { useAuthStore } from '@/stores/auth';
import { useUiStore, applyTheme } from '@/stores/ui';
import { logoutApi } from '@/services/api';

const nav = [
  { to: '/', label: 'Dashboard', icon: LayoutDashboard, end: true },
  { to: '/ofertas', label: 'Ofertas laborales', icon: Briefcase, end: true },
  { to: '/ofertas/nuevas', label: 'Nuevas oportunidades', icon: Inbox, end: true },
  { to: '/postulaciones', label: 'Mis postulaciones', icon: Users, end: true },
  { to: '/kanban', label: 'Tablero Kanban', icon: Trello, end: true },
  { to: '/favoritos', label: 'Favoritos', icon: Star, end: true },
  { to: '/entrevistas', label: 'Entrevistas', icon: Calendar, end: true },
  { to: '/calendario', label: 'Calendario', icon: Calendar, end: true },
  { to: '/agentes', label: 'Agentes externos', icon: Bot, end: true },
  { to: '/busquedas', label: 'Historial de búsquedas', icon: History, end: true },
  { to: '/importar', label: 'Importar datos', icon: Download, end: true },
  { to: '/estadisticas', label: 'Estadísticas', icon: BarChart3, end: true },
  { to: '/archivadas', label: 'Archivadas', icon: FileSearch, end: true },
  { to: '/configuracion', label: 'Configuración', icon: Settings, end: true },
];

export default function AppLayout() {
  const navigate = useNavigate();
  const { fullName, email, logout } = useAuthStore();
  const { theme, setTheme } = useUiStore();

  const toggleTheme = () => {
    const next = theme === 'dark' ? 'light' : 'dark';
    setTheme(next);
    applyTheme(next);
  };

  const handleLogout = async () => {
    // v1.2: el cierre SIEMPRE avisa al backend (logoutApi), aunque el store no tenga
    // refreshToken: en modo cookie el token vive SOLO en la cookie HttpOnly y este request
    // (con credentials include + X-Requested-With) es la única vía de revocación y de
    // borrado de la cookie. En modo respaldo el refreshToken viaja en el cuerpo.
    try {
      await logoutApi();
    } catch { /* la sesión local se cierra igualmente */ }
    logout(); // limpia el store Y el refreshToken persistido: al recargar la página el
    // guard de arranque de main.tsx (if refreshToken) no re-autentica automáticamente.
    navigate('/login');
  };

  return (
    <div className="flex min-h-screen">
      {/* Sidebar escritorio */}
      <aside className="sticky top-0 hidden h-screen w-60 shrink-0 flex-col border-r border-line bg-surface lg:flex">
        <div className="flex items-center gap-2 px-5 py-5">
          <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-brand-600 text-sm font-bold text-white">JT</div>
          <div>
            <p className="text-sm font-semibold">JobTracker AI</p>
            <p className="text-xs text-ink-soft">Oportunidades laborales</p>
          </div>
        </div>
        <nav className="flex-1 space-y-0.5 overflow-y-auto px-3 pb-4">
          {nav.map(({ to, label, icon: Icon, end }) => (
            <NavLink
              key={to}
              to={to}
              end={end}
              className={({ isActive }) =>
                `flex items-center gap-3 rounded-lg px-3 py-2 text-sm transition ${
                  isActive ? 'bg-brand-50 font-medium text-brand-700 dark:bg-brand-900/30 dark:text-brand-300' : 'text-ink-soft hover:bg-surface-2 hover:text-ink'
                }`}
            >
              <Icon size={16} />
              {label}
            </NavLink>
          ))}
        </nav>
        <div className="border-t border-line px-5 py-3 text-sm">
          <p className="truncate font-medium">{fullName ?? email}</p>
          <button className="mt-1 flex items-center gap-2 text-ink-soft hover:text-red-600" onClick={handleLogout}>
            <LogOut size={14} /> Cerrar sesión
          </button>
        </div>
      </aside>

      <div className="flex min-w-0 flex-1 flex-col">
        {/* Barra superior móvil */}
        <header className="sticky top-0 z-30 flex items-center justify-between border-b border-line bg-surface px-4 py-3 lg:hidden">
          <div className="flex items-center gap-2">
            <div className="flex h-7 w-7 items-center justify-center rounded-lg bg-brand-600 text-xs font-bold text-white">JT</div>
            <span className="font-semibold">JobTracker AI</span>
          </div>
          <button className="btn-ghost" onClick={toggleTheme} aria-label="Cambiar tema">
            {theme === 'dark' ? <Sun size={16} /> : <Moon size={16} />}
          </button>
        </header>

        {/* Navegación horizontal compacta en móvil */}
        <nav className="flex gap-1 overflow-x-auto border-b border-line bg-surface px-2 py-2 lg:hidden">
          {nav.map(({ to, label, icon: Icon, end }) => (
            <NavLink
              key={to}
              to={to}
              end={end}
              className={({ isActive }) =>
                `flex shrink-0 items-center gap-1.5 rounded-full px-3 py-1.5 text-xs ${
                  isActive ? 'bg-brand-600 text-white' : 'text-ink-soft hover:bg-surface-2'
                }`}
            >
              <Icon size={13} />
              {label}
            </NavLink>
          ))}
        </nav>

        <main className="mx-auto w-full max-w-7xl flex-1 px-4 py-6 sm:px-6">
          <Outlet />
        </main>
      </div>

      {/* Botón de tema en escritorio */}
      <button className="btn-ghost fixed bottom-4 right-4 z-30 hidden shadow-lg lg:inline-flex" onClick={toggleTheme} aria-label="Cambiar tema">
        {theme === 'dark' ? <Sun size={16} /> : <Moon size={16} />}
      </button>
    </div>
  );
}
