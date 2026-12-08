import { useMemo, useState } from 'react';
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Archive, ArchiveRestore, Eye, ExternalLink, Filter, Grid3X3, LayoutList, List, Send, Star, Trash2, X,
} from 'lucide-react';
import { api } from '@/services/api';
import type { JobOffer, Paged } from '@/types';
import {
  Badge, Card, ConfirmDialog, EmptyState, Pagination, Skeleton, useToast,
} from '@/components/ui';
import {
  applicationStatusLabels, statusColors, priorityLabels, seniorityLabels, workModeLabels,
  employmentTypeLabels, verificationLabels, enumLabel,
} from '@/utils/enums';
import { formatDate, formatSalary, toQuery } from '@/utils/format';
import { useUiStore } from '@/stores/ui';

type ViewMode = 'table' | 'cards' | 'compact';

const columnDefs = [
  { key: 'published', label: 'Fecha publicación' },
  { key: 'discovered', label: 'Fecha descubrimiento' },
  { key: 'title', label: 'Puesto' },
  { key: 'company', label: 'Empresa' },
  { key: 'seniority', label: 'Seniority' },
  { key: 'technologies', label: 'Tecnologías' },
  { key: 'location', label: 'Ubicación' },
  { key: 'workMode', label: 'Modalidad' },
  { key: 'employmentType', label: 'Contratación' },
  { key: 'salary', label: 'Salario' },
  { key: 'portal', label: 'Portal' },
  { key: 'agents', label: 'Agentes' },
  { key: 'compatibility', label: 'Compatibilidad' },
  { key: 'verification', label: 'Verificación' },
  { key: 'status', label: 'Estado' },
  { key: 'priority', label: 'Prioridad' },
  { key: 'favorite', label: 'Favorito' },
];

