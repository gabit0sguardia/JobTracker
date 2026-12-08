# Informe de pruebas — JobTracker AI v1.2

Fecha: 2026-12-08 · Entorno: sandbox Linux, .NET SDK 10.0.404, Node 24, sin Docker y sin SQL Server local.

## Resultados ejecutados en v1.2 (reales, no simulados)

### Backend — `dotnet restore` / `dotnet build` / `dotnet test`

```
dotnet build  :  Build succeeded (sin errores ni warnings NU190x)
dotnet test   :  Passed! - Failed: 0, Passed: 18 - JobTracker.UnitTests.dll (net10.0)
                 Passed! - Failed: 0, Passed: 36 - JobTracker.IntegrationTests.dll (net10.0)
```

Total backend: **54 pruebas en verde** (48 de v1.1 + 6 nuevas de alcance de idempotencia).

**Pruebas nuevas de v1.2**:

| Grupo | Pruebas | Qué verifica |
| --- | --- | --- |
| `IdempotencyScopeTests` (nuevo) | 6 | Replay mismo agente (misma clave+cuerpo); 409 mismo agente con otro cuerpo; **independencia entre agentes con la misma clave** (cada uno procesa su lote, sin replay cruzado); semántica del índice único con ScopeId (misma clave por usuario/ámbito distinto → permitida; mismo usuario+ámbito → rechazada — esta verificación del índice vive en la suite SQL Server gated porque el proveedor InMemory no aplica índices únicos, comprobado experimentalmente); 3 concurrentes mismas identidad/clave → un solo procesamiento; simultáneas con distintos cuerpos y agentes distintos → ambas procesan |
| `logout.test.ts` (frontend, nuevo) | 5 | `logoutApi()` llama al backend incluso sin refreshToken en el store (modo cookie) con `credentials: include` + `X-Requested-With`; modo respaldo envía el token en el cuerpo; fallo del backend → sesión local cerrada igualmente; logout limpia estado y sube la época (recargar la página no re-autentica); **renovación en vuelo + logout intermedio → resultado descartado** (guard de época) |

### Verificaciones en vivo adicionales (cURL contra API corriendo)

- **Logout modo cookie**: login (cookie `jtrt` establecida) → `POST /auth/logout` con cookie + JWT + `X-Requested-With` → 200 `revoked:true`, cookie **eliminada** del jar; `POST /auth/refresh` posterior → 401 (token revocado/cookie ausente).
- **Marcador in-flight y reintento**: lote con payload inválido + `Idempotency-Key` → 400; reenvío con misma clave+cuerpo → 400 de nuevo (**no 409**: el marcador fue eliminado); lote válido posterior con la misma clave → 200 `created:1`. Replay y 409 por cuerpo distinto siguen cubiertos por `IdempotencyTests` (v1.1, en verde).
- **Smoke test completo** (`scripts/smoke-test.sh`): **SMOKE OK** (12 pasos).
- `docs/openapi.json` re-exportado con la descripción actualizada de logout.

**Pruebas unitarias (18)** — lógica pura: normalizador de URLs (tracking, mayúsculas, fragmentos), detector de duplicados (confirmado/posible/ninguno), validación de submissions (título, URL relativa, compatibilidad fuera de rango, caso válido), parser JSON de importación (arreglo, envelope, JSON inválido), mediator (dispatch), generación/verificación de API Keys, hash de tokens.

**Pruebas de integración (30, sobre WebApplicationFactory + proveedor InMemory)**:

| Grupo | Pruebas | Qué verifica |
| --- | --- | --- |
| `ApiIntegrationTests` (v1.0 conservadas) | 6 | Recepción completa (login→agente→key→batch→listado), duplicados entre 2 agentes (1 oferta + 2 fuentes), clave revocada, lote parcialmente válido, idempotencia, aislamiento por usuario |
| `AuthorizationTests` (nuevo, ítem 3) | 6 | Agente con permisos envía batch/individual/check-duplicate/ejecuciones; agentes **no** acceden a endpoints de usuario ni datos privados (8 rutas × métodos); no eliminan/editan/archivan ni ven fuentes; permisos individuales (solo-CheckDuplicates no puede batch; solo-SubmitOffers no puede check-duplicate); JWT no puede usar endpoints de agente; sin autenticación → 401 |
| `IdempotencyTests` (nuevo, ítem 4) | 4 | Reintento con misma clave+cuerpo (respuesta idéntica, sin duplicados, 1 ejecución); misma clave con otro cuerpo → 409; 3 solicitudes concurrentes → misma respuesta y 1 ejecución; lote sin clave → normal |
| `ExecutionAndValidationTests` (nuevo, ítems 5-6) | 14 | Failed con 0 ofertas se conserva y no marca éxito; parcial conserva `partiallyCompleted`; registro/actualización de ejecuciones; 6 URLs peligrosas/inválidas rechazadas (`javascript:`, `data:`, `file:`, `vbscript:`, relativa, texto); bug original de `applicationUrl`; salario máximo < mínimo, título > 300, compatibilidad > 100, fecha < 1990; edición manual aplica las mismas validaciones; batch rechaza ítems con URL peligrosa sin perder los válidos |
| `SqlServerIntegrationTests` (nuevo, ítems 7/12) | 1 | Gated por `JobTracker_Test__SqlServer`: **SE OMITIÓ** en este entorno (no hay SQL Server; se informa como skip, no se simula). Si la variable está definida y el servidor no responde, la prueba FALLA |

