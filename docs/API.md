# API — JobTracker AI

- URL base: la pública del backend desplegado (ejemplo: `https://MI-BACKEND.runasp.net`)
- Versionado: `/api/v1/`
- UI interactiva: `https://MI-BACKEND/swagger`
- Especificación OpenAPI: [`docs/openapi.json`](./openapi.json) (exportada desde Swagger)

## Autenticación

| Tipo | Quién | Cómo |
| --- | --- | --- |
| JWT Bearer | Usuarios (frontend) | `Authorization: Bearer <token>` tras `POST /api/v1/auth/login` |
| API Key | Agentes externos | Header `X-API-Key: <clave>` sobre `POST /job-offers`, `POST /job-offers/batch`, `POST /job-offers/check-duplicate` |

## Códigos HTTP

| Código | Uso |
| --- | --- |
| 409 | Conflicto de idempotencia (misma `Idempotency-Key` con contenido distinto) |
| Código | Uso |
| --- | --- |
| 200 / 201 | Operación exitosa (201 en creación) |
| 400 | Validación fallida (ProblemDetails con `errors` por campo) |
| 401 | Credenciales ausentes/inválidas (JWT o API Key) |
| 403 | Operación prohibida para el tipo de principal (p. ej. agente intentando eliminar) |
| 404 | Recurso no encontrado o sin permiso |
| 409 | Conflicto (seguimiento duplicado; reutilización de `Idempotency-Key` con otro contenido) |
| 422 | Regla de negocio violada |
| 429 | Límite de solicitudes (rate limiting) excedido |
| 500 | Error no controlado (ProblemDetails genérico, sin detalles internos) |

Los errores usan RFC 7807 (`application/problem+json`) con `type`, `title`, `status`, `detail` y `errors` opcionales.

## Endpoints

### Autenticación — `/api/v1/auth`
| Método | Ruta | Descripción |
| --- | --- | --- |
| POST | `/login` | Devuelve `accessToken` (30 min), `refreshToken` (7 días, rotación) |
| POST | `/refresh` | Rota el refresh token; reutilización detectada revoca la familia |
| POST | `/logout` | Revoca el refresh token recibido |
| GET | `/me` | Usuario actual (requiere JWT) |
| POST | `/change-password` | Cambio de contraseña (mín. 10 caracteres con mayúscula, minúscula y número) |

### Ofertas laborales — `/api/v1/job-offers`
| Método | Ruta | Descripción |
| --- | --- | --- |
| GET | `/` | Listado con filtros combinables, orden y paginación server-side (`?search=&company=&seniority=&workMode=&portal=&agentId=&sortBy=&page=&pageSize=`) |
| GET | `/{id}` | Detalle completo |
| POST | `/` | Recepción individual (usuario o agente; el agente pasa por el pipeline completo de fuentes/ejecución) |
| POST | `/batch` | **Recepción masiva (endpoint principal de agentes)** — ver `INTEGRATION.md` |
| POST | `/check-duplicate` | Detección de duplicados (respuesta limitada; no expone notas ni datos privados) |
| PUT | `/{id}` | Edición manual (marca `isManuallyEdited` y protege los campos frente a sobreescritura por agentes) |
| DELETE | `/{id}` | Eliminación controlada (**prohibido para agentes**) |
| PATCH | `/{id}/archive` · `/{id}/restore` | Archivado / restauración |
| GET | `/{id}/sources` | Fuentes registradas (agente/portal/ejecución) |

### Postulaciones — `/api/v1/applications`
`GET /` (filtros `status`, `priority`, `favoritesOnly`, `noResponseOnly`, `noResponseDays`), `GET /{id}`, `POST /` (una por oferta y usuario), `PUT /{id}`, `PATCH /{id}/status` (registra `ApplicationHistory`), `PATCH /{id}/favorite`, `PATCH /{id}/priority`, `GET /{id}/history`, `DELETE /{id}`.

### Notas — `/api/v1/applications/{id}/notes` y `/api/v1/notes/{id}`
`GET`, `POST`, `PUT`, `DELETE`. Solo accesibles para el usuario propietario; los agentes no pueden consultarlas.

### Agentes y API Keys — `/api/v1/agents`, `/api/v1/api-keys`
`GET /agents`, `GET /agents/{id}` (con métricas), `POST`, `PUT`, `PATCH /{id}/status`, `DELETE` (si tiene ofertas, se desactiva para conservar trazabilidad). `GET /agents/{id}/api-keys`, `POST /agents/{id}/api-keys` (devuelve la clave completa **una sola vez**), `POST /api-keys/{id}/revoke`, `POST /api-keys/{id}/rotate` (revoca + genera).

