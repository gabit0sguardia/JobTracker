import { lazy, Suspense, useEffect } from 'react';
import { BrowserRouter, Navigate, Outlet, Route, Routes } from 'react-router-dom';
import AppLayout from '@/layouts/AppLayout';
import { useAuthStore } from '@/stores/auth';
import { useUiStore, applyTheme } from '@/stores/ui';
import { Spinner } from '@/components/ui';

const LoginPage = lazy(() => import('@/pages/LoginPage'));
const DashboardPage = lazy(() => import('@/pages/DashboardPage'));
const JobOffersPage = lazy(() => import('@/pages/JobOffersPage'));
const JobOfferFormPage = lazy(() => import('@/pages/JobOfferFormPage'));
const JobOfferDetailPage = lazy(() => import('@/pages/JobOfferDetailPage'));
const ApplicationsPage = lazy(() => import('@/pages/ApplicationsPage'));
const KanbanPage = lazy(() => import('@/pages/KanbanPage'));
const CalendarPage = lazy(() => import('@/pages/CalendarPage'));
const AgentsPage = lazy(() => import('@/pages/AgentsPage'));
const SearchHistoryPage = lazy(() => import('@/pages/SearchHistoryPage'));
const ImportPage = lazy(() => import('@/pages/ImportPage'));
const StatsPage = lazy(() => import('@/pages/StatsPage'));
const SettingsPage = lazy(() => import('@/pages/SettingsPage'));

function RequireAuth() {
  const accessToken = useAuthStore((s) => s.accessToken);
  if (!accessToken) return <Navigate to="/login" replace />;
  return <Outlet />;
}

function AppRoutes() {
  const theme = useUiStore((s) => s.theme);
  useEffect(() => applyTheme(theme), [theme]);
  return (
    <Suspense fallback={<div className="flex min-h-screen items-center justify-center"><Spinner /></div>}>
      <Routes>
        <Route path="/login" element={<LoginPage />} />
        <Route element={<RequireAuth />}>
          <Route element={<AppLayout />}>
            <Route path="/" element={<DashboardPage />} />
            <Route path="/ofertas" element={<JobOffersPage />} />
            <Route path="/ofertas/nueva" element={<JobOfferFormPage />} />
            <Route path="/ofertas/nuevas" element={<JobOffersPage />} />
            <Route path="/ofertas/:id" element={<JobOfferDetailPage />} />
            <Route path="/postulaciones" element={<ApplicationsPage />} />
            <Route path="/kanban" element={<KanbanPage />} />
            <Route path="/favoritos" element={<JobOffersPage />} />
            <Route path="/entrevistas" element={<ApplicationsPage />} />
            <Route path="/calendario" element={<CalendarPage />} />
            <Route path="/agentes" element={<AgentsPage />} />
            <Route path="/busquedas" element={<SearchHistoryPage />} />
            <Route path="/importar" element={<ImportPage />} />
            <Route path="/estadisticas" element={<StatsPage />} />
            <Route path="/archivadas" element={<JobOffersPage />} />
            <Route path="/configuracion" element={<SettingsPage />} />
          </Route>
        </Route>
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </Suspense>
  );
}

export default function App() {
  return (
    <BrowserRouter>
      <AppRoutes />
    </BrowserRouter>
  );
}
