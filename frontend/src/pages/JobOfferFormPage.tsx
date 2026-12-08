import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { z } from 'zod';
import { api } from '@/services/api';
import { Card, Field, useToast } from '@/components/ui';
import { seniorityLabels, workModeLabels, employmentTypeLabels } from '@/utils/enums';

const schema = z.object({
  title: z.string().min(3, 'El título es obligatorio'),
  company: z.string().min(1, 'La empresa es obligatoria'),
  portal: z.string().min(1, 'El portal es obligatorio'),
  originalUrl: z.string().url('Debe ser una URL absoluta válida (http/https)'),
  applicationUrl: z.string().url('Debe ser una URL válida').optional().or(z.literal('')),
});

export default function JobOfferFormPage() {
  const navigate = useNavigate();
  const qc = useQueryClient();
  const toast = useToast();
  const [form, setForm] = useState({
    title: '', company: '', portal: '', originalUrl: '', applicationUrl: '',
    description: '', requirements: '', responsibilities: '', benefits: '',
    seniority: 'notSpecified', workMode: 'notSpecified', employmentType: 'notSpecified',
    country: '', location: '', salaryMinimum: '', salaryMaximum: '', salaryCurrency: '',
    technologies: '', compatibilityScore: '', compatibilityExplanation: '',
  });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [dupInfo, setDupInfo] = useState<{ confirmedMatches: unknown[]; possibleMatches: unknown[] } | null>(null);

  const set = (k: string) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>) =>
    setForm((f) => ({ ...f, [k]: e.target.value }));

  const checkDup = useMutation({
    mutationFn: () => api<{ confirmedMatches: unknown[]; possibleMatches: unknown[] }>('/api/v1/job-offers/check-duplicate', {
      method: 'POST',
      body: {
        title: form.title, company: form.company, portal: form.portal, originalUrl: form.originalUrl,
      },
    }),
    onSuccess: (data) => {
      setDupInfo(data);
      if (data.confirmedMatches.length === 0 && data.possibleMatches.length === 0) toast('info', 'No se detectaron duplicados; podés guardar.');
    },
    onError: (e: Error) => toast('error', e.message),
  });

  const save = useMutation({
    mutationFn: () => api('/api/v1/job-offers', {
      method: 'POST',
      body: {
        ...form,
        salaryMinimum: form.salaryMinimum === '' ? null : Number(form.salaryMinimum),
        salaryMaximum: form.salaryMaximum === '' ? null : Number(form.salaryMaximum),
        compatibilityScore: form.compatibilityScore === '' ? null : Number(form.compatibilityScore),
        technologies: form.technologies.split(',').map((t) => t.trim()).filter(Boolean),
      },
    }),
    onSuccess: () => {
      toast('success', 'Oferta registrada correctamente');
      qc.invalidateQueries({ queryKey: ['job-offers'] });
      navigate('/ofertas');
    },
    onError: (e: Error) => toast('error', e.message),
  });

  const submit = (e: React.FormEvent) => {
    e.preventDefault();
    const parsed = schema.safeParse(form);
    if (!parsed.success) {
      const fieldErrors: Record<string, string> = {};
      for (const issue of parsed.error.issues) fieldErrors[String(issue.path[0])] = issue.message;
      setErrors(fieldErrors);
      return;
    }
    setErrors({});
    setDupInfo(null);
    save.mutate();
  };

  return (
    <form className="mx-auto max-w-3xl space-y-4" onSubmit={submit} noValidate>
      <h1 className="text-2xl font-semibold">Cargar oferta manualmente</h1>
      <Card className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <Field label="Puesto *" error={errors.title}><input className="input" value={form.title} onChange={set('title')} /></Field>
        <Field label="Empresa *" error={errors.company}><input className="input" value={form.company} onChange={set('company')} /></Field>
        <Field label="Portal *" hint="Ej.: LinkedIn, Indeed, Computrabajo…" error={errors.portal}><input className="input" value={form.portal} onChange={set('portal')} /></Field>
        <Field label="URL original *" error={errors.originalUrl}><input className="input" value={form.originalUrl} onChange={set('originalUrl')} /></Field>
        <Field label="URL de postulación" error={errors.applicationUrl}><input className="input" value={form.applicationUrl} onChange={set('applicationUrl')} /></Field>
        <Field label="Tecnologías (separadas por coma)"><input className="input" value={form.technologies} onChange={set('technologies')} /></Field>
        <Field label="Seniority">
          <select className="input" value={form.seniority} onChange={set('seniority')}>
            {Object.entries(seniorityLabels).map(([v, l]) => <option key={v} value={v}>{l}</option>)}
          </select>
        </Field>
        <Field label="Modalidad">
          <select className="input" value={form.workMode} onChange={set('workMode')}>
            {Object.entries(workModeLabels).map(([v, l]) => <option key={v} value={v}>{l}</option>)}
          </select>
        </Field>
        <Field label="Tipo de contratación">
          <select className="input" value={form.employmentType} onChange={set('employmentType')}>
            {Object.entries(employmentTypeLabels).map(([v, l]) => <option key={v} value={v}>{l}</option>)}
          </select>
        </Field>
        <Field label="País"><input className="input" value={form.country} onChange={set('country')} /></Field>
        <Field label="Ubicación"><input className="input" value={form.location} onChange={set('location')} /></Field>
        <Field label="Salario mínimo"><input className="input" type="number" value={form.salaryMinimum} onChange={set('salaryMinimum')} /></Field>
        <Field label="Salario máximo"><input className="input" type="number" value={form.salaryMaximum} onChange={set('salaryMaximum')} /></Field>
        <Field label="Moneda"><input className="input" value={form.salaryCurrency} onChange={set('salaryCurrency')} /></Field>
        <Field label="Compatibilidad informada (0-100)" hint="Opcional; normalmente la informan los agentes externos."><input className="input" type="number" min={0} max={100} value={form.compatibilityScore} onChange={set('compatibilityScore')} /></Field>
        <Field label="Descripción"><textarea className="input min-h-24 sm:col-span-2" value={form.description} onChange={set('description')} /></Field>
        <Field label="Requisitos"><textarea className="input min-h-24 sm:col-span-2" value={form.requirements} onChange={set('requirements')} /></Field>
        <Field label="Responsabilidades"><textarea className="input min-h-20 sm:col-span-2" value={form.responsibilities} onChange={set('responsibilities')} /></Field>
        <Field label="Beneficios"><textarea className="input min-h-20 sm:col-span-2" value={form.benefits} onChange={set('benefits')} /></Field>
      </Card>

      <div className="flex flex-wrap justify-end gap-2">
        <button type="button" className="btn-ghost" onClick={() => checkDup.mutate()} disabled={!form.title || !form.company || !form.originalUrl}>
          Verificar duplicados antes de guardar
        </button>
        <button type="submit" className="btn-primary" disabled={save.isPending}>Guardar oferta</button>
      </div>

      {dupInfo && (dupInfo.confirmedMatches.length > 0 || dupInfo.possibleMatches.length > 0) && (
        <Card className="border-amber-300 bg-amber-50 dark:bg-amber-900/20">
          <p className="text-sm font-medium">Posibles duplicados detectados</p>
          <p className="mt-1 text-sm text-ink-soft">
            {dupInfo.confirmedMatches.length > 0 && `Confirmados por URL/id: ${dupInfo.confirmedMatches.length}. `}
            {dupInfo.possibleMatches.length > 0 && `Posibles por puesto+empresa+ubicación: ${dupInfo.possibleMatches.length}. `}
            El sistema no fusiona ofertas automáticamente; revisá el listado antes de guardar.
          </p>
        </Card>
      )}
    </form>
  );
}
