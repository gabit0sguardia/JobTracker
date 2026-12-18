# PROJECT-STATUS — JobTracker AI v1.3.1

Fecha: 2026-12-18 (revisión correctiva) · Entorno de verificación: sandbox Linux, .NET SDK 10.0.404, Node 24, sin Docker y sin SQL Server local.

## Estado

**v1.3.0** — servidor MCP remoto en `/mcp` (SDK oficial ModelContextProtocol.AspNetCore 2.5.0, transporte Streamable HTTP) con 4 herramientas para IAs, reutilizando el pipeline de ingesta del REST y la autenticación existente (API Key/JWT, sin escritura anónima). **Pendiente de desplegar** en MonsterASP.NET con `Mcp__EnableServer=true` — no verificado en producción. Detalle en [CHANGELOG.md](CHANGELOG.md), guía en [docs/MCP.md](docs/MCP.md).

**v1.2.0** — revisión correctiva puntual completada sobre v1.1 (sin reiniciar el proyecto, sin cambiar la arquitectura): cierre de sesión, alcance y consistencia transaccional de la idempotencia, y atomicidad por oferta.

## Fases del proyecto (conservadas de v1.0)

- ✅ **Fase 1 — Fundamentos**: solución .NET 10 con 4 capas (Domain/Application/Infrastructure/Api) + 2 proyectos de pruebas; modelo de datos completo (JobOffer, Application, ApplicationHistory, ApplicationNote, AiAgent, ApiKey, SearchExecution, JobOfferSource, Tag, Reminder, ImportHistory, AuditLog, RefreshToken, IdempotencyRecord, UserPreference, Technology + tablas de relación); EF Core Code First (índices compuestos, unicidades, rowversion, fechas UTC); autenticación (Identity + JWT + refresh tokens rotativos + API Keys).
- ✅ **Fase 2 — API principal**: CRUD de ofertas, recepción individual y masiva con pipeline completo (validación → normalización → dedup → crear/actualizar → fuentes → ejecución → auditoría), detección de duplicados confirmados/posibles sin fusión automática, historial de búsquedas, Swagger/OpenAPI, ProblemDetails, manejo global de excepciones, rate limiting, health checks, versionado /api/v1.
- ✅ **Fase 3 — Frontend principal**: login con Zod, layout responsive, dashboard con datos reales, ofertas con 3 vistas + filtros + paginación server-side + columnas configurables, detalle editable, carga manual.
- ✅ **Fase 4 — Seguimiento**: postulaciones con historial/notas/favoritos/prioridades, Kanban con drag & drop y rollback, calendario con recordatorios y exportación ICS, entrevistas.
- ✅ **Fase 5 — Integraciones**: agentes con métricas, API Keys, configuración copiable, importación JSON/CSV con vista previa, exportaciones JSON/CSV/XLSX protegidas, historial de importaciones.
- ✅ **Fase 6 — Calidad y despliegue**: pruebas backend/frontend, PWA instalable, CI GitHub Actions, documentación completa.

## Verificación ejecutada en v1.1 (real, no simulada)

| Verificación | Resultado |
| --- | --- |
| `dotnet restore` + `dotnet build` (backend) | Build succeeded, sin avisos NU190x (dependencias de seguridad parcheadas a 9.0.23) |
| `dotnet test` backend | **66 pruebas en verde** (18 unitarias + 48 de integración: autorización, idempotencia, ejecuciones/validación, **MCP con permisos**) |
| Verificación en vivo de políticas (cURL) | JWT en endpoints híbridos → 201; agente solo-CheckDuplicates → batch 403; agentes sin acceso a endpoints de usuario |
| Verificación en vivo de idempotencia (cURL) | Replay con misma clave+cuerpo → respuesta idéntica; misma clave con otro cuerpo → 409 |
| Verificación en vivo de cookie de refresh | Login establece cookie HttpOnly; refresh solo con cookie → 200 y SIN token en el cuerpo (modo seguro); sin `X-Requested-With` → 401 |
| Smoke test bash (`scripts/smoke-test.sh`) | **SMOKE OK** (12 pasos, flujo completo) |
| Logout en modo cookie (cURL en vivo) | logout con cookie + JWT + X-Requested-With → 200 `revoked:true`, cookie eliminada; refresh posterior → 401 |
| Idempotencia: fallo y reintento (cURL en vivo) | lote inválido con clave → 400; mismo key+cuerpo → 400 sin 409 (marcador eliminado); lote válido con la misma clave → 200 |
| `docs/openapi.json` | Re-exportado del Swagger real (99 KB, incluye endpoints de ejecuciones y esquemas por endpoint) |
| `npm ci` (frontend) | OK con el package-lock.json actualizado |
| `npm run lint` | OK (ESLint estricto, bloqueante en CI) |
| `npm test` | **20 pruebas Vitest en verde** (renovación de tokens + logout en modo cookie/respaldo + renovación concurrente tras logout) |
| `npm run build` | tsc + vite build sin errores |
| `npm run test:e2e` (Playwright) | Chromium instalado; 6 pruebas omitidas documentadamente (requieren sistema desplegado + credenciales) |
| Migraciones | `002` y `003_AddIdempotencyScope` generadas + `database/migrations/full-schema-idempotent.sql` regenerado y verificado |
| Condiciones de hosting | Verificadas por búsqueda web (dic. 2026): MonsterASP.NET (1 sitio, 5 GB, 256 MB RAM, 1 GB MSSQL) y Cloudflare Pages (500 builds/mes, 20.000 archivos, 25 MiB) |

## No verificado aquí (documentado, sin simulación)

- **SQL Server real**: suite gated por `JobTracker_Test__SqlServer` incluida; se ejecuta en el despliegue (FALLA si la conexión definida no responde). El proveedor InMemory de las pruebas de integración NO se usa como evidencia del comportamiento de SQL Server.
- **Despliegue en los hosts gratuitos**: pasos exactos en `docs/DEPLOYMENT.md` (Parte A y B).
- **`scripts/smoke-test.ps1`**: incluido para Windows; no ejecutable en este entorno Linux.
- **PWA instalada en dispositivo Android**: archivos correctos y build de producción generado; instalación pendiente tras el despliegue.

## Próximo paso exacto

1. Push a GitHub y despliegue backend/SQL Server en MonsterASP.NET (docs/DEPLOYMENT.md, Parte A) ejecutando `full-schema-idempotent.sql` (incluye migraciones 001–003) o `Database__AutoMigrate=true`.
2. Desplegar frontend en Cloudflare Pages (Parte B) con `VITE_API_BASE_URL`.
3. Ejecutar la suite SQL Server real y los E2E Playwright contra el sistema publicado (`E2E_USER`/`E2E_PASSWORD`).
4. Ejecutar `scripts/smoke-test.ps1` (Windows) o `scripts/smoke-test.sh` contra el backend publicado.
5. Confirmar PWA instalable en Android y el modo seguro de cookies (refresh sin token en el cuerpo).
