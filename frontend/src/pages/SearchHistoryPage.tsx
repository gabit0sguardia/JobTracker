import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { api } from '@/services/api';
import type { Paged, SearchExecution } from '@/types';
import { Badge, Card, EmptyState, Pagination, Skeleton } from '@/components/ui';
import { executionStatusLabels, enumLabel } from '@/utils/enums';
import { formatDateTime, toQuery } from '@/utils/format';

const statusColors: Record<string, string> = {
  completed: 'bg-green-100 text-green-800 dark:bg-green-900/40 dark:text-green-300',
  partiallyCompleted: 'bg-amber-100 text-amber-800 dark:bg-amber-900/40 dark:text-amber-300',
  failed: 'bg-red-100 text-red-800 dark:bg-red-900/40 dark:text-red-300',
  pending: 'bg-stone-100 text-stone-700',
  running: 'bg-blue-100 text-blue-800 dark:bg-blue-900/40 dark:text-blue-300',
};

export default function SearchHistoryPage() {
  const [page, setPage] = useState(1);
  const [agentId, setAgentId] = useState('');
  const [status, setStatus] = useState('');

  const executions = useQuery({
    queryKey: ['executions', page, agentId, status],
    queryFn: () => api<Paged<SearchExecution>>(`/api/v1/search-executions${toQuery({ page, pageSize: 25, agentId: agentId || undefined, status: status || undefined })}`),
  });
  const agents = useQuery({ queryKey: ['agents'], queryFn: () => api<Array<{ id: string; name: string }>>('/api/v1/agents') });

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold">Historial de búsquedas</h1>
        <div className="flex flex-wrap gap-2">
          <select className="input w-44" value={agentId} onChange={(e) => { setAgentId(e.target.value); setPage(1); }}>
            <option value="">Todos los agentes</option>
            {(agents.data ?? []).map((a) => <option key={a.id} value={a.id}>{a.name}</option>)}
          </select>
          <select className="input w-52" value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }}>
            <option value="">Todos los estados</option>
            {Object.entries(executionStatusLabels).map(([v, l]) => <option key={v} value={v}>{l}</option>)}
          </select>
          <a className="btn-ghost" href="/api/v1/export/executions-csv" target="_blank" rel="noreferrer">Exportar CSV</a>
        </div>
      </div>

      {executions.isLoading && <Skeleton className="h-64" />}
      {executions.data && executions.data.items.length === 0 && (
        <Card><EmptyState title="Sin búsquedas registradas"
          hint="Cada ejecución informada por un agente (incluida una búsqueda exitosa sin resultados) aparece acá. Una búsqueda sin información no se considera exitosa." /></Card>
      )}

      {executions.data && executions.data.items.length > 0 && (
        <Card className="overflow-x-auto p-0">
          <table className="data">
            <thead>
              <tr>
                <th>Fecha y hora</th><th>Agente</th><th>Estado</th><th>Duración</th>
                <th>Portales</th><th>Encontradas</th><th>Recibidas</th><th>Nuevas</th><th>Actualiz.</th><th>Duplicados</th><th>Rechazadas</th><th>Errores</th>
              </tr>
            </thead>
            <tbody>
              {executions.data.items.map((e) => {
                const duration = e.finishedAt
                  ? `${Math.max(1, Math.round((new Date(e.finishedAt).getTime() - new Date(e.startedAt).getTime()) / 1000))} s`
                  : 'En curso';
                return (
                  <tr key={e.id} className="hover:bg-surface-2">
                    <td className="whitespace-nowrap">{formatDateTime(e.startedAt)}</td>
                    <td>{e.agentName}</td>
                    <td><Badge className={statusColors[e.status] ?? 'bg-line'}>{enumLabel(executionStatusLabels, e.status)}</Badge></td>
                    <td className="whitespace-nowrap">{duration}</td>
                    <td className="max-w-36 truncate">{e.portalsConsulted.join(', ') || '—'}</td>
                    <td>{e.offersFound}</td>
                    <td>{e.offersReceived}</td>
                    <td>{e.offersCreated}</td>
                    <td>{e.offersUpdated}</td>
                    <td>{e.duplicatesDetected}</td>
                    <td>{e.offersRejected}</td>
                    <td className="max-w-40 truncate" title={e.errors.join('\n')}>{e.errors.length > 0 ? e.errors.join('; ') : '—'}</td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </Card>
      )}

      {executions.data && <Pagination page={page} totalPages={executions.data.totalPages} totalCount={executions.data.totalCount} onPage={setPage} />}
    </div>
  );
}
