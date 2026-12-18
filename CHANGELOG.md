# CHANGELOG — JobTracker AI

## v1.3.1 (2026-12-18) — Correcciones de revisión sobre el servidor MCP

Revisión de v1.3 aplicada antes de publicar. Sin cambios de arquitectura, base ni endpoints; solo el módulo MCP y sus pruebas.

### Corregido
- **Permisos de escritura explícitos en MCP** (hallazgo 1): `SubmitBatchAsync` validaba implícitamente (el handler REST presupone que la política `AgentBatch` ya corrió; vía MCP no la hay). Ahora se exige explícitamente: agente autenticado **con** permiso `SubmitBatch` o `SubmitOffers` antes de despachar `ReceiveBatchCommand`, replicando `[Authorize(Policy = AgentBatch)]` del REST. Una API Key válida sin permiso de escritura recibe error MCP controlado y no guarda nada.
- **Aislamiento por usuario de `consultar_ofertas`** (hallazgo 2): verificado y documentado en el código — el `ListJobOffersHandler` (mismo del REST) filtra `j.UserId == userId` del principal autenticado; no existe parámetro para consultar ofertas de otro usuario. Una API Key solo ve las ofertas del usuario dueño de la key.
- **`McpOptions.MaxDescriptionLength` aplicado realmente** (hallazgo 3): la descripción (y requisitos) de cada oferta se trunca al límite configurado (default 20 000) antes de llegar al pipeline; antes la opción existía pero no se aplicaba.
- **`semi_senior` → `SemiSenior`** (hallazgo 4): nuevo `NormalizeEnumName` en la entrada MCP: `semi_senior`/`semi-senior`/`semi senior` → `SemiSenior`, `remoto`/`hibrido`/`presencial` → `Remote`/`Hybrid`/`OnSite`, y sinónimos de tipo de empleo (`full_time`→`FullTime`, `contrato`→`Contractor`, …). Antes estos valores quedaban en `NotSpecified` silenciosamente. El filtro `nivel` de `consultar_ofertas` usa el mismo normalizador.
- El catch redundante de `UnauthorizedAgentException` se eliminó (el chequeo explícito ocurre antes del dispatch).

### Pruebas
- 3 pruebas nuevas en `McpServerTests` (total MCP: 12): **negativa** con API Key válida sin permiso de escritura → `agregar_oferta` y `agregar_ofertas_lote` dan `isError` y el total de ofertas queda IDÉNTICO (verificado contra el REST), mientras `verificar_conexion`/`consultar_ofertas` siguen OK; y `semi_senior`/`hibrido` persisten como `SemiSenior`/`Hybrid`.
- Suite completa: **66 pruebas en verde** (18 unitarias + 48 de integración). Verificaciones en vivo con cURL incluidas.
- **No publicado**: pendiente de despliegue en MonsterASP.NET (ver `docs/MCP.md`).

## v1.3.0 (2026-12-18) — Servidor MCP remoto

Servidor MCP (Model Context Protocol) en `/mcp` para que IAs remotas (Claude, ChatGPT, Gemini, Perplexity y clientes MCP compatibles) busquen ofertas laborales y las guarden en JobTracker AI. Sin cambios de arquitectura: se reutilizan los endpoints, la autenticación y el pipeline de ingesta existentes.