### Frontend — `npm ci` / `npm run lint` / `npm test` / `npm run build`

```
npm ci        :  OK (instalación limpia con el package-lock.json actualizado)
npm run lint  :  OK (ESLint estricto, 0 errores, bloqueante en CI)
npm test      :  Test Files 3 passed (3) — Tests 15 passed (15)
npm run build :  tsc -b sin errores + vite build OK
```

**Pruebas Vitest (15)**:
- `api.test.ts` (7, nuevas — ítem 1): token vencido → renovación exitosa → reintento con el token **nuevo**; solicitudes concurrentes comparten UNA renovación (single-flight); refresh inválido → logout y 401 sin reintentos extra; cierre de sesión limpia estado; 401 persistente tras renovar → exactamente 2 solicitudes + 1 refresh (sin bucles); sin access token pero con sesión guardada → recupera y reintenta; login con 401 no dispara renovación.
- `format.test.ts` (6) y `LoginPage.test.tsx` (1, conservadas de v1.0).
- `format.test.ts` (7 pruebas totales con el caso ICS).

### Smoke tests (reales, contra API corriendo)

- `scripts/smoke-test.sh` (bash): **SMOKE OK** — health, version, login, agente, API Key, lote de 2 ofertas (created=2), listado, dashboard, seguimiento + cambio de estado + historial, check-duplicate (duplicado confirmado con URL con tracking), export JSON (200), Swagger UI 200, `docs/openapi.json` re-exportado (99 KB con los endpoints nuevos).
- Verificación en vivo adicional del flujo de cookies: login establece cookie `jtrt`; `refresh` **solo con cookie** → 200 y el cuerpo NO contiene el refresh token (modo seguro); `refresh` **sin `X-Requested-With`** → 401 (defensa CSRF operativa).
- `scripts/smoke-test.ps1` (PowerShell): script equivalente incluido para Windows; no se ejecutó (entorno Linux sin pwsh), documentado.

### Playwright E2E — `npm run test:e2e`

```
npx playwright install chromium: OK (125.7 MB)
npx playwright test            : 6 skipped (3 escenarios × chromium + Pixel 5)
```

Los escenarios E2E requieren el sistema **desplegado** y credenciales (`E2E_USER`/`E2E_PASSWORD`); sin ellas se omiten por diseño. El harness quedó verificado (navegadores instalados, configuración carga, skip funciona). No se afirmar que se ejecutaron contra producción.

## Lo que NO se ejecutó y por qué (sin simulaciones)

| Prueba | Estado | Motivo |
| --- | --- | --- |
| Suite SQL Server real (`SqlServerIntegrationTests`) | OMITIDA (documentada) | No hay motor SQL Server ni Docker en el sandbox. Ejecutar durante el despliegue: `$env:JobTracker_Test__SqlServer="Server=…;…"` (PowerShell) o `export JobTracker_Test__SqlServer="…"` (bash) con la base del hosting |
| Playwright E2E contra sistema desplegado | OMITIDA (documentada) | El sistema aún no está publicado en los hosts gratuitos |
| `smoke-test.ps1` | NO EJECUTADO | No hay PowerShell en el entorno Linux; el script está incluido para Windows |

## Definición de "listo para producción"

Además del verde en pruebas: migración `002_AddIdempotencyHashAndSourceNormalization` + `database/migrations/full-schema-idempotent.sql` regenerados y verificados (contienen las columnas `IdempotencyRecords.AgentId`/`RequestBodyHash` y `JobOfferSources.SourceUrlNormalized`); OpenAPI re-exportado; Postman actualizado. Falta (por diseño de este entorno): ejecutar la suite SQL Server real y los E2E al desplegar, según `docs/DEPLOYMENT.md`.
