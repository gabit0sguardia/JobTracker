# Architecture — JobTracker AI

## Visión general

JobTracker AI es un sistema centralizado para recibir, almacenar, organizar y dar seguimiento a oportunidades laborales enviadas por **agentes externos** (aplicaciones, IA o scripts propios del usuario) mediante una API REST. El sistema es **genérico**: no busca ofertas por sí mismo, no depende de proveedores de IA concretos y no contiene criterios de búsqueda asociados a ninguna persona.

```
Agentes externos ──HTTPS POST (X-API-Key)──▶ Backend ASP.NET Core ──▶ EF Core ──▶ SQL Server
                                                          ▲
Frontend React (Cloudflare Pages) ──HTTPS (JWT Bearer)────┘
```

Tanto los agentes como el frontend consumen **exclusivamente la API REST**; nunca se conectan directamente a SQL Server.

## Monorepo

```
JobTrackerAI/
├── backend/
│   ├── src/
│   │   ├── JobTracker.Domain/          # Entidades y enums puros (sin dependencias de framework)
│   │   ├── JobTracker.Application/      # Casos de uso (CQRS con mediator propio), DTOs, validaciones (FluentValidation)
│   │   ├── JobTracker.Infrastructure/   # EF Core (DbContext, migraciones), Identity, JWT, hashing de API Keys, seed
│   │   └── JobTracker.Api/              # Controllers, autenticación (JWT + API Key), middleware, Swagger, health checks
│   ├── tests/
│   │   ├── JobTracker.UnitTests/        # Lógica pura: dedup, normalización de URLs, validaciones, mediator, hashing
│   │   └── JobTracker.IntegrationTests/ # Flujos end-to-end vía WebApplicationFactory (proveedor InMemory, sin Docker)
│   └── JobTracker.slnx
├── frontend/                            # React + TypeScript + Vite + Tailwind (PWA)
├── database/                            # Scripts SQL idempotentes + migración inicial
├── docs/                                # Documentación (este conjunto de archivos)
└── .github/workflows/                   # CI (build + pruebas backend y frontend)
```

## Capas (Clean Architecture)

| Capa | Responsabilidad | No contiene |
| --- | --- | --- |
| **Domain** | Entidades (`JobOffer`, `Application`, `AiAgent`, `ApiKey`, `SearchExecution`, `JobOfferSource`, etc.), enums de negocio, contratos base (`IUserOwned`, `IVersioned`) | Referencias a EF Core, controllers o librerías externas |
| **Application** | Comandos y consultas (CQRS), handlers, DTOs, FluentValidation, `IngestService` (pipeline de recepción), `ImportService`, normalizador de URLs y detector de duplicados (lógica pura y testeable) | Implementaciones técnicas (conexión a BD, hashing, JWT) |
| **Infrastructure** | `JobTrackerDbContext` (configuración de entidades, índices, restricciones), migraciones, `IdentityService` (ASP.NET Core Identity), `TokenService` (JWT + hash de refresh tokens), `ApiKeyService` (hash de claves), `DatabaseSeeder` | Lógica de negocio |
| **Api** | Controllers REST, `ApiKeyAuthenticationHandler`, middleware de idempotencia y de manejo global de excepciones (ProblemDetails), rate limiting, CORS, Swagger, health checks | Reglas de negocio |

### CQRS con mediator propio

Se implementa un `IMediator` minimalista (dispatch por reflexión sobre `IRequestHandler<TRequest, TResponse>`) en `JobTracker.Application/Common/Mediator.cs`. **Motivo:** MediatR cambió a licencia comercial a partir de su versión 13; para respetar la restricción de "sin licencias comerciales obligatorias" se reemplazó por una alternativa gratuita equivalente, sin cambiar el patrón de comandos/consultas.

## Flujo de recepción de ofertas (pipeline de ingestión)

1. **Autenticación del agente**: el handler `ApiKeyAuthenticationHandler` lee `X-API-Key`, resuelve la clave por prefix + verificación criptográfica (hash almacenado) y emite un principal con `userId`, `agentId` y permisos.
2. **Idempotencia**: el middleware `IdempotencyMiddleware` intercepta `POST /api/v1/job-offers/batch` con header `Idempotency-Key`; reintentos devuelven la respuesta almacenada (tabla `IdempotencyRecords`).
3. **Validación**: FluentValidation valida el envelope del lote; cada oferta se valida individualmente en `IngestService.ValidateSubmission` (los ítems inválidos se rechazan sin perder los válidos).
4. **Normalización**: `UrlNormalizer` limpia URLs (parámetros de tracking `utm_*`, `fbclid`, etc.), normaliza título/empresa y construye la `NormalizedUrl`.
5. **Detección de duplicados** (`DuplicateDetector`):
   - *Confirmado*: mismo `externalId` dentro del mismo portal, o misma `NormalizedUrl` (original o de postulación).
   - *Posible*: mismo título + empresa + ubicación normalizados con URL distinta. **Nunca se fusionan automáticamente** los posibles duplicados: se registra una oferta nueva y se informa la coincidencia.
6. **Creación o actualización**: si hay duplicado confirmado se actualiza `LastDiscoveredAt`, se completan campos faltantes (sin sobrescribir valores existentes con nulos ni cambios manuales del usuario) y se agrega la **fuente** (`JobOfferSource`); si no existe, se crea la oferta con su fuente y ejecución asociada.
7. **Persistencia y trazabilidad**: la `SearchExecution` registra contadores (encontradas/recibidas/nuevas/actualizadas/duplicados/rechazadas), y el `AuditLog` registra la creación.

## Concurrencia e integridad

- `RowVersion` (`rowversion` de SQL Server) en `JobOffer` y `Application` como token de concurrencia optimista.
- Índices compuestos para los filtros y la búsqueda de duplicados: `(UserId, NormalizedUrl)`, `(UserId, ExternalId, Portal)`, `(UserId, NormalizedTitle, NormalizedCompany)`, `(UserId, FirstDiscoveredAt)`, entre otros.
- Restricciones de unicidad: un seguimiento (`Application`) por usuario y oferta; nombre de agente por usuario; email de usuario; `NormalizedUrl` consultable por índice.
- `Global query filter` en `JobOffer` (`IsActive`) para soft-delete de ofertas de baja calidad.

## Decisión sobre el proveedor de base de datos para pruebas

Las pruebas de integración usan el proveedor **EF Core InMemory** (a través de `Database:Provider=InMemory`), lo que permite correrlas sin Docker ni un SQL Server local. SQL Server **es el único motor de producción**; los comportamientos exclusivos de SQL Server (rowversion real, `COLLATE`, etc.) se verifican al desplegar (ver `docs/DEPLOYMENT.md`).

## Frontend

- React 18 + TypeScript + Vite, Tailwind CSS con tema claro/oscuro (variables CSS), Lucide Icons.
- Estado: **TanStack Query** (servidor), **Zustand** (sesión y preferencias), React Router (SPA con lazy loading por página).
- PWA: `manifest.webmanifest` + service worker que **solo cachea el shell** estático; nunca cachea llamadas a la API ni datos privados. Instalable desde Chrome/Android.
- Formularios con validación **Zod** en el cliente; enums mostrados traducidos al español (`src/utils/enums.ts`).