### Servidor MCP
- SDK oficial `ModelContextProtocol.AspNetCore 2.5.0` (compatible .NET 10), transporte HTTP **Streamable** (JSON-RPC sobre POST + SSE) expuesto en **`/mcp`**, habilitado con `Mcp__EnableServer=true` (default off).
- 4 herramientas: `verificar_conexion` (lectura), `agregar_oferta` (escritura, URL original obligatoria + todos los campos del requerimiento: ubicación, modalidad, tecnologías, nivel, fecha, fuente, descripción, salarios…), `agregar_ofertas_lote` (máx. 50 por llamada) y `consultar_ofertas` (filtros + paginación).
- Integración: las herramientas de escritura envían el MISMO `ReceiveBatchCommand` del REST `POST /api/v1/job-offers/batch` → validación, dedup por URL normalizada y procesamiento parcialmente válido idénticos. Resultados claros: guardadas/duplicadas/rechazadas + detalle por oferta con motivo.
- Autenticación: la existente — `X-API-Key` de agente o JWT Bearer (política nueva `McpServer` que acepta ambos esquemas; el fallback solo-Bearer habría bloqueado a los agentes). **Sin escritura anónima**: `/mcp` sin credenciales devuelve 401 antes del protocolo MCP. Guardar con JWT de usuario da error MCP controlado (`isError`), nunca escritura.
- Límites y validación: URL http/https verificada, límites de lote y descripción configurables (`Mcp:MaxOffersPerBatch`, `Mcp:MaxDescriptionLength`).

### Pruebas
- 9 pruebas nuevas `McpServerTests`: 401 anónimo, initialize con API Key, tools/list (4 herramientas), verificar_conexion, alta+duplicado (misma URL no crea dos), URL inválida rechazada con motivo, lote parcialmente válido, consultar_ofertas y JWT (lectura ok / escritura rechazada). Suite total: **63 pruebas en verde** (18 unitarias + 45 integración).
- Pruebas en vivo cURL: initialize/tools/list/tools/call con API Key y JWT; duplicado detectado; URL inválida rechazada; lote parcial procesado; consulta con filtros.
- Documentación: `docs/MCP.md` — conexión por IA con limitaciones reales de planes (ChatGPT Connectors requiere Plus/Pro/Team y OAuth para públicos; Gemini Connected Apps en despliegue progresivo, alternativa Gemini CLI gratuita; Perplexity Labs restringido a Pro/Max; Claude Desktop/Claude.ai y CLI sin costo), variables de entorno, publicación en MonsterASP.NET, prompt listo de búsqueda/carga para .NET, C#, Python, Java, React y Vue en Argentina. **No se afirma publicación**: URL final `https://jobtrackerai-api.runasp.net/mcp` queda pendiente de verificar tras el despliegue (verificación: sin auth debe dar 401, con 404 el flag no está activo).

## v1.2.0 (2026-12-08) — Revisión correctiva puntual

Correcciones sobre v1.1 sin cambiar la arquitectura ni agregar funcionalidades ajenas. Verificación: backend **54 pruebas en verde** (18 unitarias + 36 de integración), frontend **20 Vitest en verde**, lint/build sin errores, smoke test completo SMOKE OK, y verificaciones en vivo del logout en modo cookie y del ciclo de fallo/reintento de la idempotencia.

### 1. Cierre de sesión
- `AppLayout.handleLogout` ahora llama **siempre** al backend vía `logoutApi()` (nueva función en `services/api.ts`), aunque el store no tenga refreshToken: en modo cookie el token solo existe en la cookie HttpOnly y ese request (`credentials: include` + `X-Requested-With`) es la única vía de revocación y borrado de la cookie.
- Backend: `/auth/logout` valida el `Origin` contra la lista CORS (igual que `/refresh`), revoca el token recibido de la cookie **o** del cuerpo, y borra la cookie con los **mismos atributos** de creación (nombre + Path `/api/v1/auth`) — sin Path idéntico el navegador no la elimina.
- Guard de época (`sessionEpoch`) en el store: una renovación concurrente que resuelve después del logout **se descarta** (no restaura una sesión cerrada). Probado con renovación en vuelo + logout intermedio.
- Tras logout el refreshToken persistido es null: recargar la página no re-autentica automáticamente (guard de arranque sin refreshToken y sin cookie borrada).
- 5 pruebas nuevas (`src/tests/logout.test.ts`): modo cookie, modo respaldo, fallo del backend, época/estado y renovación concurrente.
- Riesgo residual del respaldo en localStorage documentado, junto con la **alternativa same-origin vía Cloudflare Pages Functions** (viable en el plan gratuito: 100k requests/día, verificado en developers.cloudflare.com/workers/platform/pricing) en `docs/SECURITY.md`.

