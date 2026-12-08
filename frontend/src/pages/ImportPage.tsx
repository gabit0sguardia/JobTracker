import { useRef, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { FileJson, FileSpreadsheet } from 'lucide-react';
import { api } from '@/services/api';
import type { ImportPreviewDto, ImportResultDto, ImportHistoryItem, AiAgent } from '@/types';
import { Badge, Card, EmptyState, Skeleton, useToast } from '@/components/ui';
import { formatDateTime } from '@/utils/format';

export default function ImportPage() {
  const qc = useQueryClient();
  const toast = useToast();
  const fileRef = useRef<HTMLInputElement>(null);
  const [tab, setTab] = useState<'json' | 'csv'>('json');
  const [jsonText, setJsonText] = useState('');
  const [agentId, setAgentId] = useState('');
  const [preview, setPreview] = useState<ImportPreviewDto | null>(null);
  const [result, setResult] = useState<ImportResultDto | null>(null);
  const [csvData, setCsvData] = useState<{ headers: string[]; rows: Array<Record<string, string>>; total: number } | null>(null);
  const [mapping, setMapping] = useState<Record<string, string>>({});
  const [csvFileName, setCsvFileName] = useState('');

  const agents = useQuery({ queryKey: ['agents'], queryFn: () => api<AiAgent[]>('/api/v1/agents') });
  const history = useQuery({ queryKey: ['import-history'], queryFn: () => api<ImportHistoryItem[]>('/api/v1/import/history') });

  const previewJson = useMutation({
    mutationFn: () => api<ImportPreviewDto>('/api/v1/import/json/preview', {
      method: 'POST',
      body: { json: jsonText, agentId: agentId || null, fromFile: !!fileRef.current?.files?.length },
    }),
    onSuccess: (data) => { setPreview(data); toast('success', `Vista previa: ${data.validRecords} válidos de ${data.totalRecords}`); },
    onError: (e: Error) => toast('error', e.message),
  });

  const confirmJson = useMutation({
    mutationFn: () => api<ImportResultDto>('/api/v1/import/json', {
      method: 'POST',
      body: { json: jsonText, agentId: agentId || null, fromFile: !!fileRef.current?.files?.length },
    }),
    onSuccess: (data) => {
      setResult(data);
      setPreview(null);
      qc.invalidateQueries({ queryKey: ['import-history'] });
      toast('success', `Importación completada: ${data.recordsCreated} creadas, ${data.recordsUpdated} actualizadas, ${data.recordsRejected} rechazadas`);
    },
    onError: (e: Error) => toast('error', e.message),
  });

  const onJsonFile = (file: File) => {
    const reader = new FileReader();
    reader.onload = () => setJsonText(String(reader.result));
    reader.readAsText(file);
  };

  const previewCsv = async (file: File) => {
    if (file.size > 5 * 1024 * 1024) { toast('error', 'El archivo supera 5 MB'); return; }
    setCsvFileName(file.name);
    const body = new FormData();
    body.append('file', file);
    const { apiBase } = await import('@/services/api');
    const { useAuthStore } = await import('@/stores/auth');
    const res = await fetch(`${apiBase}/api/v1/import/csv/preview`, {
      method: 'POST',
      body,
      headers: { Authorization: `Bearer ${useAuthStore.getState().accessToken}` },
    });
    if (!res.ok) { toast('error', 'No se pudo leer el CSV'); return; }
    const data = await res.json();
    setCsvData({ headers: data.headers, rows: data.sampleRows, total: data.totalRows });
    // Mapeo automático inicial
    const auto: Record<string, string> = {};
    for (const h of data.headers) {
      const lower = h.toLowerCase();
      if (lower.includes('titulo') || lower.includes('title') || lower.includes('puesto')) auto.title = h;
      else if (lower.includes('empresa') || lower.includes('company')) auto.company = h;
      else if (lower.includes('portal')) auto.portal = h;
      else if (lower.includes('url')) auto.originalUrl = h;
      else if (lower.includes('descripcion')) auto.description = h;
    }
    setMapping(auto);
    toast('info', `CSV leído: ${data.totalRows} filas. Revisá el mapeo de columnas.`);
  };

  const confirmCsv = useMutation({
    mutationFn: () => {
      const records = csvData!.rows.map((row) => ({
        title: row[mapping.title] ?? '',
        company: row[mapping.company] ?? '',
        portal: row[mapping.portal] ?? 'CSV',
        originalUrl: row[mapping.originalUrl] ?? '',
        description: row[mapping.description] ?? undefined,
        location: row[mapping.location] ?? undefined,
        seniority: row[mapping.seniority] || undefined,
        workMode: row[mapping.workMode] || undefined,
      }));
      return api<ImportResultDto>('/api/v1/import/csv', {
        method: 'POST',
        body: { records, agentId: agentId || null, fileName: csvFileName },
      });
    },
    onSuccess: (data) => {
      setResult(data);
      qc.invalidateQueries({ queryKey: ['import-history'] });
      toast('success', `Importación CSV completada: ${data.recordsCreated} creadas, ${data.recordsRejected} rechazadas`);
    },
    onError: (e: Error) => toast('error', e.message),
  });

  const fieldMap: Array<[string, string]> = [
    ['title', 'Puesto (title) *'], ['company', 'Empresa (company) *'], ['portal', 'Portal (portal) *'],
    ['originalUrl', 'URL original (originalUrl) *'], ['description', 'Descripción'], ['location', 'Ubicación'],
    ['seniority', 'Seniority'], ['workMode', 'Modalidad'],
  ];

  return (
    <div className="space-y-4">
      <h1 className="text-2xl font-semibold">Importar datos</h1>

      <div className="flex gap-2">
        {([['json', 'JSON', FileJson], ['csv', 'CSV', FileSpreadsheet]] as const).map(([key, label, Icon]) => (
          <button key={key} className={`btn-ghost ${tab === key ? 'bg-brand-600 text-white hover:bg-brand-600' : ''}`} onClick={() => setTab(key)}>
            <Icon size={15} /> {label}
          </button>
        ))}
      </div>

      <Card className="space-y-3">
        <label className="block">
          <span className="mb-1 block text-sm font-medium">Agente o fuente (opcional)</span>
          <select className="input w-72" value={agentId} onChange={(e) => setAgentId(e.target.value)}>
            <option value="">Agente reservado "Importación manual"</option>
            {(agents.data ?? []).map((a) => <option key={a.id} value={a.id}>{a.name}</option>)}
          </select>
        </label>

        {tab === 'json' ? (
          <>
            <label className="block">
              <span className="mb-1 block text-sm font-medium">Pegar JSON o subir archivo</span>
              <textarea
                className="input min-h-40 font-mono text-xs"
                placeholder='[{"title":"Puesto","company":"Empresa","portal":"Portal","originalUrl":"https://…"}] o {"offers":[…]}'
                value={jsonText}
                onChange={(e) => setJsonText(e.target.value)}
              />
            </label>
            <input ref={fileRef} type="file" accept=".json,application/json" className="text-sm"
              onChange={(e) => e.target.files?.[0] && onJsonFile(e.target.files[0])} />
            <div className="flex gap-2">
              <button className="btn-ghost" onClick={() => previewJson.mutate()} disabled={!jsonText.trim()}>
                Validar y ver vista previa
              </button>
              {preview && preview.validRecords > 0 && (
                <button className="btn-primary" onClick={() => confirmJson.mutate()}>
                  Confirmar importación ({preview.validRecords})
                </button>
              )}
            </div>
          </>
        ) : (
          <>
            <input type="file" accept=".csv,text/csv" className="text-sm"
              onChange={(e) => e.target.files?.[0] && previewCsv(e.target.files[0])} />
            {csvData && (
              <div className="space-y-3">
                <p className="text-sm text-ink-soft">{csvData.total} filas detectadas. Asociá las columnas del CSV:</p>
                <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
                  {fieldMap.map(([key, label]) => (
                    <label key={key} className="block">
                      <span className="mb-1 block text-xs font-medium text-ink-soft">{label}</span>
                      <select className="input text-sm" value={mapping[key] ?? ''} onChange={(e) => setMapping((m) => ({ ...m, [key]: e.target.value }))}>
                        <option value="">— Sin mapear —</option>
                        {csvData.headers.map((h) => <option key={h} value={h}>{h}</option>)}
                      </select>
                    </label>
                  ))}
                </div>
                <div className="overflow-x-auto rounded-lg border border-line">
                  <table className="data">
                    <thead><tr>{csvData.headers.map((h) => <th key={h}>{h}</th>)}</tr></thead>
                    <tbody>
                      {csvData.rows.slice(0, 5).map((row, i) => (
                        <tr key={i}>{csvData.headers.map((h) => <td key={h} className="max-w-48 truncate">{row[h] ?? ''}</td>)}</tr>
                      ))}
                    </tbody>
                  </table>
                </div>
                <button className="btn-primary" onClick={() => confirmCsv.mutate()}
                  disabled={!mapping.title || !mapping.company || !mapping.originalUrl}>
                  Confirmar importación ({csvData.total})
                </button>
              </div>
            )}
          </>
        )}
      </Card>

      {preview && (
        <Card>
          <h2 className="mb-2 text-sm font-semibold">Vista previa ({preview.totalRecords} registros)</h2>
          <div className="mb-3 flex flex-wrap gap-2 text-xs">
            <Badge className="bg-green-100 text-green-800">Válidos: {preview.validRecords}</Badge>
            <Badge className="bg-red-100 text-red-700">Inválidos: {preview.invalidRecords}</Badge>
            <Badge className="bg-amber-100 text-amber-800">Duplicados confirmados: {preview.confirmedDuplicates}</Badge>
            <Badge className="bg-sky-100 text-sky-800">Posibles duplicados: {preview.possibleDuplicates}</Badge>
          </div>
          <div className="max-h-72 space-y-1 overflow-y-auto text-xs">
            {preview.items.map((item) => (
              <div key={item.index} className={`rounded border px-2 py-1.5 ${item.isValid ? 'border-line' : 'border-red-300 bg-red-50 dark:bg-red-900/20'}`}>
                <span className="font-medium">#{item.index + 1}</span> {String(item.data.title ?? '(sin título)')}
                {item.isConfirmedDuplicate && <Badge className="ml-2 bg-amber-100 text-amber-800">duplicado confirmado</Badge>}
                {item.isPossibleDuplicate && <Badge className="ml-2 bg-sky-100 text-sky-800">posible duplicado</Badge>}
                {item.errors.length > 0 && <span className="ml-2 text-red-600">{item.errors.join('; ')}</span>}
              </div>
            ))}
          </div>
        </Card>
      )}

      {result && (
        <Card className={result.recordsRejected > 0 ? 'border-amber-300' : 'border-green-300'}>
          <h2 className="mb-1 text-sm font-semibold">Resultado de la importación</h2>
          <p className="text-sm text-ink-soft">
            Recibidos: {result.recordsReceived} · Creados: {result.recordsCreated} · Actualizados: {result.recordsUpdated} · Rechazados: {result.recordsRejected}
          </p>
          {result.errors.length > 0 && (
            <ul className="mt-2 max-h-40 space-y-1 overflow-y-auto text-xs text-red-600">
              {result.errors.map((err: string, i: number) => <li key={i}>{err}</li>)}
            </ul>
          )}
        </Card>
      )}

      <Card>
        <h2 className="mb-2 text-sm font-semibold">Historial de importaciones</h2>
        {history.isLoading && <Skeleton className="h-16" />}
        {history.data && history.data.length === 0 && <EmptyState title="Sin importaciones todavía" />}
        {history.data && history.data.length > 0 && (
          <table className="data">
            <thead><tr><th>Fecha</th><th>Formato</th><th>Origen</th><th>Archivo</th><th>Recibidos</th><th>Creados</th><th>Actualizados</th><th>Rechazados</th></tr></thead>
            <tbody>
              {history.data.map((h) => (
                <tr key={h.id}>
                  <td className="whitespace-nowrap">{formatDateTime(h.importedAt)}</td>
                  <td><Badge className="bg-line">{h.format.toUpperCase()}</Badge></td>
                  <td>{h.source}</td>
                  <td className="max-w-40 truncate">{h.fileName ?? '—'}</td>
                  <td>{h.recordsReceived}</td>
                  <td>{h.recordsCreated}</td>
                  <td>{h.recordsUpdated}</td>
                  <td>{h.recordsRejected}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </Card>
    </div>
  );
}
