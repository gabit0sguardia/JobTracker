# Informe de seguridad — JobTracker AI v1.2

Fecha: 2026-12-08 · Alcance: revisión externa (v1.1 → v1.2) + auditoría interna de la versión corregida. Metodología: revisión de código de los puntos de entrada, pruebas automatizadas y verificación en vivo con cURL.

## Hallazgos corregidos en v1.2 (revisión correctiva)

| # | Hallazgo | Severidad | Corrección |
| --- | --- | --- | --- |
| S15 | `handleLogout` solo llamaba al backend si había refreshToken en el store → en modo cookie la cookie HttpOnly no se revocaba ni borraba | Alta | `logoutApi()` siempre contra el backend (credentials include + X-Requested-With); backend revoca el token de la cookie o del cuerpo y borra la cookie con los mismos atributos de creación |
| S16 | `/auth/logout` sin validación de `Origin` | Media | `ValidateOrigin()` también en logout (igual que refresh) |
| S17 | Una renovación concurrente podía restaurar una sesión cerrada (resultado de la renovación aplicado tras el logout) | Media | Guard de época `sessionEpoch` en el store: la renovación captura la época y descarta su resultado si cambió; probado con renovación en vuelo + logout intermedio |
| S18 | El alcance de la clave de idempotencia ignoraba al agente (índice/consultas por UserId+Key+Path) → dos agentes podían colisionar (con NULL en el índice único, SQL Server trata NULL=igual) | Alta | `ScopeId` NO nulo (id del agente; Guid.Empty resto) dentro del índice único `(UserId, ScopeId, IdempotencyKey, RequestPath)` y de todas las consultas; migración 003 |
| S19 | Registro de idempotencia persistido DESPUÉS del lote: un crash/reciclado de IIS entre el commit de ofertas y el registro dejaba reintentos sin marcador | Alta | Marcador persistente in-flight (`StatusCode = 0`) confirmado **antes** del lote; reintento seguro (dedup converge), 409 "en procesamiento" para marcadores frescos, marcador obsoleto (>5 min) reprocesa, fallo/4xx/5xx → marcador eliminado para permitir reintento |
| S20 | Race en el `ConcurrentDictionary` de locks por clave (ventana entre decremento de refs y TryRemove podía entregar un segundo lock para la misma clave) | Media | Reemplazado por striped locks de tamaño fijo (256 semáforos que nunca se eliminan) |
| S21 | Ganador recargado tras excepción de unicidad se reponía sin verificar su hash | Media | El ganador se valida: hash distinto → 409, nunca se devuelve una respuesta ajena |
| S22 | Ruta de oferta existente con dos SaveChanges: un fallo del segundo dejaba la oferta actualizada sin su fuente marcada como rechazada | Media | Un único SaveChanges por oferta (oferta + tecnologías + fuente en una transacción implícita de EF Core) |

Riesgo residual documentado: refresh token en localStorage en modo respaldo (navegadores sin cookies de terceros) y su alternativa same-origin con Cloudflare Pages Functions (viable en plan gratuito: 100k requests/día, verificado en developers.cloudflare.com/workers/platform/pricing) — ver `docs/SECURITY.md`.

## Hallazgos corregidos en v1.1 Metodología: revisión de código completa de los puntos de entrada (controllers, middleware, handlers de autenticación), pruebas automatizadas y verificación en vivo con cURL.

## Resumen ejecutivo

Se corrigieron los hallazgos de la revisión externa (renovación JWT, almacenamiento de tokens, API Keys, idempotencia, validación de URLs, estado de ejecuciones, concurrencia de ingesta) y se auditaron los 15 ejes solicitados. Estado final: **sin hallazgos abiertos de severidad alta conocidos en el código entregado**; quedan dos limitaciones aceptadas documentadas (multinstancia y verificación futura contra SQL Server real).

## Hallazgos corregidos en v1.1

