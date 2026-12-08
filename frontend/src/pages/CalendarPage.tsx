import { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CalendarDays, ChevronLeft, ChevronRight, Download, Plus } from 'lucide-react';
import { api } from '@/services/api';
import type { Reminder } from '@/types';
import { Card, EmptyState, Field, Modal, Skeleton, useToast } from '@/components/ui';
import { downloadIcs, formatDateTime } from '@/utils/format';

export default function CalendarPage() {
  const qc = useQueryClient();
  const toast = useToast();
  const now = new Date();
  const [cursor, setCursor] = useState({ year: now.getFullYear(), month: now.getMonth() });
  const [creating, setCreating] = useState(false);
  const [form, setForm] = useState({ applicationId: '', title: '', description: '', dueAt: '' });

  const monthStart = new Date(cursor.year, cursor.month, 1);
  const monthEnd = new Date(cursor.year, cursor.month + 1, 0, 23, 59, 59);

  const reminders = useQuery({
    queryKey: ['reminders', cursor.year, cursor.month],
    queryFn: () => api<Reminder[]>(`/api/v1/reminders?from=${monthStart.toISOString()}&to=${monthEnd.toISOString()}`),
  });

  const interviews = useQuery({
    queryKey: ['interviews-month'],
    queryFn: () => api<{ items: Array<{ id: string; jobOfferTitle: string; company: string; interviewAt: string | null }> }>(
      `/api/v1/applications?page=1&pageSize=200`),
  });

  const completeMutation = useMutation({
    mutationFn: ({ id, completed }: { id: string; completed: boolean }) =>
      api(`/api/v1/reminders/${id}/complete`, { method: 'PATCH', body: { completed } }),
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['reminders'] }); toast('success', 'Recordatorio actualizado'); },
    onError: (e: Error) => toast('error', e.message),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => api(`/api/v1/reminders/${id}`, { method: 'DELETE' }),
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['reminders'] }); toast('success', 'Recordatorio eliminado'); },
    onError: (e: Error) => toast('error', e.message),
  });

  const createMutation = useMutation({
    mutationFn: () => api('/api/v1/reminders', {
      method: 'POST',
      body: { applicationId: form.applicationId, title: form.title, description: form.description || null, dueAt: new Date(form.dueAt).toISOString() },
    }),
    onSuccess: () => {
      toast('success', 'Recordatorio creado');
      setCreating(false);
      qc.invalidateQueries({ queryKey: ['reminders'] });
    },
    onError: (e: Error) => toast('error', e.message),
  });

  const grid = useMemo(() => {
    const first = new Date(cursor.year, cursor.month, 1);
    const startOffset = (first.getDay() + 6) % 7; // lunes primero
    const days: Array<{ date: Date; inMonth: boolean }> = [];
    for (let i = 0; i < startOffset; i++) days.push({ date: new Date(cursor.year, cursor.month, -startOffset + i + 1), inMonth: false });
    const last = new Date(cursor.year, cursor.month + 1, 0).getDate();
    for (let d = 1; d <= last; d++) days.push({ date: new Date(cursor.year, cursor.month, d), inMonth: true });
    while (days.length % 7 !== 0) {
      const lastDate = days[days.length - 1].date;
      days.push({ date: new Date(lastDate.getTime() + 864e5), inMonth: false });
    }
    return days;
  }, [cursor]);

  const sameDay = (a: Date, b: Date) => a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate();

  const interviewEvents = (interviews.data?.items ?? [])
    .filter((i) => i.interviewAt)
    .map((i) => ({ date: new Date(i.interviewAt!), title: `Entrevista: ${i.jobOfferTitle}`, company: i.company }));

  const move = (delta: number) => {
    const d = new Date(cursor.year, cursor.month + delta, 1);
    setCursor({ year: d.getFullYear(), month: d.getMonth() });
  };

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold">Calendario</h1>
        <div className="flex items-center gap-2">
          <button className="btn-ghost" onClick={() => setCreating(true)}><Plus size={15} /> Recordatorio</button>
          <button className="btn-ghost" aria-label="Exportar ICS"
            onClick={() => downloadIcs((reminders.data ?? []).map((r) => ({ title: r.title, description: r.description, dueAt: r.dueAt })), 'recordatorios.ics')}>
            <Download size={15} /> Exportar ICS
          </button>
        </div>
      </div>

      <Card className="p-0">
        <div className="flex items-center justify-between border-b border-line px-4 py-3">
          <button className="btn-ghost" onClick={() => move(-1)} aria-label="Mes anterior"><ChevronLeft size={16} /></button>
          <span className="font-semibold capitalize">
            {monthStart.toLocaleDateString('es-AR', { month: 'long', year: 'numeric' })}
          </span>
          <button className="btn-ghost" onClick={() => move(1)} aria-label="Mes siguiente"><ChevronRight size={16} /></button>
        </div>
        <div className="grid grid-cols-7 border-b border-line text-center text-xs font-medium text-ink-soft">
          {['Lun', 'Mar', 'Mié', 'Jue', 'Vie', 'Sáb', 'Dom'].map((d) => <div key={d} className="py-2">{d}</div>)}
        </div>
        <div className="grid grid-cols-7">
          {grid.map(({ date, inMonth }, i) => {
            const dayReminders = (reminders.data ?? []).filter((r) => sameDay(new Date(r.dueAt), date));
            const dayInterviews = interviewEvents.filter((e) => sameDay(e.date, date));
            const isToday = sameDay(date, new Date());
            return (
              <div key={i} className={`min-h-24 border-b border-r border-line p-1.5 text-xs ${inMonth ? '' : 'text-ink-soft/50 bg-surface-2/50'}`}>
                <span className={`inline-flex h-6 w-6 items-center justify-center rounded-full ${isToday ? 'bg-brand-600 font-semibold text-white' : ''}`}>
                  {date.getDate()}
                </span>
                <div className="mt-1 space-y-1">
                  {dayInterviews.map((e, k) => (
                    <div key={`i${k}`} className="truncate rounded bg-teal-100 px-1.5 py-0.5 text-teal-900 dark:bg-teal-900/40 dark:text-teal-200" title={e.title}>
                      🗓 {e.title.slice(0, 26)}
                    </div>
                  ))}
                  {dayReminders.map((r) => (
                    <div key={r.id}
                      className={`group flex items-center gap-1 truncate rounded px-1.5 py-0.5 ${r.isCompleted ? 'bg-green-100 text-green-800 line-through dark:bg-green-900/40 dark:text-green-300' : 'bg-indigo-100 text-indigo-900 dark:bg-indigo-900/40 dark:text-indigo-200'}`}
                      title={`${r.title} — ${formatDateTime(r.dueAt)}`}>
                      <button className="flex-1 truncate text-left" onClick={() => completeMutation.mutate({ id: r.id, completed: !r.isCompleted })}>{r.title}</button>
                      <button className="hidden text-ink-soft group-hover:block" aria-label="Eliminar" onClick={() => deleteMutation.mutate(r.id)}>×</button>
                    </div>
                  ))}
                </div>
              </div>
            );
          })}
        </div>
      </Card>

      <Card>
        <h2 className="mb-2 flex items-center gap-2 text-sm font-semibold"><CalendarDays size={15} /> Recordatorios del mes</h2>
        {reminders.isLoading && <Skeleton className="h-16" />}
        {reminders.data && reminders.data.length === 0 && <EmptyState title="Sin recordatorios en este mes" hint="Creá recordatorios para seguimientos, pruebas técnicas o fechas límite." />}
        <ul className="space-y-2 text-sm">
          {(reminders.data ?? []).map((r) => (
            <li key={r.id} className="flex items-start justify-between gap-2 border-b border-line pb-2 last:border-none">
              <div>
                <p className={`font-medium ${r.isCompleted ? 'line-through text-ink-soft' : ''}`}>{r.title}</p>
                <p className="text-xs text-ink-soft">{formatDateTime(r.dueAt)} · {r.applicationTitle}</p>
                {r.description && <p className="text-xs text-ink-soft">{r.description}</p>}
              </div>
              <button className="btn-ghost text-xs" onClick={() => completeMutation.mutate({ id: r.id, completed: !r.isCompleted })}>
                {r.isCompleted ? 'Reabrir' : 'Completar'}
              </button>
            </li>
          ))}
        </ul>
      </Card>

      <Modal open={creating} onClose={() => setCreating(false)} title="Nuevo recordatorio">
        <div className="space-y-3">
          <Field label="Postulación asociada *">
            <select className="input" value={form.applicationId} onChange={(e) => setForm((f) => ({ ...f, applicationId: e.target.value }))}>
              <option value="">Seleccionar…</option>
              {(interviews.data?.items ?? []).map((a) => (
                <option key={a.id} value={a.id}>{a.jobOfferTitle} — {a.company}</option>
              ))}
            </select>
          </Field>
          <Field label="Título *"><input className="input" value={form.title} onChange={(e) => setForm((f) => ({ ...f, title: e.target.value }))} /></Field>
          <Field label="Descripción"><textarea className="input min-h-16" value={form.description} onChange={(e) => setForm((f) => ({ ...f, description: e.target.value }))} /></Field>
          <Field label="Fecha y hora *"><input type="datetime-local" className="input" value={form.dueAt} onChange={(e) => setForm((f) => ({ ...f, dueAt: e.target.value }))} /></Field>
          <div className="flex justify-end gap-2">
            <button className="btn-ghost" onClick={() => setCreating(false)}>Cancelar</button>
            <button className="btn-primary" disabled={!form.applicationId || !form.title || !form.dueAt}
              onClick={() => createMutation.mutate()}>Crear</button>
          </div>
        </div>
      </Modal>
    </div>
  );
}