export default function JobOffersPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const location = useLocation();
  const navigate = useNavigate();
  const qc = useQueryClient();
  const toast = useToast();
  const { pageSize, defaultSort, visibleColumns, setVisibleColumns } = useUiStore();
  const [view, setView] = useState<ViewMode>('table');
  const [showFilters, setShowFilters] = useState(false);
  const [showColumns, setShowColumns] = useState(false);
  const [searchInput, setSearchInput] = useState(searchParams.get('search') ?? '');
  const [toArchive, setToArchive] = useState<JobOffer | null>(null);
  const [toDelete, setToDelete] = useState<JobOffer | null>(null);

  const archived = location.pathname === '/archivadas';
  const favoritesOnly = location.pathname === '/favoritos';
  const nuevasOnly = location.pathname === '/ofertas/nuevas';

  const filters = useMemo(() => ({
    search: searchParams.get('search') ?? '',
    company: searchParams.get('company') ?? '',
    technology: searchParams.get('technology') ?? '',
    portal: searchParams.get('portal') ?? '',
    seniority: searchParams.get('seniority') ?? '',
    workMode: searchParams.get('workMode') ?? '',
    employmentType: searchParams.get('employmentType') ?? '',
    verificationStatus: searchParams.get('verificationStatus') ?? '',
    minCompatibility: searchParams.get('minCompatibility') ?? '',
    minSalary: searchParams.get('minSalary') ?? '',
    sortBy: searchParams.get('sortBy') ?? defaultSort,
  }), [searchParams, defaultSort]);

  const page = Number(searchParams.get('page') ?? '1');
  const query = useQuery({
    queryKey: ['job-offers', { ...filters, page, pageSize, archived, favoritesOnly, nuevasOnly }],
    queryFn: () => api<Paged<JobOffer>>(`/api/v1/job-offers${toQuery({
      ...filters,
      page,
      pageSize,
      archived,
      favoritesOnly: favoritesOnly || undefined,
      applicationStatus: nuevasOnly ? 'new' : undefined,
    })}`),
  });

  const invalidate = () => qc.invalidateQueries({ queryKey: ['job-offers'] });

  const favoriteMutation = useMutation({
    mutationFn: async (offer: JobOffer) => {
      if (offer.applicationId) {
        await api(`/api/v1/applications/${offer.applicationId}/favorite`, { method: 'PATCH', body: { favorite: !offer.isFavorite } });
        return;
      }
      const created = await api<{ id: string }>('/api/v1/applications', { method: 'POST', body: { jobOfferId: offer.id } });
      await api(`/api/v1/applications/${created.id}/favorite`, { method: 'PATCH', body: { favorite: true } });
    },
    onSuccess: () => { toast('success', 'Favorito actualizado'); invalidate(); },
    onError: (e: Error) => toast('error', e.message),
  });

  const archiveMutation = useMutation({
    mutationFn: (offer: JobOffer) =>
      api(`/api/v1/job-offers/${offer.id}/${archived ? 'restore' : 'archive'}`, { method: 'PATCH' }),
    onSuccess: () => { toast('success', archived ? 'Oferta restaurada' : 'Oferta archivada'); invalidate(); },
    onError: (e: Error) => toast('error', e.message),
  });

  const deleteMutation = useMutation({
    mutationFn: (offer: JobOffer) => api(`/api/v1/job-offers/${offer.id}`, { method: 'DELETE' }),
    onSuccess: () => { toast('success', 'Oferta eliminada'); invalidate(); },
    onError: (e: Error) => toast('error', e.message),
  });

  const applyMutation = useMutation({
    mutationFn: (offer: JobOffer) =>
      api('/api/v1/applications', { method: 'POST', body: { jobOfferId: offer.id, priority: 'medium' } }),
    onSuccess: () => {
      toast('success', 'Postulación creada como Nueva. Confirmá "Me postulé" cuando envíes tu candidatura.');
      invalidate();
    },
    onError: (e: Error) => toast('error', e.message),
  });

  const setFilter = (key: string, value: string) => {
    const next = new URLSearchParams(searchParams);
    if (value) next.set(key, value); else next.delete(key);
    next.delete('page');
    setSearchParams(next, { replace: true });
  };

  const items = query.data?.items ?? [];
  const columns = visibleColumns.filter((c) => columnDefs.some((d) => d.key === c));

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold">
          {archived ? 'Ofertas archivadas' : favoritesOnly ? 'Favoritos' : nuevasOnly ? 'Nuevas oportunidades' : 'Ofertas laborales'}
        </h1>
        <div className="flex flex-wrap items-center gap-2">
          <input
            className="input w-56"
            placeholder="Buscar… (mín. 3 caracteres)"
            value={searchInput}
            onChange={(e) => setSearchInput(e.target.value)}
            onKeyDown={(e) => e.key === 'Enter' && setFilter('search', searchInput)}
            aria-label="Buscar ofertas"
          />
          <button className="btn-ghost" onClick={() => setFilter('search', searchInput)}>Buscar</button>
          <button className="btn-ghost" onClick={() => setShowFilters(!showFilters)}><Filter size={15} /> Filtros</button>
          <div className="flex rounded-lg border border-line">
            {([['table', LayoutList], ['cards', Grid3X3], ['compact', List]] as const).map(([mode, Icon]) => (
              <button key={mode} aria-label={`Vista ${mode}`} className={`p-2 ${view === mode ? 'bg-brand-600 text-white rounded-lg' : 'text-ink-soft'}`} onClick={() => setView(mode)}>
                <Icon size={16} />
              </button>
            ))}
          </div>
          <a className="btn-ghost" href={`/api/v1/export/csv${toQuery({ ...filters, page: 1, pageSize: 100 })}`} target="_blank" rel="noreferrer">Exportar CSV</a>
        </div>
      </div>

      {showFilters && (
        <Card className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
          {([
            ['company', 'Empresa'], ['technology', 'Tecnología'], ['portal', 'Portal'],
            ['minSalary', 'Salario mínimo'], ['minCompatibility', 'Compatibilidad mínima (0-100)'],
          ] as const).map(([key, label]) => (
            <label key={key} className="block">
              <span className="mb-1 block text-xs font-medium text-ink-soft">{label}</span>
              <input className="input" value={filters[key]} onChange={(e) => setFilter(key, e.target.value)} />
            </label>
          ))}
          {([
            ['seniority', 'Seniority', { '': 'Todos', trainee: 'Trainee', junior: 'Junior', semiSenior: 'Semi Senior', senior: 'Senior', lead: 'Lead', architect: 'Arquitecto', notSpecified: 'No especificado' }],
            ['workMode', 'Modalidad', { '': 'Todas', remote: 'Remoto', hybrid: 'Híbrido', onSite: 'Presencial', notSpecified: 'No especificado' }],
            ['employmentType', 'Contratación', { '': 'Todos', fullTime: 'Tiempo completo', partTime: 'Medio tiempo', permanent: 'Permanente', contractor: 'Contratista', freelance: 'Freelance', internship: 'Pasantía', temporary: 'Temporal', notSpecified: 'No especificado' }],
            ['verificationStatus', 'Verificación', { '': 'Todas', verifiedActive: 'Verificada activa', pendingVerification: 'Pendiente', unreachable: 'Inaccesible', expired: 'Vencida', removed: 'Eliminada' }],
            ['sortBy', 'Ordenar por', { '': 'Más recientes', discovered_asc: 'Más antiguas', compatibility_desc: 'Mayor compatibilidad', compatibility_asc: 'Menor compatibilidad', salary_desc: 'Mayor salario', company: 'Empresa', title: 'Puesto', updated_desc: 'Última actualización' }],
          ] as const).map(([key, label, options]) => (
            <label key={key} className="block">
              <span className="mb-1 block text-xs font-medium text-ink-soft">{label}</span>
              <select className="input" value={filters[key]} onChange={(e) => setFilter(key, e.target.value)}>
                {Object.entries(options).map(([v, l]) => <option key={v} value={v}>{l}</option>)}
              </select>
            </label>
          ))}
          <div className="flex items-end">
            <button className="btn-ghost" onClick={() => { setSearchParams({}, { replace: true }); setSearchInput(''); }}>
              <X size={14} /> Limpiar filtros
            </button>
          </div>
        </Card>
      )}

      {query.isLoading && <div className="space-y-2">{Array.from({ length: 6 }).map((_, i) => <Skeleton key={i} className="h-10" />)}</div>}

      {query.data && items.length === 0 && (
        <Card><EmptyState title="No hay ofertas para mostrar" hint="Ajustá los filtros, importá datos o esperá el primer envío de tus agentes externos." /></Card>
      )}

      {items.length > 0 && (
        <>
          <div className="flex justify-end">
            <button className="btn-ghost text-xs" onClick={() => setShowColumns(!showColumns)}>Columnas visibles</button>
          </div>
          {showColumns && (
            <Card className="flex flex-wrap gap-2">
              {columnDefs.map(({ key, label }) => (
                <label key={key} className="flex items-center gap-1.5 text-xs">
                  <input
                    type="checkbox"
                    checked={columns.includes(key)}
                    onChange={(e) =>
                      setVisibleColumns(e.target.checked ? [...visibleColumns, key] : visibleColumns.filter((c) => c !== key))}
                  />
                  {label}
                </label>
              ))}
            </Card>
          )}
        </>
      )}

      {/* Vista tabla */}
      {items.length > 0 && view === 'table' && (
        <Card className="overflow-x-auto p-0">
          <table className="data">
            <thead>
              <tr>
                {columns.map((c) => <th key={c}>{columnDefs.find((d) => d.key === c)?.label}</th>)}
                <th>Acciones</th>
              </tr>
            </thead>
            <tbody>
              {items.map((o) => (
                <tr key={o.id} className="hover:bg-surface-2">
                  {columns.includes('published') && <td className="whitespace-nowrap">{formatDate(o.publishedAt)}</td>}
                  {columns.includes('discovered') && <td className="whitespace-nowrap">{formatDate(o.firstDiscoveredAt)}</td>}
                  {columns.includes('title') && (
                    <td className="max-w-64"><Link className="font-medium hover:text-brand-600" to={`/ofertas/${o.id}`}>{o.title}</Link></td>
                  )}
                  {columns.includes('company') && <td>{o.company}</td>}
                  {columns.includes('seniority') && <td className="whitespace-nowrap">{enumLabel(seniorityLabels, o.seniority)}</td>}
                  {columns.includes('technologies') && (
                    <td className="max-w-52">
                      <div className="flex flex-wrap gap-1">
                        {o.technologies.slice(0, 4).map((t) => <Badge key={t} className="bg-brand-50 text-brand-700 dark:bg-brand-900/40 dark:text-brand-300">{t}</Badge>)}
                        {o.technologies.length > 4 && <Badge>+{o.technologies.length - 4}</Badge>}
                      </div>
                    </td>
                  )}
                  {columns.includes('location') && <td>{o.location ?? '—'}</td>}
                  {columns.includes('workMode') && <td className="whitespace-nowrap">{enumLabel(workModeLabels, o.workMode)}</td>}
                  {columns.includes('employmentType') && <td className="whitespace-nowrap">{enumLabel(employmentTypeLabels, o.employmentType)}</td>}
                  {columns.includes('salary') && <td className="whitespace-nowrap">{formatSalary(o.salaryMinimum, o.salaryMaximum, o.salaryCurrency)}</td>}
                  {columns.includes('portal') && <td>{o.portal}</td>}
                  {columns.includes('agents') && <td className="max-w-40 truncate">{o.agents.join(', ') || '—'}</td>}
                  {columns.includes('compatibility') && <td>{o.compatibilityScore != null ? `${o.compatibilityScore}%` : '—'}</td>}
                  {columns.includes('verification') && <td className="whitespace-nowrap text-xs">{enumLabel(verificationLabels, o.verificationStatus)}</td>}
                  {columns.includes('status') && (
                    <td>
                      {o.applicationStatus
                        ? <Badge className={statusColors[o.applicationStatus]}>{enumLabel(applicationStatusLabels, o.applicationStatus)}</Badge>
                        : <span className="text-ink-soft">Sin seguimiento</span>}
                    </td>
                  )}
                  {columns.includes('priority') && <td>{o.priority ? enumLabel(priorityLabels, o.priority) : '—'}</td>}
                  {columns.includes('favorite') && (
                    <td>
                      <button
                        aria-label={o.isFavorite ? 'Quitar de favoritos' : 'Marcar como favorita'}
                        onClick={() => favoriteMutation.mutate(o)}
                        className={o.isFavorite ? 'text-amber-500' : 'text-ink-soft'}
                      >
                        <Star size={15} fill={o.isFavorite ? 'currentColor' : 'none'} />
                      </button>
                    </td>
                  )}
                  <td>
                    <Actions offer={o}
                      onFavorite={() => favoriteMutation.mutate(o)}
                      onArchive={() => setToArchive(o)}
                      onDelete={() => setToDelete(o)}
                      onApply={() => applyMutation.mutate(o)} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      )}

      {/* Vista tarjetas */}
      {items.length > 0 && view === 'cards' && (
        <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
          {items.map((o) => (
            <Card key={o.id} className="flex flex-col gap-2">
              <div className="flex items-start justify-between gap-2">
                <Link to={`/ofertas/${o.id}`} className="font-semibold hover:text-brand-600">{o.title}</Link>
                <button aria-label="Favorito" onClick={() => favoriteMutation.mutate(o)} className={o.isFavorite ? 'text-amber-500' : 'text-ink-soft'}>
                  <Star size={16} fill={o.isFavorite ? 'currentColor' : 'none'} />
                </button>
              </div>
              <p className="text-sm text-ink-soft">{o.company} · {o.location ?? 'Sin ubicación'} · {enumLabel(workModeLabels, o.workMode)}</p>
              <div className="flex flex-wrap gap-1">
                {o.technologies.slice(0, 6).map((t) => <Badge key={t} className="bg-brand-50 text-brand-700 dark:bg-brand-900/40 dark:text-brand-300">{t}</Badge>)}
              </div>
              <p className="text-xs text-ink-soft">{formatSalary(o.salaryMinimum, o.salaryMaximum, o.salaryCurrency)} · {o.portal} · descubierta {formatDate(o.firstDiscoveredAt)}</p>
              <div className="mt-auto flex items-center justify-between pt-2">
                {o.applicationStatus
                  ? <Badge className={statusColors[o.applicationStatus]}>{enumLabel(applicationStatusLabels, o.applicationStatus)}</Badge>
                  : <span className="text-xs text-ink-soft">Sin seguimiento</span>}
                <Actions offer={o} onFavorite={() => favoriteMutation.mutate(o)} onArchive={() => setToArchive(o)} onDelete={() => setToDelete(o)} onApply={() => applyMutation.mutate(o)} />
              </div>
            </Card>
          ))}
        </div>
      )}

      {/* Vista lista compacta */}
      {items.length > 0 && view === 'compact' && (
        <Card className="p-0">
          <ul className="divide-y divide-line">
            {items.map((o) => (
              <li key={o.id} className="flex items-center gap-3 px-4 py-2.5 text-sm hover:bg-surface-2">
                <button aria-label="Favorito" onClick={() => favoriteMutation.mutate(o)} className={o.isFavorite ? 'text-amber-500' : 'text-ink-soft'}>
                  <Star size={14} fill={o.isFavorite ? 'currentColor' : 'none'} />
                </button>
                <Link to={`/ofertas/${o.id}`} className="min-w-0 flex-1 truncate font-medium hover:text-brand-600">{o.title}</Link>
                <span className="hidden w-40 truncate text-ink-soft sm:block">{o.company}</span>
                <span className="hidden w-24 text-ink-soft md:block">{o.portal}</span>
                {o.applicationStatus && <Badge className={statusColors[o.applicationStatus]}>{enumLabel(applicationStatusLabels, o.applicationStatus)}</Badge>}
                <Actions offer={o} onFavorite={() => favoriteMutation.mutate(o)} onArchive={() => setToArchive(o)} onDelete={() => setToDelete(o)} onApply={() => applyMutation.mutate(o)} compact />
              </li>
            ))}
          </ul>
        </Card>
      )}

      {query.data && query.data.totalCount > 0 && (
        <Pagination page={page} totalPages={query.data.totalPages} totalCount={query.data.totalCount}
          onPage={(p) => { const next = new URLSearchParams(searchParams); next.set('page', String(p)); setSearchParams(next); }} />
      )}

      <ConfirmDialog open={!!toArchive} onClose={() => setToArchive(null)} onConfirm={() => toArchive && archiveMutation.mutate(toArchive)}
        title={archived ? 'Restaurar oferta' : 'Archivar oferta'}
        message={archived ? `¿Restaurar "${toArchive?.title}" al listado principal?` : `¿Archivar "${toArchive?.title}"? Podés restaurarla desde "Archivadas".`}
        confirmLabel={archived ? 'Restaurar' : 'Archivar'} />
      <ConfirmDialog open={!!toDelete} onClose={() => setToDelete(null)} onConfirm={() => toDelete && deleteMutation.mutate(toDelete)}
        title="Eliminar oferta" message={`¿Eliminar definitivamente "${toDelete?.title}"? Esta acción no se puede deshacer.`} />

      <button className="btn-primary fixed bottom-5 right-5 z-30 shadow-lg lg:hidden" onClick={() => navigate('/ofertas/nueva')}>
        + Oferta
      </button>
    </div>
  );
}

function Actions({ offer, onFavorite, onArchive, onDelete, onApply, compact }: {
  offer: JobOffer; onFavorite: () => void; onArchive: () => void; onDelete: () => void; onApply: () => void; compact?: boolean;
}) {
  return (
    <div className={`flex items-center gap-1 ${compact ? '' : 'justify-end'}`}>
      <Link to={`/ofertas/${offer.id}`} className="p-1.5 text-ink-soft hover:text-brand-600" title="Ver detalle"><Eye size={15} /></Link>
      <a href={offer.applicationUrl ?? offer.originalUrl} target="_blank" rel="noreferrer" className="p-1.5 text-ink-soft hover:text-brand-600"
        title={offer.applicationUrl ? 'Ir a postularme (no cambia el estado)' : 'Ver publicación original'}>
        <ExternalLink size={15} />
      </a>
      {!offer.applicationId && !offer.applicationStatus && (
        <button onClick={onApply} className="p-1.5 text-ink-soft hover:text-emerald-600" title="Crear seguimiento de postulación"><Send size={15} /></button>
      )}
      <button onClick={onFavorite} className="p-1.5 text-ink-soft hover:text-amber-500" title="Favorito"><Star size={15} fill={offer.isFavorite ? 'currentColor' : 'none'} /></button>
      <button onClick={onArchive} className="p-1.5 text-ink-soft hover:text-brand-600" title={offer.isArchived ? 'Restaurar' : 'Archivar'}>
        {offer.isArchived ? <ArchiveRestore size={15} /> : <Archive size={15} />}
      </button>
      <button onClick={onDelete} className="p-1.5 text-ink-soft hover:text-red-600" title="Eliminar"><Trash2 size={15} /></button>
    </div>
  );
}
