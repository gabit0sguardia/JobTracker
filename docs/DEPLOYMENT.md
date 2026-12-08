# DEPLOYMENT — Guía de despliegue gratuito

Objetivo: infraestructura 100 % gratuita, sin Docker, sin PostgreSQL, sin servidores personales encendidos.

| Componente | Servicio | Plan gratuito verificado (dic. 2026) |
| --- | --- | --- |
| Backend ASP.NET Core | [MonsterASP.NET](https://www.monsterasp.net/) | 1 sitio, 5 GB, 256 MB RAM, HTTPS sin costo |
| SQL Server | MonsterASP.NET (MSSQL incluido en el plan) | 1 GB de base de datos |
| Frontend React | [Cloudflare Pages](https://pages.cloudflare.com/) | Ancho de banda ilimitado, 500 builds/mes, 20.000 archivos, 25 MiB por archivo |
| CI | GitHub Actions | Ilimitado en repositorios públicos |

Fuentes consultadas: monsterasp.net (planes vigentes) y developers.cloudflare.com/pages/platform/limits. Los planes cambian: verificá los sitios oficiales antes de desplegar.

---

## Parte A — Backend y SQL Server en MonsterASP.NET

1. **Cuenta**: creá una cuenta en monsterasp.net y un sitio de tipo **ASP.NET Core**.
2. **Runtime**: verificá las versiones de .NET que ofrece el plan (el backend targetea **.NET 10 LTS**). Si el hosting aún no ofrece .NET 10, bajar de versión NO es solo cambiar `<TargetFramework>`: hay que alinear TODAS las dependencias, porque Entity Framework Core exige compatibilidad 1:1 con el runtime:
   - .NET 8: EF Core 10 NO es compatible; hay que usar `Microsoft.EntityFrameworkCore.*` 8.x, `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 8.x, `Microsoft.AspNetCore.Authentication.JwtBearer` 8.x, `Microsoft.EntityFrameworkCore.InMemory` 8.x y `Swashbuckle.AspNetCore` compatible con .NET 8. FluentValidation, BCrypt.Net-Next, ClosedXML y CsvHelper son agnósticos del runtime.
   - En la práctica recomendamos esperar el soporte de .NET 10 del hosting antes de degradar.
3. **Base de datos**: desde el panel, creá una base **SQL Server** y anotá host, base, usuario y contraseña.
4. **Cadena de conexión**: en la configuración del sitio (o variables de entorno del panel) definí:
   ```
   ConnectionStrings__DefaultConnection=Server=…;Database=…;User Id=…;Password=…;TrustServerCertificate=True;Encrypt=True
   ```
   Nunca la escribas en el código fuente ni en `appsettings.json` versionado.
5. **Secretos**: definí además
   ```
   Jwt__SigningKey=<cadena aleatoria de 64+ caracteres>
   Jwt__Issuer=JobTrackerAI
   Jwt__Audience=JobTrackerAI
   Cors__AllowedOrigins__0=https://TU-FRONTEND.pages.dev
   Admin__Email=<tu correo>
   Admin__InitialPassword=<contraseña inicial fuerte>
   Database__AutoMigrate=true
   ```
   - `Jwt__SigningKey`: generá una con `openssl rand -base64 64` o similar. **No uses la de ejemplo.**
   - `Admin__InitialPassword`: la cuenta de administrador se crea en el primer arranque (seed); cambiá la contraseña desde el frontend en el primer inicio de sesión. No hay contraseñas por defecto en el código.
6. **Migraciones**: con `Database__AutoMigrate=true` el backend aplica las migraciones EF Core al arrancar. Alternativa manual: generar y ejecutar el script idempotente:
   ```bash
   cd backend
   dotnet ef migrations script --idempotent \
     --project src/JobTracker.Infrastructure --startup-project src/JobTracker.Infrastructure \
     -o database/migrations/deploy.sql
   # ejecutá deploy.sql contra la base con SSMS / Azure Data Studio
   ```
7. **Compilación y publicación**:
   ```bash
   dotnet publish src/JobTracker.Api -c Release -o ./publish
   ```
   Subí el contenido de `publish/` al hosting (FTP / panel / Web Deploy si el plan lo permite). También podés conectar el repositorio de GitHub si el proveedor lo permite.
8. **HTTPS**: el plan de MonsterASP.NET lo provee automáticamente (`https://…runasp.net`).
9. **CORS**: asegurá que `Cors__AllowedOrigins__0` apunte al dominio exacto de Cloudflare Pages (y a `http://localhost:5173` solo durante desarrollo).
10. **Swagger**: verificá `https://TU-BACKEND/swagger` (si querés ocultarlo en producción, envolvé `UseSwagger` en `if (app.Environment.IsDevelopment())`).
11. **Salud**: `GET https://TU-BACKEND/health` debe responder `{"status":"Healthy",…}`.
12. **Administrador**: iniciá sesión en el frontend con `Admin__Email`/`Admin__InitialPassword` y cambiá la contraseña (Configuración → Cambiar contraseña).
13. **Diagnóstico**: activá logs detallados temporalmente (`Logging:LogLevel:Default=Debug`), revisá el visor del panel; errores comunes en `docs/TROUBLESHOOTING.md`.

## Parte B — Frontend en Cloudflare Pages

1. Subí el monorepo a un repositorio de **GitHub**.
2. En Cloudflare Pages → **Create a project** → **Connect to Git** y seleccioná el repositorio.
3. Configuración de build:
   - **Framework preset**: None (Vite)
   - **Root directory**: `frontend`
   - **Build command**: `npm ci && npm run build`
   - **Output directory**: `dist`
4. **Variables de entorno** (Production + Preview):
   ```
   VITE_API_BASE_URL=https://TU-BACKEND.runasp.net
   ```
   No hay secretos en variables `VITE_*` por diseño: el frontend solo contiene la URL pública de la API.
5. **Enrutamiento SPA**: creá el archivo `frontend/public/_redirects` con el contenido:
   ```
   /*  /index.html  200
   ```
   (ya incluido en el repositorio si tu versión lo agrega; verificá su presencia tras el primer build).
6. **Publicación**: Cloudflare entrega HTTPS y un subdominio gratuito `*.pages.dev`. Cada push a `main` redespliega.
7. **Verificación de comunicación**: en el frontend, iniciá sesión y comprobá que el dashboard carga datos reales (sin errores CORS en la consola del navegador).
8. **Instalación PWA**: en Chrome/Android abrí el sitio → menú → *Instalar aplicación*. El manifest y el service worker están en `frontend/public/`.

### Alternativas gratuitas al Cloudflare Pages

- **Vercel**: compatible con Vite (root `frontend`, output `dist`, variable `VITE_API_BASE_URL`).
- **Netlify**: idéntico + `_redirects` → `/* /index.html 200`.
- **GitHub Pages**: requiere base URL del bundle (`base: '/nombre-repo/'` en `vite.config.ts`) y un enfoque adicional para el enrutamiento SPA (404.html); documentado como opción avanzada.

## Variables de configuración (resumen)

**Backend** (variables de entorno del hosting; nunca en el código):
```
ConnectionStrings__DefaultConnection
Jwt__SigningKey
Jwt__Issuer
Jwt__Audience
Cors__AllowedOrigins__0
Admin__Email
Admin__InitialPassword
Database__Provider=SqlServer
Database__AutoMigrate=true
```

**Frontend**:
```
VITE_API_BASE_URL
```

Ninguno de los archivos de ejemplo del repositorio contiene valores reales.

## Respaldo y restauración de la base de datos

- **Respaldo**: desde el panel de MonsterASP.NET exportá un BACPAC/back-up de la base periódicamente; alternativa con script: `dotnet ef database update` no respalda datos — para copiar datos usá `bcp`/SSMS `Export data-tier application` o consultas `SELECT … BCP OUT`.
- **Restauración**: importar el BACPAC en una base nueva y actualizar `ConnectionStrings__DefaultConnection`.
- Las migraciones son aditivas; para revertir un cambio puntual usá `dotnet ef migrations remove` **antes** de publicar (nunca migraciones destructivas automáticas en producción).

## Limitaciones conocidas de los planes gratuitos

- **MonsterASP.NET** (verificado dic. 2026): 1 sitio, 5 GB de almacenamiento, **256 MB de RAM**, **1 GB de base MSSQL**; sin garantía de uptime y con posible inactividad/sleep (primer request lento). El backend está optimizado para este escenario (`AsNoTracking`, DTOs, paginación server-side, rate limiting, lotes limitados a 200 ofertas, sin procesos residentes ni jobs en segundo plano).
- **Cloudflare Pages** (verificado dic. 2026): 500 builds/mes, hasta 20.000 archivos por sitio y 25 MiB por archivo; ancho de banda ilimitado según la documentación oficial.
- **GitHub Actions**: minutos ilimitados en repos públicos; 2000 min/mes en privados.
- La idempotencia usa un lock en memoria por clave: válido para el despliegue de instancia única del plan gratuito; el índice único de base de datos actúa como red de seguridad si alguna vez hay más de una instancia (el perdedor recarga y reproduce la respuesta del ganador).