| # | Hallazgo | Severidad | Corrección |
| --- | --- | --- | --- |
| S1 | Los endpoints de agentes (`POST /job-offers`, `check-duplicate`) solo autenticaban JWT → agentes imposibilitados; y sin políticas por permiso | Alta | Políticas explícitas (`AgentBatch`, `DuplicateCheck`, `OfferSubmit`, `AgentExecution`) con verificación de permisos individuales; esquemas `Bearer,ApiKey` en los híbridos |
| S2 | Idempotencia anterior a la autenticación (recordaban principal nulo) y sin hash del contenido | Alta | Middleware después de auth/authz; clave asociada a usuario+agente+endpoint; hash SHA-256; 409 en reutilización con otro contenido; locks por clave |
| S3 | Access token y refresh token persistentes en localStorage | Media | Access token solo en memoria; refresh con cookie HttpOnly + respaldo documentado (dominios cruzados); CSRF con `X-Requested-With` + validación de `Origin` |
| S4 | Validación de `applicationUrl` con AND incorrecto + desreferencia de URI nula (posible bypass de esquemas) | Alta | `IsValidHttpUrl` allowlist http/https; aplicada a batch, individual, manual, edición y check-duplicate |
| S5 | Estado de ejecución sobreescrito por contadores (búsquedas fallidas contaban como exitosas) | Media | Estado informado por el agente preservado; `LastSuccessfulExecutionAt` solo con Completed/PartiallyCompleted del agente |
| S6 | Exposición de `InnerException` de SQL Server en respuestas del lote | Media | Mensajes genéricos al cliente; detalles solo en logs |
| S7 | Entidades fallidas quedaban en el ChangeTracker y podían persistirse en el siguiente SaveChanges | Media | Contención por oferta: ChangeTracker.Clear + re-attach de entidades compartidas; dedup intra-lote |
| S8 | Duplicados no detectados a nivel de fuentes (otra fuente con misma externalId/URL de aplicación) | Media | `JobOfferSources.SourceUrlNormalized` + consultas de dedup por fuente; migración 002 |
| S9 | Policies por esquema rompidas: el AuthenticationType de la identidad JWT no es "Bearer" (default `AuthenticationTypes.Federation`) | Alta (encontrado en auditoría) | `TokenValidationParameters.AuthenticationType` fijado explícito + handlers por claims |
| S10 | Dependencias transitivas vulnerables: `System.Security.Cryptography.Pkcs` 9.0.4 (NU1902/NU1903), `System.Security.Cryptography.Xml` 9.0.0 (NU1903) | Media | Referencias directas parcheadas a 9.0.23; build sin avisos NU190x |
| S11 | Swagger declaraba Bearer **y** ApiKey requeridos simultáneamente en todos los endpoints | Baja | `[EndpointAuth]` + filtro de operaciones: requisitos reales por endpoint (alternativas, no conjunción) |
| S12 | `Jwt:SigningKey` sin validación de longitud/entropía | Media | Fail-fast al arranque si vacía o < 32 caracteres en producción |
| S13 | `GET /agents` con `GroupBy` no traducible → 500 con datos | Media | Consulta reescrita (conteo en memoria), válida para InMemory y SQL Server |
| S14 | Los agentes podían autenticar solicitudes con JWT residual + API Key (el cliente de prueba mezclaba principales) | Baja | Verificado por políticas; pruebas de permisos autentican solo con API Key |

## Auditoría por eje (estado tras v1.1)

- **Autenticación**: Identity PBKDF2 + lockout (5 intentos/15 min); JWT HMAC-SHA256 con issuer/audience/lifetime validados y clock skew 30 s; signing key ≥ 256 bits exigida en producción.
- **Autorización**: política de reserva `UserOnly` (cualquier endpoint sin política explícita requiere JWT de usuario); endpoints de agentes declaran política y esquema; agentes sin permiso → 403 incluso con clave válida.
- **API Keys**: CSPRNG, hash PBKDF2, prefix lookup, revocación/rotación/vencimiento, permisos granulares, `LastUsedAt`.
- **Permisos**: claim `permissions` emitido por el handler de API Key y verificado por handlers de autorización (SubmitBatch/SubmitOffers/CheckDuplicates/ManageExecutions).
- **JWT**: rotación de refresh tokens con detección de reutilización (revoca la familia), revocación en logout, cookie HttpOnly.
- **Refresh tokens**: guardados como SHA-256; cookie HttpOnly/Secure/SameSite=None acotada a `/api/v1/auth`; respaldo local documentado para navegadores sin cookies de terceros.
- **Aislamiento entre usuarios**: toda consulta filtra por `UserId`; verificado por pruebas (Escenario aislamiento + agentes-no-acceden).
- **Validación de entradas**: FluentValidation en envelope + validación por ítem; allowlist http/https; límites de longitud; rangos salariales/fechas; enums allowlist.
- **XSS**: React escapa por defecto; sin `dangerouslySetInnerHTML`; contenido de agentes como texto; access token fuera de localStorage reduce el impacto de XSS.
- **CSRF**: `X-Requested-With` obligatorio + `Origin` allowlist + cookie con Path acotado; verificado en vivo (401 sin el header).
- **SSRF**: el backend nunca realiza solicitudes HTTP a URLs recibidas; solo valida sintaxis y almacena.
- **CORS**: allowlist explícita con `AllowCredentials`; sin wildcard con credenciales (configuración por defecto = solo localhost en dev).
- **Rate limiting**: 120 req/min general y 30 req/min batch por IP (429 al exceder); configurables.
- **Exposición de información sensible**: ProblemDetails genéricos en 500; sin secretos en el repo (sin contraseñas por defecto; admin solo por variables de entorno); exportaciones excluyen contraseñas/tokens/keys; logs sin secretos.
- **Exportaciones**: JSON/CSV/XLSX con sanitización contra inyección de fórmulas (`= + - @`); límite de 5000 registros.
- **Dependencias vulnerables**: `dotnet build` sin NU190x (Pkcs/Xml 9.0.23); revisión de `npm audit` ejecutada (avisos en devDependencies de build, sin impacto en runtime — documentado en TEST-REPORT).

## Limitaciones aceptadas (documentadas)

1. **Multinstancia**: el lock de idempotencia es en memoria (válido para el plan gratuito de instancia única). El índice único de base de datos garantiza que, con múltiples instancias, el perdedor recargue y reproduzca la respuesta almacenada — no se duplican ofertas, pero la respuesta del perdedor puede diferir en `executionId` hasta recargar.
2. **SQL Server real**: las pruebas gated por `JobTracker_Test__SqlServer` deben ejecutarse durante el despliegue real; en este entorno no se ejecutaron (documentado en TEST-REPORT.md, sin simulación).
3. **Modo respaldo del refresh token**: en navegadores que bloquean cookies de terceros, el refresh token vive en localStorage (superficie XSS). Mitigaciones: access token en memoria, rotación con detección de reutilización, CSP recomendada al publicar (agregar encabezados CSP en Cloudflare Pages si se desea endurecer).
