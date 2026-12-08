# INTEGRATION — Contrato para agentes externos

Esta documentación permite que **cualquier aplicación, IA o servicio externo** envíe ofertas laborales a JobTracker AI sin conocer su implementación interna. El sistema no busca ofertas: la búsqueda es responsabilidad exclusiva de los agentes.

- URL base: la pública del backend desplegado (ejemplo ilustrativo: `https://MI-BACKEND.runasp.net`; se configura después del despliegue).
- Especificación OpenAPI: [`docs/openapi.json`](./openapi.json) · UI: `https://MI-BACKEND/swagger`.
- Colección Postman: [`docs/jobtracker-ai.postman_collection.json`](./jobtracker-ai.postman_collection.json) y entorno sin credenciales: [`docs/jobtracker-ai.postman_environment.json`](./jobtracker-ai.postman_environment.json).
- JSON Schema para validar payloads: [`docs/batch-payload.schema.json`](./batch-payload.schema.json).

## 1. Obtener credenciales

1. Iniciar sesión en el frontend → **Agentes externos** → crear un agente (nombre y proveedor libres, no hay enumeración fija).
2. Generar una **API Key**. La clave completa (`jtk_…`) se muestra **una única vez**; solo se almacena el hash y se muestra el prefix.
3. Copiar los ejemplos de integración desde la pantalla del agente (URL, headers, cURL, Python, JavaScript, C#).

## 2. Endpoint principal

```
POST /api/v1/job-offers/batch
```

**Headers**

| Header | Obligatorio | Descripción |
| --- | --- | --- |
| `Content-Type: application/json` | Sí | |
| `X-API-Key` | Sí | Clave del agente; identifica automáticamente al agente y su dueño |
| `Idempotency-Key` | Recomendado | Identificador único del pedido (p. ej. UUID). Un reintento con la misma clave devuelve la misma respuesta sin reprocesar |

Permisos requeridos en la clave: `SubmitBatch` (o `SubmitOffers`). El agente debe estar activo.

## 3. Contrato JSON de solicitud

```json
{
  "externalExecutionId": "search-execution-001",
  "startedAt": "2026-12-08T10:00:00Z",
  "finishedAt": "2026-12-08T10:05:00Z",
  "executionStatus": "Completed",
  "offersFound": 1,
  "portalsConsulted": ["LinkedIn", "Indeed"],
  "errors": [],
  "offers": [
    {
      "externalId": "ejemplo-123456",
      "title": "Software Developer",
      "company": "Empresa de ejemplo",
      "description": "Descripción de la oportunidad laboral.",
      "requirements": "Requisitos informados en la publicación.",
      "responsibilities": null,
      "benefits": null,
      "seniority": "SemiSenior",
      "technologies": ["C#", ".NET", "SQL Server"],
      "country": "Argentina",
      "location": "Buenos Aires",
      "workMode": "Remote",
      "employmentType": "FullTime",
      "publishedAt": null,
      "publicationDatePrecision": "Unknown",
      "portal": "LinkedIn",
      "originalUrl": "https://example.com/job/123456",
      "applicationUrl": "https://example.com/job/123456",
      "salaryMinimum": null,
      "salaryMaximum": null,
      "salaryCurrency": null,
      "salaryPeriod": null,
      "compatibilityScore": null,
      "compatibilityExplanation": null,
      "verificationStatus": "PendingVerification",
      "lastVerifiedAt": null
    }
  ]
}
```

### Campos

| Campo | Obligatorio | Tipo/Límite | Notas |
| --- | --- | --- | --- |
| `title` | ✅ | string ≤ 300 | |
| `company` | ✅ | string ≤ 200 | |
| `portal` | ✅ | string ≤ 100 | Nombre del portal de origen (libre) |
| `originalUrl` | ✅ | URL http/https absoluta ≤ 2000 | Se normaliza (se eliminan `utm_*`, `fbclid`, `gclid`, etc.) |
| `applicationUrl` | ⬜ | URL http/https | Enlace directo de postulación |
| `externalId` | ⬜ | string ≤ 200 | Identificador dentro del portal |
| `description`, `requirements`, `responsibilities`, `benefits` | ⬜ | ≤ 20000 | |
| `seniority` | ⬜ | `Trainee, Junior, SemiSenior, Senior, Lead, Architect, NotSpecified` | |
| `workMode` | ⬜ | `Remote, Hybrid, OnSite, NotSpecified` | |
| `employmentType` | ⬜ | `FullTime, PartTime, Permanent, Contractor, Freelance, Internship, Temporary, NotSpecified` | |
| `verificationStatus` | ⬜ | `VerifiedActive, PendingVerification, Unreachable, Expired, Removed` | El backend **no verifica** publicaciones: solo registra lo informado |
| `publicationDatePrecision` | ⬜ | `Exact, DateOnly, Approximate, Unknown` | |
| `publishedAt`, `lastVerifiedAt` | ⬜ | ISO 8601 UTC | Rango razonable (≥ 1990 y ≤ ahora + 2 días) |
| `salaryMinimum/Maximum` | ⬜ | decimal ≥ 0 | |
| `salaryCurrency`, `salaryPeriod` | ⬜ | string | |
| `compatibilityScore` | ⬜ | decimal 0–100 | **Opcional y provisto por el agente**; el backend no calcula compatibilidad |
| `compatibilityExplanation` | ⬜ | ≤ 4000 | Explicación textual del agente |
| `technologies` | ⬜ | string[] ≤ 50 | Se normalizan/deduplican |
| `offers` | ✅ | array ≤ 200 | Máximo por solicitud |
| `executionStatus` | ⬜ | `Pending, Running, Completed, PartiallyCompleted, Failed` | Estado de la ejecución informada |

Los datos de ejemplo son ilustrativos: no deben enviarse a producción tal cual.

## 4. Respuesta

```json
{
  "success": true,
  "executionId": "id-de-la-ejecución-registrada",
  "received": 1,
  "created": 1,
  "updated": 0,
  "duplicates": 0,
  "rejected": 0,
  "items": [
    { "index": 0, "jobOfferId": "…", "result": "Created", "message": "Oferta registrada correctamente." }
  ],
  "errors": []
}
```

- `items[].result`: `Created` (nueva), `Updated` (duplicado confirmado con datos nuevos), `Duplicate` (ya registrada por este agente), `Rejected` (ítem inválido, con `message` con el motivo).
- Los lotes parcialmente válidos se procesan: un ítem inválido no afecta a los demás.
- `success: true` indica que el pedido fue **persistido**; si la persistencia falla, la respuesta es 5xx con ProblemDetails.

## 5. Detección de duplicados

- **Confirmado**: mismo `externalId` en el mismo portal, o misma URL original/postulación normalizada → la oferta existente se actualiza y se agrega la fuente.
- **Posible** (título + empresa + ubicación iguales, URL distinta): **no se fusiona**; se crea una oferta nueva y la coincidencia se puede consultar vía `POST /api/v1/job-offers/check-duplicate`.
- Si cinco agentes encuentran la misma publicación, existirá **una sola oferta** con cinco fuentes registradas (`GET /api/v1/job-offers/{id}/sources`).

## 6. Códigos HTTP y errores

| Código | Situación |
| --- | --- |
| 200 | Lote procesado (revisar `items[].result` y `rejected`) |
| 409 | Misma `Idempotency-Key` con contenido distinto: genera una clave nueva |
| 409 | **Reutilización de la `Idempotency-Key` con un contenido diferente**: genera una clave nueva |
| 400 | Envelope inválido (p. ej. `offers` nulo, > 200 ofertas, `executionStatus` desconocido) — ProblemDetails |
| 401 | `X-API-Key` ausente, inválida, vencida o revocada; agente desactivado |
| 429 | Rate limit (30 lotes/min por IP por defecto) |
| 500 | Error interno — la persistencia NO ocurrió; reintente con la misma `Idempotency-Key` |

Ejemplo de error:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "No autorizado",
  "status": 401,
  "detail": "API Key inválida, vencida o revocada."
}
```

## 7. Reintentos e idempotencia

1. Generar un `Idempotency-Key` único por lote (UUID) y conservarlo hasta confirmar la respuesta.
2. Ante timeout o error 5xx, reintentar **con la misma clave**: el backend devuelve la respuesta original sin duplicar ofertas.
3. Ante error 401, no reintentar automáticamente: la clave fue revocada o vencida.
3bis. **Nunca reutilices una `Idempotency-Key` con contenido diferente**: el backend responde `409 Conflict`.
4. Esperar al menos 3 segundos entre reintentos; máximo recomendado de 3 intentos.
5. Ejecuciones exitosas **sin ofertas** deben registrarse igualmente (envíe `offers: []`); una búsqueda fallida se informa con `executionStatus: "Failed"`. El backend no considera exitosa una búsqueda de la que no recibió información.

## 8. Consulta de duplicados (opcional)

```bash
curl -X POST https://MI-BACKEND/api/v1/job-offers/check-duplicate \
  -H "X-API-Key: TU_API_KEY" -H "Content-Type: application/json" \
  -d '{"title":"Puesto","company":"Empresa","portal":"Portal","originalUrl":"https://portal.example/job/1"}'
