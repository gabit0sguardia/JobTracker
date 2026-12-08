import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Bot, Copy, KeyRound, Plus, RefreshCw, ShieldOff } from "lucide-react";
import { api, apiBase } from '@/services/api';
import type { AiAgent, ApiKey } from '@/types';
import { Badge, Card, ConfirmDialog, EmptyState, Modal, Skeleton, useToast } from '@/components/ui';
import { formatDateTime } from '@/utils/format';

export default function AgentsPage() {
  const qc = useQueryClient();
  const toast = useToast();
  const [creating, setCreating] = useState(false);
  const [editing, setEditing] = useState<AiAgent | null>(null);
  const [form, setForm] = useState({ name: '', provider: '', description: '', color: '#6366f1' });
  const [keyAgentId, setKeyAgentId] = useState<string | null>(null);
  const [createdKey, setCreatedKey] = useState<string | null>(null);
  const [toDeactivate, setToDeactivate] = useState<AiAgent | null>(null);
  const [toDelete, setToDelete] = useState<AiAgent | null>(null);

  const agents = useQuery({ queryKey: ['agents'], queryFn: () => api<AiAgent[]>('/api/v1/agents') });
  const keys = useQuery({
    queryKey: ['api-keys', keyAgentId],
    queryFn: () => api<ApiKey[]>(`/api/v1/agents/${keyAgentId}/api-keys`),
    enabled: !!keyAgentId,
  });

  const saveMutation = useMutation({
    mutationFn: () =>
      editing
        ? api(`/api/v1/agents/${editing.id}`, { method: 'PUT', body: form })
        : api<{ id: string }>('/api/v1/agents', { method: 'POST', body: form }),
    onSuccess: () => {
      toast('success', editing ? 'Agente actualizado' : 'Agente creado');
      setCreating(false); setEditing(null);
      qc.invalidateQueries({ queryKey: ['agents'] });
    },
    onError: (e: Error) => toast('error', e.message),
  });

  const createKeyMutation = useMutation({
    mutationFn: (agentId: string) => api<{ rawKey: string }>(`/api/v1/agents/${agentId}/api-keys`, {
      method: 'POST',
      body: { name: 'Key principal', permissions: ['SubmitOffers', 'SubmitBatch', 'CheckDuplicates', 'ManageExecutions'] },
    }),
    onSuccess: (data) => { setCreatedKey(data.rawKey); qc.invalidateQueries({ queryKey: ['api-keys'] }); qc.invalidateQueries({ queryKey: ['agents'] }); },
    onError: (e: Error) => toast('error', e.message),
  });

  const revokeMutation = useMutation({
    mutationFn: (keyId: string) => api(`/api/v1/api-keys/${keyId}/revoke`, { method: 'POST' }),
    onSuccess: () => { toast('success', 'API Key revocada'); qc.invalidateQueries({ queryKey: ['api-keys'] }); qc.invalidateQueries({ queryKey: ['agents'] }); },
    onError: (e: Error) => toast('error', e.message),
  });

  const rotateMutation = useMutation({
    mutationFn: (keyId: string) => api<{ rawKey: string }>(`/api/v1/api-keys/${keyId}/rotate`, { method: 'POST' }),
    onSuccess: (data) => { setCreatedKey(data.rawKey); qc.invalidateQueries({ queryKey: ['api-keys'] }); qc.invalidateQueries({ queryKey: ['agents'] }); },
    onError: (e: Error) => toast('error', e.message),
  });

  const statusMutation = useMutation({
    mutationFn: ({ id, isActive }: { id: string; isActive: boolean }) =>
      api(`/api/v1/agents/${id}/status`, { method: 'PATCH', body: { isActive } }),
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['agents'] }); toast('success', 'Estado del agente actualizado'); },
    onError: (e: Error) => toast('error', e.message),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => api(`/api/v1/agents/${id}`, { method: 'DELETE' }),
    onSuccess: (res: unknown) => {
      qc.invalidateQueries({ queryKey: ['agents'] });
      const body = res as { deactivated?: boolean; message?: string };
      toast(body?.deactivated ? 'info' : 'success', body?.message ?? 'Agente eliminado');
    },
    onError: (e: Error) => toast('error', e.message),
  });

  const openKeys = (agentId: string) => { setKeyAgentId(agentId); setCreatedKey(null); };

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold">Agentes externos</h1>
        <button className="btn-primary" onClick={() => { setForm({ name: '', provider: '', description: '', color: '#6366f1' }); setCreating(true); }}>
          <Plus size={15} /> Crear agente
        </button>
      </div>

      {agents.isLoading && <Skeleton className="h-40" />}
      {agents.data && agents.data.length === 0 && (
        <Card><EmptyState icon={<Bot size={36} />} title="Sin agentes configurados"
          hint="Creá un agente para cada aplicación, IA o servicio que enviará ofertas. Cada agente puede tener sus propias API Keys." /></Card>
      )}

      <div className="grid gap-4 lg:grid-cols-2">
        {(agents.data ?? []).map((a) => (
          <Card key={a.id} className="space-y-3">
            <div className="flex items-start justify-between gap-2">
              <div className="flex items-center gap-3">
                <span className="h-8 w-8 rounded-lg" style={{ backgroundColor: a.color }} aria-hidden />
                <div>
                  <p className="font-semibold">{a.name}</p>
                  <p className="text-xs text-ink-soft">Proveedor: {a.provider}</p>
                </div>
              </div>
              <Badge className={a.isActive ? 'bg-green-100 text-green-800 dark:bg-green-900/40 dark:text-green-300' : 'bg-stone-100 text-stone-700'}>
                {a.isActive ? 'Activo' : 'Inactivo'}
              </Badge>
            </div>
            {a.description && <p className="text-sm text-ink-soft">{a.description}</p>}
            <div className="grid grid-cols-2 gap-2 text-xs text-ink-soft sm:grid-cols-4">
              <div><p className="font-semibold text-ink">{a.totalExecutions}</p>Búsquedas</div>
              <div><p className="font-semibold text-ink">{a.successRate}%</p>Éxito</div>
              <div><p className="font-semibold text-ink">{a.offersCreated}</p>Ofertas nuevas</div>
              <div><p className="font-semibold text-ink">{a.duplicatesDetected}</p>Duplicados</div>
              <div><p className="font-semibold text-ink">{a.errors}</p>Errores</div>
              <div><p className="font-semibold text-ink">{a.activeApiKeys}</p>Keys activas</div>
              <div className="col-span-2"><p className="font-semibold text-ink">{formatDateTime(a.lastExecutionAt)}</p>Última ejecución</div>
            </div>
            <div className="flex flex-wrap gap-2">
              <button className="btn-ghost text-xs" onClick={() => { setForm({ name: a.name, provider: a.provider, description: a.description ?? '', color: a.color }); setEditing(a); }}>Editar</button>
              <button className="btn-ghost text-xs" onClick={() => statusMutation.mutate({ id: a.id, isActive: !a.isActive })}>
                {a.isActive ? 'Desactivar' : 'Activar'}
              </button>
              <button className="btn-ghost text-xs" onClick={() => createKeyMutation.mutate(a.id)}><KeyRound size={13} /> Nueva API Key</button>
              <button className="btn-ghost text-xs" onClick={() => openKeys(a.id)}>Ver API Keys</button>
              <button className="btn-ghost text-xs" onClick={() => setToDelete(a)}>Eliminar</button>
            </div>
          </Card>
        ))}
      </div>

      {/* Modal crear/editar agente */}
      <Modal open={creating || !!editing} onClose={() => { setCreating(false); setEditing(null); }} title={editing ? 'Editar agente' : 'Nuevo agente'}>
        <div className="space-y-3">
          <label className="block"><span className="mb-1 block text-sm font-medium">Nombre *</span>
            <input className="input" value={form.name} onChange={(e) => setForm((f) => ({ ...f, name: e.target.value }))} /></label>
          <label className="block"><span className="mb-1 block text-sm font-medium">Proveedor</span>
            <input className="input" placeholder="Ej.: Claude, ChatGPT, n8n, script propio…" value={form.provider} onChange={(e) => setForm((f) => ({ ...f, provider: e.target.value }))} /></label>
          <label className="block"><span className="mb-1 block text-sm font-medium">Descripción</span>
            <textarea className="input min-h-16" value={form.description} onChange={(e) => setForm((f) => ({ ...f, description: e.target.value }))} /></label>
          <label className="block"><span className="mb-1 block text-sm font-medium">Color</span>
            <input type="color" className="h-9 w-16 rounded border border-line" value={form.color} onChange={(e) => setForm((f) => ({ ...f, color: e.target.value }))} /></label>
          <div className="flex justify-end gap-2">
            <button className="btn-ghost" onClick={() => { setCreating(false); setEditing(null); }}>Cancelar</button>
            <button className="btn-primary" disabled={!form.name.trim()} onClick={() => saveMutation.mutate()}>Guardar</button>
          </div>
        </div>
      </Modal>

      {/* Modal API Keys + configuración de integración */}
      <Modal open={!!keyAgentId} onClose={() => setKeyAgentId(null)} title="API Keys e integración" wide>
        {createdKey && (
          <Card className="mb-4 border-green-300 bg-green-50 dark:bg-green-900/20">
            <p className="text-sm font-medium">¡Copiá tu API Key ahora! No se volverá a mostrar.</p>
            <div className="mt-2 flex items-center gap-2">
              <code className="min-w-0 flex-1 truncate rounded bg-surface px-2 py-1.5 text-xs">{createdKey}</code>
              <button className="btn-ghost" onClick={() => { navigator.clipboard.writeText(createdKey); toast('success', 'API Key copiada'); }}>
                <Copy size={14} />
              </button>
            </div>
          </Card>
        )}

        {keys.isLoading && <Skeleton className="h-24" />}
        {keys.data && (
          <table className="data mb-4">
            <thead><tr><th>Nombre</th><th>Prefix</th><th>Permisos</th><th>Último uso</th><th>Estado</th><th>Acciones</th></tr></thead>
            <tbody>
              {keys.data.map((k) => (
                <tr key={k.id}>
                  <td>{k.name}</td>
                  <td><code className="text-xs">{k.keyPrefix}…</code></td>
                  <td className="max-w-48 truncate text-xs">{k.permissions}</td>
                  <td className="whitespace-nowrap text-xs">{formatDateTime(k.lastUsedAt)}</td>
                  <td><Badge className={k.isActive ? 'bg-green-100 text-green-800' : 'bg-red-100 text-red-700'}>{k.isActive ? 'Activa' : 'Revocada'}</Badge></td>
                  <td>
                    <div className="flex gap-1">
                      {k.isActive && (
                        <>
                          <button className="btn-ghost text-xs" onClick={() => rotateMutation.mutate(k.id)} title="Renovar"><RefreshCw size={13} /></button>
                          <button className="btn-ghost text-xs text-red-600" onClick={() => revokeMutation.mutate(k.id)} title="Revocar"><ShieldOff size={13} /></button>
                        </>
                      )}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}

        <IntegrationConfig agentName={agents.data?.find((a) => a.id === keyAgentId)?.name ?? 'agente'} apiKeyPrefix={keys.data?.find((k) => k.isActive)?.keyPrefix ?? 'TU_API_KEY'} />
      </Modal>

      <ConfirmDialog open={!!toDeactivate} onClose={() => setToDeactivate(null)} onConfirm={() => toDeactivate && statusMutation.mutate({ id: toDeactivate.id, isActive: false })}
        title="Desactivar agente" message={`El agente "${toDeactivate?.name}" dejará de aceptar envíos.`} confirmLabel="Desactivar" />
      <ConfirmDialog open={!!toDelete} onClose={() => setToDelete(null)} onConfirm={() => toDelete && deleteMutation.mutate(toDelete.id)}
        title="Eliminar agente" message={`Si "${toDelete?.name}" tiene ofertas registradas, se desactivará en lugar de eliminarse para conservar la trazabilidad.`} />
    </div>
  );
}

function CopyRow({ label, value }: { label: string; value: string }) {
  const toast = useToast();
  return (
    <div className="flex items-start gap-2">
      <div className="min-w-0 flex-1">
        <p className="mb-1 text-xs font-medium text-ink-soft">{label}</p>
        <pre className="overflow-x-auto rounded-lg bg-surface-2 p-2 text-xs whitespace-pre-wrap">{value}</pre>
      </div>
      <button className="btn-ghost shrink-0" aria-label={`Copiar ${label}`}
        onClick={() => { navigator.clipboard.writeText(value); toast('success', `${label} copiado`); }}>
        <Copy size={14} />
      </button>
    </div>
  );
}

function IntegrationConfig({ agentName, apiKeyPrefix }: { agentName: string; apiKeyPrefix: string }) {
  const batchUrl = `${apiBase}/api/v1/job-offers/batch`;
  const exampleJson = JSON.stringify({
    externalExecutionId: 'search-execution-001',
    startedAt: new Date().toISOString(),
    finishedAt: new Date().toISOString(),
    executionStatus: 'Completed',
    offersFound: 1,
    portalsConsulted: ['Portal'],
    errors: [],
    offers: [{
      externalId: 'ejemplo-123',
      title: 'Puesto de ejemplo',
      company: 'Empresa de ejemplo',
      description: 'Descripción de la oportunidad laboral.',
      seniority: 'SemiSenior',
      technologies: ['C#'],
      portal: 'Portal',
      originalUrl: 'https://portal.example/job/123',
      applicationUrl: 'https://portal.example/job/123',
      workMode: 'Remote',
      verificationStatus: 'PendingVerification',
    }],
  }, null, 2);

  return (
    <div className="space-y-3">
      <h3 className="text-sm font-semibold">Configuración de integración — {agentName}</h3>
      <CopyRow label="Endpoint masivo (POST)" value={batchUrl} />
      <CopyRow label="Endpoint individual (POST)" value={`${apiBase}/api/v1/job-offers`} />
      <CopyRow label="Headers" value={`Content-Type: application/json\nX-API-Key: <TU_API_KEY>\nIdempotency-Key: <ID_UNICO_DE_PEDIDO>`} />
      <CopyRow label="Ejemplo cURL" value={`curl -X POST ${batchUrl} \\\n  -H "Content-Type: application/json" \\\n  -H "X-API-Key: TU_API_KEY" \\\n  -H "Idempotency-Key: pedido-001" \\\n  -d '${exampleJson}'`} />
      <CopyRow label="Ejemplo JSON" value={exampleJson} />
      <CopyRow label="Ejemplo Python" value={`import requests\n\nresponse = requests.post(\n    "${batchUrl}",\n    headers={"X-API-Key": "TU_API_KEY", "Idempotency-Key": "pedido-001"},\n    json=${'{'}\n        "offers": [{"title": "Puesto", "company": "Empresa", "portal": "Portal",\n                    "originalUrl": "https://portal.example/job/1"}],\n    ${'}'},\n)\nprint(response.json())`} />
      <CopyRow label="Ejemplo JavaScript" value={`const res = await fetch("${batchUrl}", {\n  method: "POST",\n  headers: { "Content-Type": "application/json", "X-API-Key": "TU_API_KEY", "Idempotency-Key": "pedido-001" },\n  body: JSON.stringify({ offers: [{ title: "Puesto", company: "Empresa", portal: "Portal", originalUrl: "https://portal.example/job/1" }] }),\n});\nconsole.log(await res.json());`} />
      <CopyRow label="Ejemplo C#" value={`using var client = new HttpClient();\nclient.DefaultRequestHeaders.Add("X-API-Key", "TU_API_KEY");\nvar payload = new { offers = new[] { new { title = "Puesto", company = "Empresa", portal = "Portal", originalUrl = "https://portal.example/job/1" } } };\nvar response = await client.PostAsJsonAsync("${batchUrl}", payload);`} />
      <p className="text-xs text-ink-soft">
        Documentación completa en <code>docs/INTEGRATION.md</code>, especificación OpenAPI en <code>docs/openapi.json</code> y UI interactiva en <a className="text-brand-600 underline" href={`${apiBase}/swagger`} target="_blank" rel="noreferrer">{apiBase}/swagger</a>.
        Prefix de la clave activa: <code>{apiKeyPrefix}…</code>
      </p>
    </div>
  );
}