### 2. Alcance de idempotencia
- Nuevo campo **`ScopeId` NO nulo** en `IdempotencyRecord` (id del agente; `Guid.Empty` para otros casos): forma parte del índice único `(UserId, ScopeId, IdempotencyKey, RequestPath)`. Se usa un identificador no nulo porque SQL Server considera iguales múltiples NULL en índices únicos, lo que habría impedido que dos agentes compartieran la misma clave.
- El middleware consulta y filtra por `ScopeId`; el ganador recargado tras una excepción de unicidad **verifica su hash** antes de reponer la respuesta (hash distinto → 409, nunca una respuesta ajena).
- Migración `003_AddIdempotencyScope` (drop del índice anterior, ScopeId NOT NULL con default Guid.Empty, RequestBodyHash ajustado a 64) + `full-schema-idempotent.sql` regenerado.
- 6 pruebas nuevas: replay mismo agente, 409 mismo agente/cuerpo distinto, independencia entre agentes, independencia entre usuarios (semántica del índice, suite SQL Server gated), concurrencia, simultáneas con distintos cuerpos y distintos agentes.

### 3. Consistencia transaccional de la idempotencia
- **Marcador persistente en-flight**: el middleware confirma en base de datos un registro con `StatusCode = 0` **ANTES** de ejecutar el lote. Ya no depende de locks en memoria: sobrevive a interrupciones del servidor y reciclados de IIS; solicitudes concurrentes multi-instancia reciben 409 "en procesamiento" mientras el marcador está fresco.
- Un marcador obsoleto (in-flight > 5 min, p. ej. tras un crash) permite el **reprocesamiento seguro**: la dedup por oferta hace converger el lote (las ofertas ya guardadas resultan Duplicate/Updated, nunca duplicadas).
- Fallo del lote, respuesta no-2xx o excepción no manejada → el marcador **se elimina** para permitir reintentos con la misma clave+cuerpo (verificado en vivo: 400 → reintento 400 sin 409 → lote válido posterior con la misma clave procesa normalmente).
- Locks: el `ConcurrentDictionary` con conteo de referencias (con ventana de carrera entre el decremento y el TryRemove) fue reemplazado por **striped locks** de tamaño fijo (256 semáforos que nunca se eliminan): sin carreras de adquisición/remoción.

### 4. Atomicidad por oferta
- La ruta de oferta existente hacía **dos** `SaveChangesAsync` (actualización + fuente): si el segundo fallaba, la oferta quedaba actualizada sin su fuente mientras la respuesta la marcaba como rechazada. Ahora oferta + tecnologías + fuente se confirman con **un único SaveChanges** (transacción implícita de EF Core; funciona igual en InMemory y SQL Server).
- Verificado además que la re-ingesta **no modifica** estados de postulaciones, notas, favoritos ni prioridades del usuario: solo refresca metadatos de descubrimiento y completa campos vacíos cuando la oferta no fue editada manualmente.

### 5. Entregables
- Migraciones y scripts SQL actualizados; OpenAPI re-exportado; CHANGELOG/PROJECT-STATUS/SECURITY-AUDIT/TEST-REPORT/DEPLOYMENT actualizados; `JobTrackerAI-v1.2.zip` con una única copia del proyecto.

## v1.1.0 (2026-12-08) — Revisión técnica integral

Todas las correcciones se hicieron sobre el código existente (sin reiniciar el proyecto) y están verificadas: backend **48 pruebas en verde** (18 unitarias + 30 de integración), frontend **15 pruebas Vitest en verde**, lint y builds sin errores, smoke tests E2E reales con cURL y PowerShell.