```

Respuesta limitada: `isConfirmedDuplicate`, `confirmedMatches` y `possibleMatches` (sin notas ni datos privados).

## 9. Ejemplos funcionales

### cURL
```bash
curl -X POST https://MI-BACKEND/api/v1/job-offers/batch \
  -H "Content-Type: application/json" \
  -H "X-API-Key: TU_API_KEY" \
  -H "Idempotency-Key: $(uuidgen)" \
  -d @lote.json
```

### Python
```python
import requests

BASE = "https://MI-BACKEND"
payload = {
    "externalExecutionId": "exec-001",
    "executionStatus": "Completed",
    "offersFound": 1,
    "portalsConsulted": ["Portal"],
    "offers": [{
        "title": "Puesto", "company": "Empresa", "portal": "Portal",
        "originalUrl": "https://portal.example/job/1",
    }],
}
r = requests.post(f"{BASE}/api/v1/job-offers/batch",
                  headers={"X-API-Key": "TU_API_KEY", "Idempotency-Key": "pedido-001"},
                  json=payload, timeout=30)
r.raise_for_status()
print(r.json())
```

### JavaScript
```javascript
const res = await fetch("https://MI-BACKEND/api/v1/job-offers/batch", {
  method: "POST",
  headers: {
    "Content-Type": "application/json",
    "X-API-Key": "TU_API_KEY",
    "Idempotency-Key": crypto.randomUUID(),
  },
  body: JSON.stringify({ offers: [{ title: "Puesto", company: "Empresa", portal: "Portal", originalUrl: "https://portal.example/job/1" }] }),
});
console.log(await res.json());
```

### C#
```csharp
using var client = new HttpClient();
client.DefaultRequestHeaders.Add("X-API-Key", "TU_API_KEY");
client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
var payload = new
{
    offers = new[] { new { title = "Puesto", company = "Empresa", portal = "Portal", originalUrl = "https://portal.example/job/1" } }
};
var response = await client.PostAsJsonAsync("https://MI-BACKEND/api/v1/job-offers/batch", payload);
```

## 9bis. Registro de ejecuciones sin envío de ofertas (opcional)

Un agente puede registrar el resultado de una búsqueda **sin enviar ofertas** de dos formas:
1. Enviando un lote con `offers: []` y `executionStatus: "Failed"` (queda como fallida, sin contar como exitosa).
2. Vía `POST /api/v1/search-executions` con header `X-API-Key` y permiso `ManageExecutions`:

```json
{ "externalExecutionId": "exec-42", "startedAt": "…", "finishedAt": "…",
  "executionStatus": "Failed", "offersFound": 0,
  "portalsConsulted": ["Portal"], "errors": ["timeout"] }
```

Actualización posterior de la misma ejecución: `PATCH /api/v1/search-executions/{id}` (solo ejecuciones propias del agente). El estado informado por el agente se conserva tal cual; el sistema separa siempre el estado de la **búsqueda** (informado) del de la **recepción/persistencia** (contadores de la respuesta).

## 10. Importación alternativa (JSON) para agentes sin HTTP

Si el agente no puede realizar solicitudes HTTP, el usuario puede copiar su salida en el frontend → **Importar datos → JSON**, que valida, muestra una vista previa con detección de duplicados y solicita confirmación antes de importar. También es posible automatizar la generación del JSON con servicios intermediarios gratuitos (Google Apps Script con un disparador temporal que publique hacia la API, GitHub Actions programados, o webhooks de servicios como Zapier/Make en su capa gratuita). Estas integraciones son opcionales y quedan fuera del alcance del backend.

## 11. Lo que los agentes NO pueden hacer

Eliminar ofertas, modificar postulaciones, consultar notas personales, administrar usuarios, administrar otros agentes ni acceder directamente a SQL Server. El backend rechaza estas operaciones para principales de tipo agente.
