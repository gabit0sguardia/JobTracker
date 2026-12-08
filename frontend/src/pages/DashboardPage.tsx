import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import {
  AreaChart, Area, BarChart, Bar, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis,
} from 'recharts';
import { api } from '@/services/api';
import type { DashboardSummary, NamedCount, ActivityItem, TimelinePoint } from '@/types';
import { Card, EmptyState, Skeleton } from '@/components/ui';
import { formatDateTime } from '@/utils/format';
import { Bot, Briefcase, CalendarClock, Inbox, Star, Users } from 'lucide-react';

export default function DashboardPage() {
  const summary = useQuery({
    queryKey: ['dashboard-summary'],
    queryFn: () => api<DashboardSummary>('/api/v1/dashboard/summary'),
  });
  const timeline = useQuery({
    queryKey: ['dashboard-timeline', 30],
    queryFn: () => api<TimelinePoint[]>(`/api/v1/dashboard/timeline?from=${new Date(Date.now() - 30 * 864e5).toISOString()}&to=${new Date().toISOString()}`),
  });
  const technologies = useQuery({
    queryKey: ['dashboard-technologies'],
    queryFn: () => api<NamedCount[]>('/api/v1/dashboard/technologies'),
  });
  const portals = useQuery({
    queryKey: ['dashboard-portals'],
    queryFn: () => api<NamedCount[]>('/api/v1/dashboard/portals'),
  });
  const activity = useQuery({
    queryKey: ['dashboard-activity'],
    queryFn: () => api<ActivityItem[]>('/api/v1/dashboard/activity?count=10'),
  });

  if (summary.isLoading) {
    return (
      <div className="space-y-4">
        <Skeleton className="h-8 w-48" />
        <div className="grid grid-cols-2 gap-4 md:grid-cols-4">
          {Array.from({ length: 8 }).map((_, i) => <Skeleton key={i} className="h-24" />)}
        </div>
      </div>
    );
  }
  const s = summary.data!;

  const tiles = [
    { label: 'Total de ofertas', value: s.totalOffers, icon: Briefcase, to: '/ofertas' },
    { label: 'Nuevas hoy', value: s.offersToday, icon: Inbox, to: '/ofertas/nuevas' },
    { label: 'Últimas 24 h', value: s.offersLast24h, icon: Inbox, to: '/ofertas' },
    { label: 'Últimos 7 días', value: s.offersLast7d, icon: Inbox, to: '/ofertas' },
    { label: 'Pendientes de revisión', value: s.offersPendingReview, icon: Inbox, to: '/ofertas/nuevas' },
    { label: 'Favoritas', value: s.favoriteOffers, icon: Star, to: '/favoritos' },
    { label: 'Postulaciones', value: s.applicationsSent, icon: Users, to: '/postulaciones' },
    { label: 'Entrevistas pendientes', value: s.pendingInterviews, icon: CalendarClock, to: '/entrevistas' },
    { label: 'Procesos activos', value: s.activeSelectionProcesses, icon: Users, to: '/kanban' },
    { label: 'Ofertas recibidas', value: s.offersReceived, icon: Inbox, to: '/busquedas' },
    { label: 'Agentes activos', value: s.activeAgents, icon: Bot, to: '/agentes' },
    { label: 'Última búsqueda', value: s.lastSearchReceivedAt ? formatDateTime(s.lastSearchReceivedAt) : 'Sin datos', icon: CalendarClock, to: '/busquedas' },
  ];

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold">Dashboard</h1>
        {s.lastSearchReceivedAt && (
          <p className="text-sm text-ink-soft">Última búsqueda recibida: {formatDateTime(s.lastSearchReceivedAt)}</p>
        )}
      </div>

      <div className="grid grid-cols-2 gap-3 sm:grid-cols-3 md:grid-cols-4 xl:grid-cols-6">
        {tiles.map(({ label, value, icon: Icon, to }) => (
          <Link key={label} to={to} className="card flex flex-col gap-1 p-4 transition hover:border-brand-400">
            <div className="flex items-center justify-between text-ink-soft">
              <span className="text-xs font-medium">{label}</span>
              <Icon size={15} />
            </div>
            <span className="text-xl font-semibold truncate">{value}</span>
          </Link>
        ))}
      </div>

      {s.totalOffers === 0 && (
        <Card>
          <EmptyState
            title="Aún no hay ofertas registradas"
            hint="Creá un agente externo, generá su API Key y enviá la primera oferta a /api/v1/job-offers/batch. También podés importar JSON/CSV o cargarlas manualmente."
          />
        </Card>
      )}

      <div className="grid gap-4 lg:grid-cols-2">
        <Card>
          <h2 className="mb-3 text-sm font-semibold">Ofertas descubiertas y postulaciones (30 días)</h2>
          {timeline.data && timeline.data.length > 0 ? (
            <ResponsiveContainer width="100%" height={220}>
              <AreaChart data={timeline.data}>
                <CartesianGrid strokeDasharray="3 3" opacity={0.3} />
                <XAxis dataKey="date" tickFormatter={(v: string) => v.slice(5, 10)} fontSize={11} />
                <YAxis allowDecimals={false} fontSize={11} width={28} />
                <Tooltip />
                <Area dataKey="offers" name="Ofertas" stroke="#4f46e5" fill="#c7d2fe" />
                <Area dataKey="applications" name="Postulaciones" stroke="#059669" fill="#a7f3d0" />
              </AreaChart>
            </ResponsiveContainer>
          ) : <EmptyState title="Sin datos en el período" />}
        </Card>

        <Card>
          <h2 className="mb-3 text-sm font-semibold">Ofertas por tecnología</h2>
          {technologies.data && technologies.data.length > 0 ? (
            <ResponsiveContainer width="100%" height={220}>
              <BarChart data={technologies.data.slice(0, 10)}>
                <CartesianGrid strokeDasharray="3 3" opacity={0.3} />
                <XAxis dataKey="name" fontSize={10} interval={0} angle={-30} height={50} textAnchor="end" />
                <YAxis allowDecimals={false} fontSize={11} width={28} />
                <Tooltip />
                <Bar dataKey="count" name="Ofertas" fill="#6366f1" radius={[4, 4, 0, 0]} />
              </BarChart>
            </ResponsiveContainer>
          ) : <EmptyState title="Sin tecnologías registradas" />}
        </Card>

        <Card>
          <h2 className="mb-3 text-sm font-semibold">Ofertas por portal</h2>
          {portals.data && portals.data.length > 0 ? (
            <ResponsiveContainer width="100%" height={220}>
              <BarChart data={portals.data} layout="vertical">
                <CartesianGrid strokeDasharray="3 3" opacity={0.3} />
                <XAxis type="number" allowDecimals={false} fontSize={11} />
                <YAxis dataKey="name" type="category" width={110} fontSize={11} />
                <Tooltip />
                <Bar dataKey="count" name="Ofertas" fill="#0ea5e9" radius={[0, 4, 4, 0]} />
              </BarChart>
            </ResponsiveContainer>
          ) : <EmptyState title="Sin portales registrados" />}
        </Card>

        <Card>
          <h2 className="mb-3 text-sm font-semibold">Actividad reciente</h2>
          {activity.data && activity.data.length > 0 ? (
            <ul className="space-y-2 text-sm">
              {activity.data.map((a, i) => (
                <li key={i} className="flex items-start gap-2 border-b border-line pb-2 last:border-none">
                  <span className="mt-1.5 h-1.5 w-1.5 shrink-0 rounded-full bg-brand-500" aria-hidden />
                  <div className="min-w-0 flex-1">
                    <p className="truncate">{a.description}</p>
                    <p className="text-xs text-ink-soft">{formatDateTime(a.occurredAt)} · {a.type}</p>
                  </div>
                </li>
              ))}
            </ul>
          ) : <EmptyState title="Sin actividad todavía" />}
        </Card>
      </div>
    </div>
  );
}