### 1. Renovación de JWT (frontend)
- `services/api.ts`: `doFetch` ahora lee el accessToken **actual** en cada ejecución (antes capturaba el token vencido y reintentaba con él tras renovar).
- Un solo intento de renovación por solicitud (sin reintentos infinitos) y renovación **single-flight** compartida por todas las solicitudes concurrentes.
- Refresh inválido/vencido → cierre de sesión y error 401, sin bucles.
- 7 pruebas nuevas (`src/tests/api.test.ts`): token vencido, renovación exitosa, reintento con token nuevo, concurrencia (una sola renovación), refresh inválido, cierre de sesión, ausencia de reintentos infinitos.

### 2. Estrategia de tokens (más segura, sin romper navegadores)
- Access token **solo en memoria** (Zustand sin persistencia) + refresh silencioso al arrancar (`main.tsx`).
- Refresh token: **cookie HttpOnly** `jtrt` (SameSite=None; Secure; Path=/api/v1/auth) **con respaldo en localStorage**: como frontend (Cloudflare Pages) y backend (MonsterASP.NET) están en dominios distintos, la cookie es de terceros; cuando el navegador la bloquea (Safari/iOS, fase de eliminación de 3PC) se usa el respaldo; cuando funciona, el backend no devuelve el token al JavaScript y el respaldo se limpia.
- CSRF: `X-Requested-With` obligatorio en `refresh`/`logout` + validación de `Origin` contra la lista CORS + cookie acotada a `/api/v1/auth`.
- CORS con `AllowCredentials`. Decisiones documentadas en `docs/SECURITY.md`.

### 3. Autenticación por API Keys y políticas de autorización
- Políticas explícitas: `UserOnly` (política de reserva para toda la API), `AgentBatch`, `AgentDuplicate`, `AgentExecution`, `OfferSubmit` y `DuplicateCheck`; handlers que verifican esquema y **permisos individuales** de cada API Key.
- `POST /api/v1/job-offers` y `POST /api/v1/job-offers/check-duplicate` ahora aceptan **JWT o API Key** (antes solo JWT → los agentes recibían 401/403).
- Nuevos endpoints para agentes: `POST /api/v1/search-executions` y `PATCH /api/v1/search-executions/{id}` (permiso `ManageExecutions`, solo ejecuciones propias).
- Los agentes no pueden acceder a endpoints de usuario (listado/dashboard/notas/agentes/eliminación). 15 pruebas nuevas de autorización.

### 4. Idempotencia
- Middleware reubicado **después** de autenticación y autorización.
- Registros asociados a **usuario + agente + endpoint + clave + hash SHA-256 del cuerpo**.
- Misma clave con contenido distinto → **409 Conflict**.
- Lock en memoria por clave (solicitudes concurrentes serializadas) + índice único en base como red de seguridad multi-instancia (el perdedor reproduce la respuesta del ganador; no se traga la excepción a ciegas).
- Migración `002_AddIdempotencyHashAndSourceNormalization` + scripts SQL idempotentes regenerados.
- 4 pruebas nuevas (reintento, 409, concurrencia de 3 solicitudes, lote sin clave).

### 5. Validación de URLs
- Corregido el operador AND incorrecto en `ValidateSubmission` (una `applicationUrl` inválida junto a una `originalUrl` válida pasaba el filtro; además se desreferenciaba una URI posiblemente nula).
- Helper `IsValidHttpUrl`: solo http/https absolutos ≤ 2000 caracteres → rechaza `javascript:`, `data:`, `file:`, `vbscript:` y URLs relativas.
- Validación aplicada a **todos** los ingresos: batch de agentes, oferta individual, carga manual, edición (`PUT`) y `check-duplicate`. Rangos nuevos: salario máximo ≥ mínimo, fecha de verificación, longitudes de título/empresa/portal/externalId, tecnologías ≤ 50.
- 12 casos de prueba (esquemas peligrosos, rangos, edición manual, batch).

### 6. Historial de ejecuciones
- El estado informado por el agente **se preserva verbatim**: una búsqueda `Failed` con cero ofertas queda `failed` y no se cuenta como exitosa (`LastSuccessfulExecutionAt` solo se actualiza con `Completed`/`PartiallyCompleted` del agente).
- Separación explícita entre estado de búsqueda (informado), estado de recepción (contadores de la respuesta) y diagnóstico (errores de recepción agregados al log de la ejecución).
- Pruebas: Failed con 0 ofertas, parcial con ítems rechazados, registro/actualización por endpoint.

