import { useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Archive, ExternalLink, Pencil, Send, Star } from 'lucide-react';
import { api } from '@/services/api';
import type { JobOffer, ApplicationHistoryItem } from '@/types';
import { Badge, Card, ConfirmDialog, EmptyState, Modal, Skeleton, useToast } from '@/components/ui';
import {
  applicationStatusLabels, statusColors, priorityLabels, seniorityLabels, workModeLabels,
  employmentTypeLabels, verificationLabels, enumLabel,
} from '@/utils/enums';
import { formatDate, formatDateTime, formatSalary } from '@/utils/format';

interface SourceDto {
  id: string; agentName: string; portal: string; externalId?: string | null;
  sourceUrl?: string | null; discoveredAt: string; lastVerifiedAt?: string | null;
  verificationStatus: string; compatibilityScore?: number | null;
}

export default function JobOfferDetailPage() {
  const { id } = useParams<{ id: string }>();
  const qc = useQueryClient();
  const toast = useToast();
  const navigate = useNavigate();
  const [editOpen, setEditOpen] = useState(false);
  const [toArchive, setToArchive] = useState(false);

  const offer = useQuery({
    queryKey: ['job-offer', id],
    queryFn: () => api<JobOffer>(`/api/v1/job-offers/${id}`),
    enabled: !!id,
  });
  const sources = useQuery({
    queryKey: ['job-offer-sources', id],
    queryFn: () => api<SourceDto[]>(`/api/v1/job-offers/${id}/sources`),
    enabled: !!id,
  });
  const history = useQuery({
    queryKey: ['application-history', offer.data?.applicationId],
    queryFn: () => api<ApplicationHistoryItem[]>(`/api/v1/applications/${offer.data!.applicationId}/history`),
    enabled: !!offer.data?.applicationId,
  });

  const favoriteMutation = useMutation({
    mutationFn: async () => {
      const o = offer.data!;
      if (o.applicationId) {
        await api(`/api/v1/applications/${o.applicationId}/favorite`, { method: 'PATCH', body: { favorite: !o.isFavorite } });
      } else {
        const created = await api<{ id: string }>('/api/v1/applications', { method: 'POST', body: { jobOfferId: o.id } });
        await api(`/api/v1/applications/${created.id}/favorite`, { method: 'PATCH', body: { favorite: true } });
      }
    },
    onSuccess: () => { toast('success', 'Favorito actualizado'); qc.invalidateQueries({ queryKey: ['job-offer', id] }); },
    onError: (e: Error) => toast('error', e.message),
  });

  const applyMutation = useMutation({
    mutationFn: () => api('/api/v1/applications', { method: 'POST', body: { jobOfferId: id } }),
    onSuccess: () => {
      toast('success', 'Seguimiento creado como Nueva. El enlace de postulación no cambia el estado automáticamente.');
      qc.invalidateQueries({ queryKey: ['job-offer', id] });
    },
    onError: (e: Error) => toast('error', e.message),
  });

  const archiveMutation = useMutation({
    mutationFn: () => api(`/api/v1/job-offers/${id}/${offer.data?.isArchived ? 'restore' : 'archive'}`, { method: 'PATCH' }),
    onSuccess: () => {
      toast('success', offer.data?.isArchived ? 'Oferta restaurada' : 'Oferta archivada');
      qc.invalidateQueries({ queryKey: ['job-offer', id] });
      navigate('/ofertas');
    },
    onError: (e: Error) => toast('error', e.message),
  });

  if (offer.isLoading) return <div className="space-y-3"><Skeleton className="h-8 w-64" /><Skeleton className="h-64" /></div>;
  if (offer.isError || !offer.data) return <EmptyState title="No se encontró la oferta" hint="Puede haber sido eliminada." />;
  const o = offer.data;

  const info: Array<[string, string]> = [
    ['Seniority', enumLabel(seniorityLabels, o.seniority)],
    ['Ubicación', o.location ?? 'No disponible'],
    ['País', o.country ?? 'No disponible'],
    ['Modalidad', enumLabel(workModeLabels, o.workMode)],
    ['Contratación', enumLabel(employmentTypeLabels, o.employmentType)],
    ['Salario', formatSalary(o.salaryMinimum, o.salaryMaximum, o.salaryCurrency)],
    ['Fecha de publicación', formatDate(o.publishedAt)],
    ['Fecha de descubrimiento', formatDateTime(o.firstDiscoveredAt)],
    ['Última verificación', formatDateTime(o.lastVerifiedAt)],
    ['Portal de origen', o.portal],
    ['Reclutador', o.recruiterName ? `${o.recruiterName} (${o.recruiterContact ?? 'sin contacto'})` : 'No disponible'],
    ['Compatibilidad informada', o.compatibilityScore != null ? `${o.compatibilityScore}%` : 'No informada'],
  ];

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0">
          <div className="flex flex-wrap items-center gap-2">
            <h1 className="text-2xl font-semibold">{o.title}</h1>
            {o.applicationStatus && <Badge className={statusColors[o.applicationStatus]}>{enumLabel(applicationStatusLabels, o.applicationStatus)}</Badge>}
            <Badge className="bg-line">{enumLabel(verificationLabels, o.verificationStatus)}</Badge>
          </div>
          <p className="mt-1 text-ink-soft">{o.company}</p>
        </div>
        <div className="flex flex-wrap gap-2">
          <a className="btn-primary" href={o.applicationUrl ?? o.originalUrl} target="_blank" rel="noreferrer">
            <ExternalLink size={15} /> {o.applicationUrl ? 'Ir a postularme' : 'Ver publicación'}
          </a>
          <button className="btn-ghost" onClick={() => setEditOpen(true)}><Pencil size={15} /> Editar</button>
          <button className="btn-ghost" onClick={() => favoriteMutation.mutate()}>
            <Star size={15} fill={o.isFavorite ? 'currentColor' : 'none'} className={o.isFavorite ? 'text-amber-500' : ''} /> Favorita
          </button>
          {!o.applicationId && <button className="btn-ghost" onClick={() => applyMutation.mutate()}><Send size={15} /> Registrar postulación</button>}
          <button className="btn-ghost" onClick={() => setToArchive(true)}><Archive size={15} /> {o.isArchived ? 'Restaurar' : 'Archivar'}</button>
        </div>
      </div>

      {o.compatibilityExplanation && (
        <Card className="border-brand-200 bg-brand-50/50 dark:bg-brand-900/20">
          <p className="text-sm"><strong>Explicación del agente:</strong> {o.compatibilityExplanation}</p>
        </Card>
      )}

      <div className="grid gap-4 lg:grid-cols-3">
        <div className="space-y-4 lg:col-span-2">
          <Card>
            <h2 className="mb-2 text-sm font-semibold">Descripción</h2>
            <p className="whitespace-pre-line text-sm text-ink-soft">{o.description ?? 'No disponible.'}</p>
          </Card>
          {o.requirements && (
            <Card>
              <h2 className="mb-2 text-sm font-semibold">Requisitos</h2>
              <p className="whitespace-pre-line text-sm text-ink-soft">{o.requirements}</p>
            </Card>
          )}
          {o.responsibilities && (
            <Card>
              <h2 className="mb-2 text-sm font-semibold">Responsabilidades</h2>
              <p className="whitespace-pre-line text-sm text-ink-soft">{o.responsibilities}</p>
            </Card>
          )}
          {o.benefits && (
            <Card>
              <h2 className="mb-2 text-sm font-semibold">Beneficios</h2>
              <p className="whitespace-pre-line text-sm text-ink-soft">{o.benefits}</p>
            </Card>
          )}
        </div>

        <div className="space-y-4">
          <Card>
            <h2 className="mb-2 text-sm font-semibold">Datos de la oferta</h2>
            <dl className="space-y-1.5 text-sm">
              {info.map(([k, v]) => (
                <div key={k} className="flex justify-between gap-3 border-b border-line pb-1.5 last:border-none">
                  <dt className="text-ink-soft">{k}</dt>
                  <dd className="text-right font-medium">{v}</dd>
                </div>
              ))}
            </dl>
            <div className="mt-3 flex flex-col gap-2 text-sm">
              <a href={o.originalUrl} target="_blank" rel="noreferrer" className="break-all text-brand-600 hover:underline">URL original ↗</a>
              {o.applicationUrl && <a href={o.applicationUrl} target="_blank" rel="noreferrer" className="break-all text-brand-600 hover:underline">URL de postulación ↗</a>}
            </div>
          </Card>

          <Card>
            <h2 className="mb-2 text-sm font-semibold">Tecnologías y etiquetas</h2>
            <div className="flex flex-wrap gap-1">
              {o.technologies.map((t) => <Badge key={t} className="bg-brand-50 text-brand-700 dark:bg-brand-900/40 dark:text-brand-300">{t}</Badge>)}
              {o.tags.map((t) => <Badge key={t} className="bg-amber-100 text-amber-800">{t}</Badge>)}
              {o.technologies.length === 0 && o.tags.length === 0 && <span className="text-sm text-ink-soft">No disponibles.</span>}
            </div>
          </Card>

          <Card>
            <h2 className="mb-2 text-sm font-semibold">Agentes que encontraron la oferta ({sources.data?.length ?? 0} fuentes)</h2>
            {sources.data && sources.data.length > 0 ? (
              <ul className="space-y-2 text-sm">
                {sources.data.map((s) => (
                  <li key={s.id} className="border-b border-line pb-2 last:border-none">
                    <p className="font-medium">{s.agentName} · {s.portal}</p>
                    <p className="text-xs text-ink-soft">Descubierta {formatDateTime(s.discoveredAt)} · {enumLabel(verificationLabels, s.verificationStatus)}</p>
                    {s.compatibilityScore != null && <p className="text-xs text-ink-soft">Compatibilidad informada: {s.compatibilityScore}%</p>}
                  </li>
                ))}
              </ul>
            ) : <p className="text-sm text-ink-soft">Carga manual (sin agentes).</p>}
          </Card>

          {o.applicationId && (
            <Card>
              <div className="mb-2 flex items-center justify-between">
                <h2 className="text-sm font-semibold">Seguimiento de postulación</h2>
                <Link to="/postulaciones" className="text-xs text-brand-600 hover:underline">Ver módulo</Link>
              </div>
              <p className="text-sm">Estado: {enumLabel(applicationStatusLabels, o.applicationStatus)} · Prioridad: {enumLabel(priorityLabels, o.priority)}</p>
              {history.data && history.data.length > 0 && (
                <ul className="mt-2 space-y-1 text-xs text-ink-soft">
                  {history.data.map((h) => (
                    <li key={h.id}>
                      {formatDateTime(h.changedAt)}: {h.previousStatus ? `${enumLabel(applicationStatusLabels, h.previousStatus)} → ` : ''}
                      {enumLabel(applicationStatusLabels, h.newStatus)}
                    </li>
                  ))}
                </ul>
              )}
            </Card>
          )}
        </div>
      </div>

      <EditOfferModal open={editOpen} onClose={() => setEditOpen(false)} offer={o} />
      <ConfirmDialog open={toArchive} onClose={() => setToArchive(false)} onConfirm={() => archiveMutation.mutate()}
        title={o.isArchived ? 'Restaurar oferta' : 'Archivar oferta'}
        message={o.isArchived ? '¿Restaurar al listado principal?' : 'La oferta se ocultará del listado principal y podrá restaurarse desde Archivadas.'}
        confirmLabel={o.isArchived ? 'Restaurar' : 'Archivar'} />
    </div>
  );
}

