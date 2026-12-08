# Backend — JobTracker AI

API REST en C# / .NET 10 (LTS), ASP.NET Core con Clean Architecture (Domain / Application / Infrastructure / API), CQRS con un mediator propio (sin dependencias comerciales), EF Core 10 + SQL Server, ASP.NET Core Identity + JWT, autenticación por API Key para agentes externos, Swagger/OpenAPI, ProblemDetails, manejo global de excepciones, rate limiting, health checks, xUnit (18 pruebas unitarias + 6 de integración).

## Estructura

```
src/
├── JobTracker.Domain/           # Entidades + enums (sin dependencias técnicas)
├── JobTracker.Application/      # CQRS, DTOs, FluentValidation, dedup, ingestión, importación
├── JobTracker.Infrastructure/   # EF Core, migraciones, Identity, JWT, hashing de claves, seed
└── JobTracker.Api/              # Controllers, auth (JWT + X-API-Key), middleware, Swagger, health
tests/
├── JobTracker.UnitTests/        # URL normalizer, dedup, validaciones, mediator, hashing
└── JobTracker.IntegrationTests/ # Flujos E2E sobre WebApplicationFactory (InMemory)
```

## Desarrollo local

```bash
# Con SQL Server (local o remoto): configurar y correr
export ConnectionStrings__DefaultConnection="Server=localhost;Database=JobTracker;Trusted_Connection=True;TrustServerCertificate=True"
export Jwt__SigningKey="clave-larga-aleatoria-0123456789abcdef-0123456789abcdef"
export Database__AutoMigrate=true
dotnet run --project src/JobTracker.Api
# Swagger: http://localhost:<puerto>/swagger  ·  Health: /health

# Sin SQL Server (solo pruebas locales, NO producción):
export Database__Provider=InMemory
export Database__Name=dev-local
export Admin__Email=admin@local.test
export Admin__InitialPassword=Cambiar-Esto-2026!
```

## Pruebas

```bash
dotnet test JobTracker.slnx
```

- 18 unitarias: normalización de URLs, reglas de duplicados, validaciones de ingestión, parser JSON de importación, mediator, generación/verificación de API Keys, hash de tokens.
- 6 de integración: recepción completa (login → agente → API Key → batch → listado), duplicados entre dos agentes (1 oferta + 2 fuentes), clave revocada rechazada, lote parcialmente válido, idempotencia de reintentos, aislamiento de datos por usuario.

## Migraciones

```bash
dotnet ef migrations add <Nombre> \
  --project src/JobTracker.Infrastructure --startup-project src/JobTracker.Infrastructure \
  --output-dir Persistence/Migrations

dotnet ef migrations script --idempotent \
  --project src/JobTracker.Infrastructure --startup-project src/JobTracker.Infrastructure
```

Los scripts SQL idempotentes generados están en `database/migrations/`. En producción, `Database__AutoMigrate=true` aplica las migraciones al arrancar.

## Configuración (variables de entorno)

| Variable | Descripción |
| --- | --- |
| `ConnectionStrings__DefaultConnection` | SQL Server de producción |
| `Jwt__SigningKey`, `Jwt__Issuer`, `Jwt__Audience` | Firma y validación de JWT |
| `Cors__AllowedOrigins__0` | Origen del frontend |
| `Admin__Email`, `Admin__InitialPassword` | Creación del administrador en el seed (sin valores por defecto en el código) |
| `Database__Provider` | `SqlServer` (por defecto) o `InMemory` (solo pruebas) |
| `Database__AutoMigrate` | `true` para aplicar migraciones al arrancar |
| `RateLimiting__PermitLimit`, `RateLimiting__BatchPermitLimit` | Límites por minuto |

Más detalles: `../docs/DEPLOYMENT.md`, `../docs/SECURITY.md`, `../docs/API.md`.
