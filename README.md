# JobTracker AI

Sistema centralizado de gestión y seguimiento de oportunidades laborales. Los **agentes externos** (aplicaciones, IA o servicios propios del usuario) buscan ofertas y las envían mediante una API REST; el sistema las valida, las normaliza, detecta duplicados, registra fuentes y permite administrar el seguimiento completo de postulaciones desde un frontend profesional.

**El sistema es genérico**: no busca ofertas por sí mismo, no depende de proveedores de IA específicos y no contiene criterios de búsqueda asociados a ninguna persona.

## Stack

| Capa | Tecnología |
| --- | --- |
| Backend | C# · .NET 10 LTS · ASP.NET Core Web API · EF Core 10 · SQL Server · Clean Architecture · CQRS (mediator propio, sin licencias comerciales) · FluentValidation · Identity + JWT · API Keys · Swagger · ProblemDetails · Rate limiting · Health checks · xUnit |
| Frontend | React 18 · TypeScript · Vite · Tailwind CSS · TanStack Query · Zustand · React Router · Zod · Recharts · Lucide · Vitest + RTL · Playwright · PWA |
| Base de datos | SQL Server (producción) · EF Core Code First con migraciones · índices, restricciones y rowversion |
| CI | GitHub Actions (build + pruebas backend y frontend) |
| Hosting objetivo | MonsterASP.NET (backend + SQL Server) y Cloudflare Pages (frontend) — plan gratuito, USD 0/mes, sin Docker |

## Estructura

```
JobTrackerAI/
├── backend/        # API .NET (4 capas + 2 proyectos de pruebas)
├── frontend/       # SPA React + PWA
├── database/       # Scripts SQL idempotentes y migraciones (001 + 002)
├── docs/           # Arquitectura, API, integración, despliegue, seguridad, auditoría, guía, pruebas
├── scripts/        # smoke-test.sh (bash) y smoke-test.ps1 (PowerShell)
└── .github/        # CI
```

## Estado y verificación (v1.1)

Revisión técnica integral completada: correcciones de seguridad, autorización por políticas, idempotencia con hash, validación endurecida y pruebas nuevas. Resultados verificados:

- ✅ Backend compila y pasa **48 pruebas** (18 unitarias + 30 de integración, incluidas autorización por permisos, idempotencia y validación de URLs peligrosas).
- ✅ Frontend: `npm ci` + ESLint estricto + **15 pruebas Vitest** + build sin errores.
- ✅ Smoke tests E2E reales (`scripts/smoke-test.sh`) y verificación en vivo de políticas, idempotencia (replay/409) y cookie HttpOnly de refresh.
- ✅ Migraciones 001+002 y scripts SQL idempotentes; OpenAPI re-exportado; Postman y JSON Schema actualizados.
- ⚠️ No verificado en este entorno (documentado sin simulación): SQL Server real (suite gated incluida), despliegue en hosts gratuitos, Playwright contra sistema publicado, PWA en dispositivo. Ver `PROJECT-STATUS.md` y `docs/TEST-REPORT.md`.

## Inicio rápido (desarrollo)

```bash
# Backend (sin SQL Server local, solo pruebas)
cd backend/src/JobTracker.Api
export Database__Provider=InMemory Database__Name=dev Jwt__SigningKey=clave-larga-de-prueba-0123456789abcdef-0123456789abcdef
export Admin__Email=admin@local.test Admin__InitialPassword=Cambiar-Esto-2026! ASPNETCORE_URLS=http://localhost:5085
dotnet run

# Frontend (otra terminal)
cd frontend
cp .env.example .env   # VITE_API_BASE_URL=http://localhost:5085
npm install
npm run dev
```

Para producción con SQL Server y hosting gratuito: [`docs/DEPLOYMENT.md`](docs/DEPLOYMENT.md). Para integrar un agente externo: [`docs/INTEGRATION.md`](docs/INTEGRATION.md).

## Documentación

| Documento | Contenido |
| --- | --- |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | Capas, flujo de ingestión, decisiones técnicas |
| [docs/API.md](docs/API.md) | Endpoints, códigos HTTP, ejemplos, límites |
| [docs/INTEGRATION.md](docs/INTEGRATION.md) | Contrato completo para agentes externos (JSON, headers, idempotencia, reintentos, ejemplos cURL/Python/JS/C#) |
| [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) | Despliegue gratuito paso a paso (MonsterASP.NET + Cloudflare Pages) |
| [docs/SECURITY.md](docs/SECURITY.md) | Modelo de seguridad (incluida la estrategia de tokens) |
| [docs/SECURITY-AUDIT.md](docs/SECURITY-AUDIT.md) | Informe de auditoría de seguridad v1.1 |
| [docs/TEST-REPORT.md](docs/TEST-REPORT.md) | Informe de pruebas v1.1 |
| [docs/USER-GUIDE.md](docs/USER-GUIDE.md) | Guía de usuario en español |
| [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md) | Problemas frecuentes |
| [docs/openapi.json](docs/openapi.json) | Especificación OpenAPI exportada |
| [docs/batch-payload.schema.json](docs/batch-payload.schema.json) | JSON Schema del payload de agentes |
| [CHANGELOG.md](CHANGELOG.md) | Historial de cambios v1.1 |
| [docs/jobtracker-ai.postman_collection.json](docs/jobtracker-ai.postman_collection.json) | Colección Postman (+ entorno sin credenciales) |

## Seguridad

Sin registro público; administrador inicial por configuración segura (sin contraseñas por defecto); JWT de corta duración con refresh tokens rotativos y detección de reutilización; API Keys con hash, revocación, rotación, vencimiento y permisos; aislamiento estricto por usuario; los agentes no pueden eliminar ofertas ni leer datos privados; rate limiting; idempotencia; ProblemDetails; CSV/Excel protegidos contra inyección de fórmulas. Detalles: [`docs/SECURITY.md`](docs/SECURITY.md).

## Licencias de dependencias

Todas las dependencias usadas son gratuitas y sin licencias comerciales obligatorias (MediatR fue **reemplazado** por un mediator propio precisamente por su cambio a licencia comercial; ver `docs/ARCHITECTURE.md`).