### 7. Persistencia masiva y concurrencia
- Oferta rechazada no bloquea el resto del lote y **no deja entidades inválidas en el ChangeTracker** (clear + re-attach de entidades compartidas).
- Mensajes al cliente genéricos; detalles técnicos (`InnerException`, stack) **solo en logs del servidor**.
- Deduplicación extendida a las **fuentes** (`JobOfferSources.SourceUrlNormalized` nuevo campo + migración): coincide URLs originales normalizadas, URLs de postulación e identificadores externos registrados por cualquier fuente previa.
- Dedup **intra-lote**: ofertas repetidas dentro de la misma solicitud se marcan `Duplicate` sin doble inserción.
- Suite de pruebas contra **SQL Server real** gated por variable de entorno (`JobTracker_Test__SqlServer`): se omiten documentadamente si no hay servidor y FALLAN si la conexión definida no responde (nunca se simula éxito).

### 8. Configuración de pruebas
- `@playwright/test` agregado; comandos `test`, `test:watch`, `test:e2e`, `test:e2e:install`, `lint`, `typecheck`, `build`.
- ESLint plano (`eslint.config.js`) estricto y **bloqueante**; `npm run lint || true` eliminado del CI.
- `npm ci` verificado con el `package-lock.json` actualizado.
- `scripts/smoke-test.sh` (bash) y `scripts/smoke-test.ps1` (PowerShell, Windows) incluidos en el proyecto, con `Idempotency-Key` única por corrida.

### 9. Seguridad
- Swagger por endpoint: esquemas reales (Bearer, ApiKey o ambos como alternativas) vía `[EndpointAuth]` + filtro de operaciones; ya no se declara que todos requieren ambos.
- `Jwt:SigningKey`: validación al arranque (no vacía; ≥ 32 caracteres en producción).
- Dependencias transitivas vulnerables parcheadas (`System.Security.Cryptography.Pkcs` y `System.Security.Cryptography.Xml` → 9.0.23; NU1902/NU1903 resueltas).
- Bug de autorización descubierto y corregido: el `AuthenticationType` de la identidad JWT no es "Bearer" (`TokenValidationParameters.AuthenticationType` default), lo que rompía las políticas por esquema; se fijó explícito y los handlers usan criterios por claims.
- `GET /api/v1/agents`: `GroupBy` no traducible corregido (500 en listado con datos).
- Auditoría completa: `docs/SECURITY-AUDIT.md`.

### 10. Proyecto unificado
- El ZIP v1.0 contenía dos copias (raíz + `JobTrackerAI/`) con diferencias en `vite.config.ts`: eliminadas. `JobTrackerAI-v1.1.zip` contiene una única estructura (backend/frontend/database/docs/scripts/.github + README + PROJECT-STATUS + CHANGELOG + .gitignore), sin node_modules, bin, obj, dist ni tsbuildinfo.

### 11. Documentación de despliegue
- Condiciones de hosting verificadas por búsqueda web (dic. 2026): MonsterASP.NET (1 sitio, 5 GB, 256 MB RAM, 1 GB MSSQL) y Cloudflare Pages (500 builds/mes, 20.000 archivos, 25 MiB).
- `TrustServerCertificate=True` ya no se recomienda por defecto (solo si el proveedor lo exige, con justificación).
- Bajar de .NET 10 documentado correctamente: EF Core exige versiones alineadas (no es solo cambiar el TargetFramework).

## v1.0.0 (2026-12-08) — Versión inicial
- Backend .NET 10 (Clean Architecture, CQRS con mediator propio, EF Core 10 + SQL Server, Identity + JWT, API Keys, Swagger, rate limiting, health checks).
- Frontend React + TypeScript + Vite + Tailwind + PWA.
- Documentación completa y CI.