function EditOfferModal({ open, onClose, offer }: { open: boolean; onClose: () => void; offer: JobOffer }) {
  const qc = useQueryClient();
  const toast = useToast();
  const [form, setForm] = useState(() => ({
    title: offer.title,
    company: offer.company,
    description: offer.description ?? '',
    requirements: offer.requirements ?? '',
    seniority: offer.seniority,
    workMode: offer.workMode,
    employmentType: offer.employmentType,
    country: offer.country ?? '',
    location: offer.location ?? '',
    salaryMinimum: offer.salaryMinimum ?? '',
    salaryMaximum: offer.salaryMaximum ?? '',
    salaryCurrency: offer.salaryCurrency ?? '',
    technologies: offer.technologies.join(', '),
    applicationUrl: offer.applicationUrl ?? '',
    originalUrl: offer.originalUrl,
    portal: offer.portal,
  }));

  const save = useMutation({
    mutationFn: () => api(`/api/v1/job-offers/${offer.id}`, {
      method: 'PUT',
      body: {
        ...form,
        salaryMinimum: form.salaryMinimum === '' ? null : Number(form.salaryMinimum),
        salaryMaximum: form.salaryMaximum === '' ? null : Number(form.salaryMaximum),
        technologies: form.technologies.split(',').map((t) => t.trim()).filter(Boolean),
      },
    }),
    onSuccess: () => { toast('success', 'Oferta actualizada'); onClose(); qc.invalidateQueries({ queryKey: ['job-offer', offer.id] }); },
    onError: (e: Error) => toast('error', e.message),
  });

  const set = (k: string) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>) =>
    setForm((f) => ({ ...f, [k]: e.target.value }));

  return (
    <Modal open={open} onClose={onClose} title="Editar oferta" wide>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <label className="block sm:col-span-2"><span className="mb-1 block text-sm font-medium">Puesto</span><input className="input" value={form.title} onChange={set('title')} /></label>
        <label className="block"><span className="mb-1 block text-sm font-medium">Empresa</span><input className="input" value={form.company} onChange={set('company')} /></label>
        <label className="block"><span className="mb-1 block text-sm font-medium">Portal</span><input className="input" value={form.portal} onChange={set('portal')} /></label>
        <label className="block sm:col-span-2"><span className="mb-1 block text-sm font-medium">Descripción</span><textarea className="input min-h-24" value={form.description} onChange={set('description')} /></label>
        <label className="block sm:col-span-2"><span className="mb-1 block text-sm font-medium">Requisitos</span><textarea className="input min-h-24" value={form.requirements} onChange={set('requirements')} /></label>
        <label className="block">
          <span className="mb-1 block text-sm font-medium">Seniority</span>
          <select className="input" value={form.seniority} onChange={set('seniority')}>
            {Object.entries(seniorityLabels).map(([v, l]) => <option key={v} value={v}>{l}</option>)}
          </select>
        </label>
        <label className="block">
          <span className="mb-1 block text-sm font-medium">Modalidad</span>
          <select className="input" value={form.workMode} onChange={set('workMode')}>
            {Object.entries(workModeLabels).map(([v, l]) => <option key={v} value={v}>{l}</option>)}
          </select>
        </label>
        <label className="block">
          <span className="mb-1 block text-sm font-medium">Contratación</span>
          <select className="input" value={form.employmentType} onChange={set('employmentType')}>
            {Object.entries(employmentTypeLabels).map(([v, l]) => <option key={v} value={v}>{l}</option>)}
          </select>
        </label>
        <label className="block"><span className="mb-1 block text-sm font-medium">País</span><input className="input" value={form.country} onChange={set('country')} /></label>
        <label className="block"><span className="mb-1 block text-sm font-medium">Ubicación</span><input className="input" value={form.location} onChange={set('location')} /></label>
        <label className="block"><span className="mb-1 block text-sm font-medium">Salario mínimo</span><input className="input" type="number" value={form.salaryMinimum} onChange={set('salaryMinimum')} /></label>
        <label className="block"><span className="mb-1 block text-sm font-medium">Salario máximo</span><input className="input" type="number" value={form.salaryMaximum} onChange={set('salaryMaximum')} /></label>
        <label className="block"><span className="mb-1 block text-sm font-medium">Moneda</span><input className="input" value={form.salaryCurrency} onChange={set('salaryCurrency')} /></label>
        <label className="block sm:col-span-2"><span className="mb-1 block text-sm font-medium">Tecnologías (separadas por coma)</span><input className="input" value={form.technologies} onChange={set('technologies')} /></label>
        <label className="block sm:col-span-2"><span className="mb-1 block text-sm font-medium">URL de postulación</span><input className="input" value={form.applicationUrl} onChange={set('applicationUrl')} /></label>
      </div>
      <div className="mt-4 flex justify-end gap-2">
        <button className="btn-ghost" onClick={onClose}>Cancelar</button>
        <button className="btn-primary" onClick={() => save.mutate()} disabled={save.isPending}>Guardar cambios</button>
      </div>
    </Modal>
  );
}
