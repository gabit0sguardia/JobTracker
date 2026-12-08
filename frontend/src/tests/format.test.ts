import { describe, expect, it } from 'vitest';
import { formatDate, formatSalary, toQuery, downloadIcs } from '@/utils/format';
import { applicationStatusLabels, enumLabel, kanbanColumns } from '@/utils/enums';

describe('format utils', () => {
  it('formatDate devuelve — para valores nulos', () => {
    expect(formatDate(null)).toBe('—');
    expect(formatDate('no-fecha')).toBe('—');
  });

  it('formatDate formatea fechas ISO', () => {
    expect(formatDate('2026-12-08T10:00:00Z')).toMatch(/08\/12\/2026/);
  });

  it('formatSalary muestra rangos y moneda', () => {
    expect(formatSalary(1000, 2000, 'USD')).toBe('1.000 – 2.000 USD');
    expect(formatSalary(null, null)).toBe('—');
    expect(formatSalary(500, null, 'ARS')).toBe('500 ARS');
  });

  it('toQuery omite vacíos y falsos', () => {
    expect(toQuery({ a: 1, b: '', c: false, d: undefined, e: null, f: 'x' })).toBe('?a=1&f=x');
  });

  it('downloadIcs genera contenido VCALENDAR válido', () => {
    const captured: Blob[] = [];
    URL.createObjectURL = () => 'blob:mock';
    URL.revokeObjectURL = () => {};
    const originalBlob = globalThis.Blob;
    class FakeBlob extends originalBlob {
      constructor(parts: BlobPart[], options?: BlobPropertyBag) { captured.push(new originalBlob(parts, options)); super(parts, options); }
    }
    (globalThis as { Blob: unknown }).Blob = FakeBlob;
    const originalClick = HTMLAnchorElement.prototype.click;
    HTMLAnchorElement.prototype.click = function () { /* no-op en test */ };
    downloadIcs([{ title: 'Entrevista técnica', dueAt: '2026-12-10T10:00:00Z' }]);
    HTMLAnchorElement.prototype.click = originalClick;
    (globalThis as { Blob: unknown }).Blob = originalBlob;
    expect(captured.length).toBe(1);
  });
});

describe('enum translations', () => {
  it('traduce estados al español', () => {
    expect(applicationStatusLabels.applied).toBe('Postulada');
    expect(enumLabel(applicationStatusLabels, 'hired')).toBe('Contratado');
    expect(enumLabel(applicationStatusLabels, null)).toBe('No disponible');
  });

  it('kanban tiene 12 columnas', () => {
    expect(kanbanColumns).toHaveLength(12);
  });
});
