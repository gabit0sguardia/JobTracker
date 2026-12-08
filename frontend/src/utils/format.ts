export function formatDate(iso?: string | null): string {
  if (!iso) return '—';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '—';
  return d.toLocaleDateString('es-AR', { day: '2-digit', month: '2-digit', year: 'numeric' });
}

export function formatDateTime(iso?: string | null): string {
  if (!iso) return '—';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '—';
  return d.toLocaleString('es-AR', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' });
}

export function formatSalary(min?: number | null, max?: number | null, currency?: string | null): string {
  if (min == null && max == null) return '—';
  const cur = currency ?? '';
  const fmt = (n: number) => n.toLocaleString('es-AR');
  if (min != null && max != null) return `${fmt(min)} – ${fmt(max)} ${cur}`;
  return `${fmt(min ?? max!)} ${cur}`;
}

export function toQuery(params: Record<string, unknown>): string {
  const q = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) {
    if (v === undefined || v === null || v === '' || v === false) continue;
    q.set(k, String(v));
  }
  const s = q.toString();
  return s ? `?${s}` : '';
}

/** Exporta un evento a un archivo ICS descargable (calendario). */
export function downloadIcs(events: Array<{ title: string; description?: string | null; dueAt: string }>, fileName = 'recordatorios.ics') {
  const stamp = (d: Date) => d.toISOString().replace(/[-:]/g, '').split('.')[0] + 'Z';
  const lines = ['BEGIN:VCALENDAR', 'VERSION:2.0', 'PRODID:-//JobTracker AI//ES', 'CALSCALE:GREGORIAN'];
  for (const ev of events) {
    lines.push(
      'BEGIN:VEVENT',
      `UID:${crypto.randomUUID()}@jobtracker`,
      `DTSTAMP:${stamp(new Date())}`,
      `DTSTART:${stamp(new Date(ev.dueAt))}`,
      `SUMMARY:${ev.title.replace(/\n/g, ' ')}`,
      `DESCRIPTION:${(ev.description ?? '').replace(/\n/g, ' ')}`,
      'END:VEVENT'
    );
  }
  lines.push('END:VCALENDAR');
  const blob = new Blob([lines.join('\r\n')], { type: 'text/calendar;charset=utf-8' });
  const a = document.createElement('a');
  a.href = URL.createObjectURL(blob);
  a.download = fileName;
  a.click();
  URL.revokeObjectURL(a.href);
}