### Ejecuciones de búsqueda — `/api/v1/search-executions`
| Método | Ruta | Autenticación | Descripción |
| --- | --- | --- | --- |
| GET | `/` | JWT | Listado (filtros por agente, estado y fechas) |
| GET | `/{id}` | JWT | Detalle |
| POST | `/` | **API Key** (permiso `ManageExecutions`) | Registro de una ejecución informada por el agente (estado preservado tal cual; una búsqueda fallida con cero ofertas queda como `failed` y no cuenta como exitosa) |
| PATCH | `/{id}` | **API Key** (permiso `ManageExecutions`) | Actualización de una ejecución propia del agente |

Los agentes también registran ejecuciones automáticamente al usar `/job-offers/batch`.

### Dashboard — `/api/v1/dashboard`
`GET summary`, `GET statistics?type=technology|seniority|workmode|company|portal|status|agent`, `GET activity`, `GET technologies`, `GET agents`, `GET portals`, `GET application-funnel`, `GET timeline?from=&to=`. Todos los indicadores se calculan con datos reales; una base vacía devuelve ceros, nunca datos ficticios.

### Importación / exportación — `/api/v1/import`, `/api/v1/export`
- `POST /import/json/preview` — valida y detecta duplicados antes de importar (cuerpo `{ "json": "…", "agentId": "…??" }`).
- `POST /import/json` — confirma la importación.
- `POST /import/csv/preview` — devuelve encabezados y filas de muestra (multipart, máx. 5 MB).
- `POST /import/csv` — importa registros ya mapeados por el frontend.
- `GET /import/history` — historial de importaciones.
- `GET /export/json|csv|excel` — exporta ofertas (todas o filtradas; XLSX vía ClosedXML, CSV protegido contra inyección de fórmulas).
- `GET /export/applications-csv`, `GET /export/executions-csv`.

### Soporte
`GET/POST/DELETE /api/v1/tags`, `GET /api/v1/technologies`, `GET/POST/PUT/PATCH/DELETE /api/v1/reminders` (+ `PATCH /{id}/complete`), `GET/PUT /api/v1/config/preferences`, `GET /api/v1/system/version`, `GET /health`.

## Formato de respuesta del lote (`POST /job-offers/batch`)

```json
{
  "success": true,
  "executionId": "…",
  "received": 2,
  "created": 2,
  "updated": 0,
  "duplicates": 0,
  "rejected": 0,
  "items": [
    { "index": 0, "jobOfferId": "…", "result": "Created", "message": "Oferta registrada correctamente." }
  ],
  "errors": []
}
```

`result` por ítem: `Created` | `Updated` | `Duplicate` | `Rejected`. Los lotes parcialmente válidos se procesan: los registros incorrectos no provocan la pérdida de los válidos.

## Ejemplos

### Login (curl)
```bash
curl -X POST https://MI-BACKEND/api/v1/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"usuario@ejemplo.com","password":"TU_CONTRASEÑA"}'
```

### Listado filtrado
```bash
curl "https://MI-BACKEND/api/v1/job-offers?page=1&pageSize=25&seniority=Senior&workMode=Remote&sortBy=compatibility_desc" \
  -H "Authorization: Bearer $TOKEN"
```

### Cambio de estado de una postulación
```bash
curl -X PATCH https://MI-BACKEND/api/v1/applications/ID/status \
  -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{"status":"Applied","notes":"Envié la candidatura"}'
```

## Idempotencia y autorización (v1.1)

- La idempotencia se evalúa **después** de autenticar y autorizar; los registros se asocian a usuario + agente + endpoint + clave + **hash SHA-256 del cuerpo**. Misma clave con contenido distinto → `409`.
- Solicitudes concurrentes con la misma clave se serializan por clave (el perdedor de una carrera multi-instancia reproduce la respuesta almacenada).
- Políticas de autorización explícitas: `UserOnly` (reserva), `AgentBatch`, `AgentDuplicate`, `AgentExecution`, `OfferSubmit` y `DuplicateCheck`. Swagger declara los esquemas reales por endpoint (Bearer, ApiKey o ambos como alternativas).

## Límites

- Máximo 200 ofertas por lote (configurable vía código, `IngestService.MaxOffersPerBatch`).
- Rate limiting: 120 req/min por IP (general), 30 req/min para el lote masivo (configurable en `appsettings.json` → `RateLimiting`).
- Tamaño de página máximo: 100. Exportación: hasta 5000 registros por archivo.
