import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle } from 'lucide-react';
import { api } from '@/services/api';
import type { Application, Paged } from '@/types';
import { Badge, Card, EmptyState, Skeleton, useToast } from '@/components/ui';
import { applicationStatusLabels, kanbanColumns, priorityLabels, statusColors, enumLabel } from '@/utils/enums';

const KANBAN_PAGE_SIZE = 200;

export default function KanbanPage() {
  const qc = useQueryClient();
  const toast = useToast();
  const [dragId, setDragId] = useState<string | null>(null);
  const [optimistic, setOptimistic] = useState<Record<string, string>>({});
  const [search, setSearch] = useState('');

  const query = useQuery({
    queryKey: ['applications-kanban'],
    queryFn: () => api<Paged<Application>>(`/api/v1/applications?page=1&pageSize=${KANBAN_PAGE_SIZE}`),
  });

  const statusMutation = useMutation({
    mutationFn: ({ id, newStatus }: { id: string; newStatus: string }) =>
      api(`/api/v1/applications/${id}/status`, { method: 'PATCH', body: { status: newStatus } }),
    onSuccess: (_data, variables) => {
      toast('success', `Estado actualizado a ${enumLabel(applicationStatusLabels, variables.newStatus)}`);
      qc.invalidateQueries({ queryKey: ['applications-kanban'] });
      setOptimistic({});
    },
    onError: (e: Error) => {
      toast('error', `No se pudo actualizar: ${e.message}. Se restauró el estado anterior.`);
      qc.invalidateQueries({ queryKey: ['applications-kanban'] });
      setOptimistic({});
    },
  });

  const items = (query.data?.items ?? [])
    .map((a) => ({ ...a, effectiveStatus: (optimistic[a.id] ?? a.status) as string }))
    .filter((a) => !search || `${a.jobOfferTitle} ${a.company}`.toLowerCase().includes(search.toLowerCase()));

  const onDrop = (status: string) => {
    if (!dragId) return;
    const item = items.find((a) => a.id === dragId);
    if (!item || item.effectiveStatus === status) return;
    setOptimistic((o) => ({ ...o, [dragId]: status }));
    statusMutation.mutate({ id: dragId, newStatus: status });
    setDragId(null);
  };

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold">Tablero Kanban</h1>
        <input className="input w-56" placeholder="Filtrar oportunidades…" value={search} onChange={(e) => setSearch(e.target.value)} />
      </div>

      {query.isLoading && <div className="flex gap-3 overflow-x-auto">{kanbanColumns.map((c) => <Skeleton key={c} className="h-96 w-64" />)}</div>}

      {query.data && query.data.totalCount === 0 && (
        <Card>
          <EmptyState
            title="Sin oportunidades en el tablero"
            hint="El Kanban muestra las ofertas con seguimiento creado. Encontrá una oferta y usá el botón de postulación para agregarla aquí."
          />
        </Card>
      )}

      {query.data && query.data.totalCount > KANBAN_PAGE_SIZE && (
        <Card className="flex items-center gap-2 border-amber-300 text-sm">
          <AlertCircle size={16} className="text-amber-600" />
          Se muestran las {KANBAN_PAGE_SIZE} oportunidades más recientes de {query.data.totalCount}.
        </Card>
      )}

      <div className="flex gap-3 overflow-x-auto pb-4">
        {kanbanColumns.map((status) => {
          const columnItems = items.filter((a) => a.effectiveStatus === status);
          return (
            <div
              key={status}
              className="w-64 shrink-0 rounded-xl bg-surface-2 p-2"
              onDragOver={(e) => e.preventDefault()}
              onDrop={() => onDrop(status)}
            >
              <div className="mb-2 flex items-center justify-between px-2 py-1">
                <span className="text-sm font-semibold">{applicationStatusLabels[status]}</span>
                <Badge className="bg-line">{columnItems.length}</Badge>
              </div>
              <div className="flex max-h-[70vh] flex-col gap-2 overflow-y-auto">
                {columnItems.map((a) => (
                  <div
                    key={a.id}
                    draggable
                    onDragStart={() => setDragId(a.id)}
                    className="card cursor-grab p-3 text-sm active:cursor-grabbing"
                  >
                    <Link to={`/ofertas/${a.jobOfferId}`} className="line-clamp-2 font-medium hover:text-brand-600">{a.jobOfferTitle}</Link>
                    <p className="mt-0.5 text-xs text-ink-soft">{a.company}</p>
                    <div className="mt-2 flex items-center justify-between">
                      <Badge className={statusColors[a.effectiveStatus as keyof typeof statusColors] ?? 'bg-line'}>{enumLabel(applicationStatusLabels, a.effectiveStatus)}</Badge>
                      <span className="text-xs text-ink-soft">{enumLabel(priorityLabels, a.priority)}</span>
                    </div>
                  </div>
                ))}
                {columnItems.length === 0 && <p className="px-2 py-6 text-center text-xs text-ink-soft">Arrastrá tarjetas aquí</p>}
              </div>
            </div>
          );
        })}
      </div>
    </div>
  );
}
