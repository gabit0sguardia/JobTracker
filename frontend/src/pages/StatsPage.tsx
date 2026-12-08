import { useQuery } from '@tanstack/react-query';
import { BarChart, Bar, CartesianGrid, Funnel, FunnelChart, LabelList, PieChart, Pie, Cell, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { api } from '@/services/api';
import type { NamedCount, FunnelStage, TimelinePoint } from '@/types';
import { Card, EmptyState, Skeleton } from '@/components/ui';
import { applicationStatusLabels, seniorityLabels, workModeLabels, enumLabel } from '@/utils/enums';

const COLORS = ['#6366f1', '#0ea5e9', '#10b981', '#f59e0b', '#ef4444', '#8b5cf6', '#ec4899', '#14b8a6'];

export default function StatsPage() {
  const funnel = useQuery({ queryKey: ['funnel'], queryFn: () => api<FunnelStage[]>('/api/v1/dashboard/application-funnel') });
  const timeline = useQuery({
    queryKey: ['stats-timeline-90'],
    queryFn: () => api<TimelinePoint[]>(`/api/v1/dashboard/timeline?from=${new Date(Date.now() - 90 * 864e5).toISOString()}&to=${new Date().toISOString()}`),
  });
  const status = useQuery({ queryKey: ['stats-status'], queryFn: () => api<NamedCount[]>('/api/v1/dashboard/statistics?type=status') });
  const seniority = useQuery({ queryKey: ['stats-seniority'], queryFn: () => api<NamedCount[]>('/api/v1/dashboard/statistics?type=seniority') });
  const company = useQuery({ queryKey: ['stats-company'], queryFn: () => api<NamedCount[]>('/api/v1/dashboard/statistics?type=company') });
  const agents = useQuery({ queryKey: ['stats-agents'], queryFn: () => api<NamedCount[]>('/api/v1/dashboard/statistics?type=agent') });

  const translate = (type: string, data?: NamedCount[]): NamedCount[] | undefined => data?.map((d) => ({
    ...d,
    name: type === 'seniority' ? enumLabel(seniorityLabels, d.name)
      : type === 'workmode' ? enumLabel(workModeLabels, d.name)
      : type === 'status' ? enumLabel(applicationStatusLabels, d.name)
      : d.name,
  }));

  return (
    <div className="space-y-4">
      <h1 className="text-2xl font-semibold">Estadísticas</h1>

      <div className="grid gap-4 lg:grid-cols-2">
        <Card>
          <h2 className="mb-3 text-sm font-semibold">Embudo de selección</h2>
          {funnel.isLoading ? <Skeleton className="h-64" /> : funnel.data?.some((s) => s.count > 0) ? (
            <ResponsiveContainer width="100%" height={260}>
              <FunnelChart>
                <Tooltip />
                <Funnel dataKey="count" data={funnel.data}>
                  <LabelList position="right" fill="#64748b" stroke="none" dataKey="stage" fontSize={11} />
                </Funnel>
              </FunnelChart>
            </ResponsiveContainer>
          ) : <EmptyState title="Sin postulaciones todavía" />}
        </Card>

        <Card>
          <h2 className="mb-3 text-sm font-semibold">Evolución de postulaciones (90 días)</h2>
          {timeline.isLoading ? <Skeleton className="h-64" /> : timeline.data?.some((p) => p.applications > 0) ? (
            <ResponsiveContainer width="100%" height={260}>
              <BarChart data={timeline.data}>
                <CartesianGrid strokeDasharray="3 3" opacity={0.3} />
                <XAxis dataKey="date" tickFormatter={(v: string) => v.slice(5, 10)} fontSize={10} interval={9} />
                <YAxis allowDecimals={false} fontSize={11} width={28} />
                <Tooltip />
                <Bar dataKey="applications" name="Postulaciones" fill="#10b981" radius={[4, 4, 0, 0]} />
              </BarChart>
            </ResponsiveContainer>
          ) : <EmptyState title="Sin postulaciones en el período" />}
        </Card>

        <Card>
          <h2 className="mb-3 text-sm font-semibold">Ofertas por estado de postulación</h2>
          {status.data && status.data.length > 0 ? (
            <ResponsiveContainer width="100%" height={260}>
              <PieChart>
                <Pie data={translate('status', status.data)} dataKey="count" nameKey="name" outerRadius={100} label={(d: { name: string }) => d.name} fontSize={11}>
                  {status.data.map((_, i) => <Cell key={i} fill={COLORS[i % COLORS.length]} />)}
                </Pie>
                <Tooltip />
              </PieChart>
            </ResponsiveContainer>
          ) : <EmptyState title="Sin datos" />}
        </Card>

        <Card>
          <h2 className="mb-3 text-sm font-semibold">Ofertas por seniority</h2>
          {seniority.data && seniority.data.length > 0 ? (
            <ResponsiveContainer width="100%" height={260}>
              <BarChart data={translate('seniority', seniority.data)}>
                <CartesianGrid strokeDasharray="3 3" opacity={0.3} />
                <XAxis dataKey="name" fontSize={10} interval={0} angle={-20} height={50} textAnchor="end" />
                <YAxis allowDecimals={false} fontSize={11} width={28} />
                <Tooltip />
                <Bar dataKey="count" name="Ofertas" fill="#6366f1" radius={[4, 4, 0, 0]} />
              </BarChart>
            </ResponsiveContainer>
          ) : <EmptyState title="Sin datos" />}
        </Card>

        <Card>
          <h2 className="mb-3 text-sm font-semibold">Comparación de rendimiento de agentes</h2>
          {agents.data && agents.data.length > 0 ? (
            <ResponsiveContainer width="100%" height={260}>
              <BarChart data={agents.data}>
                <CartesianGrid strokeDasharray="3 3" opacity={0.3} />
                <XAxis dataKey="name" fontSize={10} interval={0} angle={-20} height={50} textAnchor="end" />
                <YAxis allowDecimals={false} fontSize={11} width={28} />
                <Tooltip />
                <Bar dataKey="count" name="Ofertas aportadas" fill="#0ea5e9" radius={[4, 4, 0, 0]} />
              </BarChart>
            </ResponsiveContainer>
          ) : <EmptyState title="Sin datos de agentes" />}
        </Card>

        <Card>
          <h2 className="mb-3 text-sm font-semibold">Ofertas por empresa (top 15)</h2>
          {company.data && company.data.length > 0 ? (
            <ResponsiveContainer width="100%" height={260}>
              <BarChart data={company.data} layout="vertical">
                <CartesianGrid strokeDasharray="3 3" opacity={0.3} />
                <XAxis type="number" allowDecimals={false} fontSize={11} />
                <YAxis dataKey="name" type="category" width={120} fontSize={10} />
                <Tooltip />
                <Bar dataKey="count" name="Ofertas" fill="#8b5cf6" radius={[0, 4, 4, 0]} />
              </BarChart>
            </ResponsiveContainer>
          ) : <EmptyState title="Sin datos" />}
        </Card>
      </div>
    </div>
  );
}
