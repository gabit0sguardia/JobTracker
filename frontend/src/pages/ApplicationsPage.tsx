import { useState } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ExternalLink, Star, Trash2 } from "lucide-react";
import { api } from '@/services/api';
import type { Application, Paged, ApplicationHistoryItem, ApplicationNote } from '@/types';
import { Badge, Card, ConfirmDialog, EmptyState, Modal, Pagination, Skeleton, useToast } from '@/components/ui';
import { applicationStatusLabels, statusColors, priorityLabels, enumLabel } from '@/utils/enums';
import { formatDate, formatDateTime, toQuery } from '@/utils/format';

export default function ApplicationsPage() {
  const location = useLocation();
  const qc = useQueryClient();
  const toast = useToast();
  const [page, setPage] = useState(1);
  const [status, setStatus] = useState('');
  const [noResponseOnly, setNoResponseOnly] = useState(false);
  const [detail, setDetail] = useState<Application | null>(null);
  const [toDelete, setToDelete] = useState<Application | null>(null);

  const interviewsOnly = location.pathname === '/entrevistas';
  const favoritesOnly = location.pathname === '/favoritos';

  const query = useQuery({
    queryKey: ['applications', page, status, noResponseOnly, interviewsOnly, favoritesOnly],
    queryFn: () => api<Paged<Application>>(`/api/v1/applications${toQuery({
      page, pageSize: 25, status: status || undefined, noResponseOnly,
      favoritesOnly: favoritesOnly || undefined,
    })}`),
  });

  const items = interviewsOnly
    ? (query.data?.items ?? []).filter((a) => a.interviewAt)
    : (query.data?.items ?? []);

  const statusMutation = useMutation({
    mutationFn: ({ id, newStatus }: { id: string; newStatus: string }) =>
      api(`/api/v1/applications/${id}/status`, { method: 'PATCH', body: { status: newStatus } }),
    onSuccess: () => {
      toast('success', 'Estado actualizado y registrado en el historial');
      qc.invalidateQueries({ queryKey: ['applications'] });
      qc.invalidateQueries({ queryKey: ['application-history'] });
    },
    onError: (e: Error) => toast('error', e.message),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => api(`/api/v1/applications/${id}`, { method: 'DELETE' }),
    onSuccess: () => { toast('success', 'Seguimiento eliminado'); qc.invalidateQueries({ queryKey: ['applications'] }); },
    onError: (e: Error) => toast('error', e.message),
  });

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold">
          {interviewsOnly ? 'Entrevistas' : favoritesOnly ? 'Favoritas' : 'Mis postulaciones'}
        </h1>
        <div className="flex flex-wrap items-center gap-2">
          <select className="input w-52" value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }}>
            <option value="">Todos los estados</option>
            {Object.entries(applicationStatusLabels).map(([v, l]) => <option key={v} value={v}>{l}</option>)}
          </select>
          <label className="flex items-center gap-2 text-sm text-ink-soft">
            <input type="checkbox" checked={noResponseOnly} onChange={(e) => { setNoResponseOnly(e.target.checked); setPage(1); }} />
            Sin respuesta (10+ días)
          </label>
        </div>
      </div>

      {query.isLoading && <div className="space-y-2">{Array.from({ length: 5 }).map((_, i) => <Skeleton key={i} className="h-12" />)}</div>}

      {query.data && items.length === 0 && (
        <Card>
          <EmptyState
            title={interviewsOnly ? 'No hay entrevistas registradas' : 'Sin postulaciones todavía'}
            hint="Las postulaciones se crean al registrar el seguimiento de una oferta. Una oferta recibida no equivale a una postulación: solo vos confirmás cuando te postulaste."
          />
        </Card>
      )}

      {items.length > 0 && (
        <Card className="overflow-x-auto p-0">
          <table className="data">
            <thead>
              <tr>
                <th>Puesto</th><th>Empresa</th><th>Estado</th><th>Prioridad</th><th>Favorita</th>
                <th>Fecha postulación</th><th>Entrevista</th><th>Última actualización</th><th>Acciones</th>
              </tr>
            </thead>
            <tbody>
              {items.map((a) => (
                <tr key={a.id} className="hover:bg-surface-2">
                  <td><Link to={`/ofertas/${a.jobOfferId}`} className="font-medium hover:text-brand-600">{a.jobOfferTitle}</Link></td>
                  <td>{a.company}</td>
                  <td>
                    <select
                      className="rounded border border-line bg-transparent px-1 py-0.5 text-xs"
                      value={a.status}
                      onChange={(e) => statusMutation.mutate({ id: a.id, newStatus: e.target.value })}
                      aria-label="Cambiar estado"
                    >
                      {Object.entries(applicationStatusLabels).map(([v, l]) => <option key={v} value={v}>{l}</option>)}
                    </select>
                    <Badge className={`ml-2 ${statusColors[a.status]}`}>{enumLabel(applicationStatusLabels, a.status)}</Badge>
                  </td>
                  <td>{enumLabel(priorityLabels, a.priority)}</td>
                  <td>
                    <button onClick={async () => {
                      await api(`/api/v1/applications/${a.id}/favorite`, { method: 'PATCH', body: { favorite: !a.isFavorite } });
                      qc.invalidateQueries({ queryKey: ['applications'] });
                    }} className={a.isFavorite ? 'text-amber-500' : 'text-ink-soft'} aria-label="Favorita">
                      <Star size={15} fill={a.isFavorite ? 'currentColor' : 'none'} />
                    </button>
                  </td>
                  <td className="whitespace-nowrap">{formatDate(a.appliedAt)}</td>
                  <td className="whitespace-nowrap">{formatDateTime(a.interviewAt)}</td>
                  <td className="whitespace-nowrap">{formatDate(a.updatedAt)}</td>
                  <td>
                    <div className="flex gap-1">
                      <button className="btn-ghost text-xs" onClick={() => setDetail(a)}>Detalle</button>
                      {a.applicationUrl && <a className="p-1.5 text-ink-soft hover:text-brand-600" href={a.applicationUrl} target="_blank" rel="noreferrer" title="Ir a postularme"><ExternalLink size={15} /></a>}
                      <button className="p-1.5 text-ink-soft hover:text-red-600" onClick={() => setToDelete(a)} title="Eliminar seguimiento"><Trash2 size={15} /></button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      )}

      {query.data && <Pagination page={page} totalPages={query.data.totalPages} totalCount={query.data.totalCount} onPage={setPage} />}

      {detail && <ApplicationDetailModal application={detail} onClose={() => setDetail(null)} />}
      <ConfirmDialog open={!!toDelete} onClose={() => setToDelete(null)} onConfirm={() => toDelete && deleteMutation.mutate(toDelete.id)}
        title="Eliminar seguimiento" message={`¿Eliminar el seguimiento de "${toDelete?.jobOfferTitle}"? La oferta no se elimina.`} />
    </div>
  );
}

function ApplicationDetailModal({ application, onClose }: { application: Application; onClose: () => void }) {
  const qc = useQueryClient();
  const toast = useToast();
  const [form, setForm] = useState({
    appliedAt: application.appliedAt?.slice(0, 16) ?? '',
    contactedAt: application.contactedAt?.slice(0, 16) ?? '',
    interviewAt: application.interviewAt?.slice(0, 16) ?? '',
    followUpAt: application.followUpAt?.slice(0, 16) ?? '',
    expectedSalary: application.expectedSalary ?? '',
    salaryCurrency: application.salaryCurrency ?? '',
    notes: application.notes ?? '',
    rejectionReason: application.rejectionReason ?? '',
  });

  const history = useQuery({
    queryKey: ['application-history', application.id],
    queryFn: () => api<ApplicationHistoryItem[]>(`/api/v1/applications/${application.id}/history`),
  });
  const notes = useQuery({
    queryKey: ['application-notes', application.id],
    queryFn: () => api<ApplicationNote[]>(`/api/v1/applications/${application.id}/notes`),
  });

  const save = useMutation({
    mutationFn: () => api(`/api/v1/applications/${application.id}`, {
      method: 'PUT',
      body: {
        appliedAt: form.appliedAt || null,
        contactedAt: form.contactedAt || null,
        interviewAt: form.interviewAt || null,
        followUpAt: form.followUpAt || null,
        expectedSalary: form.expectedSalary === '' ? null : Number(form.expectedSalary),
        salaryCurrency: form.salaryCurrency || null,
        notes: form.notes || null,
        rejectionReason: form.rejectionReason || null,
      },
    }),
    onSuccess: () => { toast('success', 'Postulación actualizada'); qc.invalidateQueries({ queryKey: ['applications'] }); onClose(); },
    onError: (e: Error) => toast('error', e.message),
  });

  const [newNote, setNewNote] = useState('');
  const addNote = useMutation({
    mutationFn: () => api(`/api/v1/applications/${application.id}/notes`, { method: 'POST', body: { content: newNote } }),
    onSuccess: () => { setNewNote(''); qc.invalidateQueries({ queryKey: ['application-notes', application.id] }); },
    onError: (e: Error) => toast('error', e.message),
  });

  const set = (k: string) => (e: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => setForm((f) => ({ ...f, [k]: e.target.value }));
  const dt = (k: string) => (e: React.ChangeEvent<HTMLInputElement>) => setForm((f) => ({ ...f, [k]: e.target.value }));

  return (
    <Modal open onClose={onClose} title={`${application.jobOfferTitle} — ${application.company}`} wide>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <label className="block"><span className="mb-1 block text-sm font-medium">Fecha de postulación</span><input type="datetime-local" className="input" value={form.appliedAt} onChange={dt('appliedAt')} /></label>
        <label className="block"><span className="mb-1 block text-sm font-medium">Fecha de contacto</span><input type="datetime-local" className="input" value={form.contactedAt} onChange={dt('contactedAt')} /></label>
        <label className="block"><span className="mb-1 block text-sm font-medium">Fecha de entrevista</span><input type="datetime-local" className="input" value={form.interviewAt} onChange={dt('interviewAt')} /></label>
        <label className="block"><span className="mb-1 block text-sm font-medium">Próximo seguimiento</span><input type="datetime-local" className="input" value={form.followUpAt} onChange={dt('followUpAt')} /></label>
        <label className="block"><span className="mb-1 block text-sm font-medium">Pretensión salarial</span><input type="number" className="input" value={form.expectedSalary} onChange={set('expectedSalary')} /></label>
        <label className="block"><span className="mb-1 block text-sm font-medium">Moneda</span><input className="input" value={form.salaryCurrency} onChange={set('salaryCurrency')} /></label>
        <label className="block sm:col-span-2"><span className="mb-1 block text-sm font-medium">Observaciones</span><textarea className="input min-h-20" value={form.notes} onChange={set('notes')} /></label>
        <label className="block sm:col-span-2"><span className="mb-1 block text-sm font-medium">Motivo de rechazo</span><input className="input" value={form.rejectionReason} onChange={set('rejectionReason')} /></label>
      </div>

      <div className="mt-4 flex justify-end">
        <button className="btn-primary" onClick={() => save.mutate()} disabled={save.isPending}>Guardar</button>
      </div>

      <h3 className="mb-2 mt-5 text-sm font-semibold">Historial cronológico</h3>
      {history.data && history.data.length > 0 ? (
        <ul className="space-y-1 text-sm text-ink-soft">
          {history.data.map((h) => (
            <li key={h.id}>
              <span className="text-ink">{formatDateTime(h.changedAt)}:</span>{' '}
              {h.previousStatus ? `${enumLabel(applicationStatusLabels, h.previousStatus)} → ` : 'Creación → '}
              <strong>{enumLabel(applicationStatusLabels, h.newStatus)}</strong>
              {h.notes && ` — ${h.notes}`}
            </li>
          ))}
        </ul>
      ) : <p className="text-sm text-ink-soft">Sin cambios registrados.</p>}

      <h3 className="mb-2 mt-5 text-sm font-semibold">Notas personales</h3>
      <div className="space-y-2">
        {notes.data?.map((n) => (
          <div key={n.id} className="rounded-lg border border-line px-3 py-2 text-sm">
            <p>{n.content}</p>
            <p className="mt-1 text-xs text-ink-soft">{formatDateTime(n.createdAt)}</p>
          </div>
        ))}
      </div>
      <div className="mt-2 flex gap-2">
        <input className="input" placeholder="Agregar nota…" value={newNote} onChange={(e) => setNewNote(e.target.value)} />
        <button className="btn-ghost" onClick={() => addNote.mutate()} disabled={!newNote.trim()}>Agregar</button>
      </div>
    </Modal>
  );
}
