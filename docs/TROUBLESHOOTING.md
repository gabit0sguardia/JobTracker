# TROUBLESHOOTING — Problemas frecuentes y soluciones

## Backend

### La API no arranca: `Jwt:SigningKey no está configurado`
La clave de firma JWT es obligatoria. Definí la variable de entorno `Jwt__SigningKey` (64+ caracteres aleatorios) en el hosting.

### `ConnectionStrings:DefaultConnection no está configurada`
Sin proveedor InMemory explícito, el backend requiere la cadena de conexión de SQL Server. Definila como variable de entorno del hosting:
`ConnectionStrings__DefaultConnection=Server=…;Database=…;User Id=…;Password=…;TrustServerCertificate=True;Encrypt=True`

### Error al aplicar migraciones en producción
- Verificá que `Database__AutoMigrate=true` y que el usuario de la base tenga permisos de DDL.
- Alternativa: ejecutar el script idempotente `database/migrations/001-initial-create-idempotent.sql` manualmente (SSMS/Azure Data Studio).
- Si el runtime del hosting difiere del SDK usado para compilar, publicá con `dotnet publish -c Release` para la versión correcta (`-f net8.0` si el hosting aún no ofrece .NET 10, ajustando también los csproj).

### El administrador no se crea
El seed requiere las variables `Admin__Email` y `Admin__InitialPassword` **del entorno del servidor** (no de `appsettings.json`). Revisá los logs: "Seed: administrador creado" o "Seed: sin Admin__Email…". La contraseña debe cumplir la política (10+ caracteres, mayúscula, minúscula, número).

### 401 "API Key inválida, vencida o revocada" cuando el agente sí envía su clave
- Verificá que el header sea `X-API-Key` (no `X-Api-Key` está bien, pero sin espacios).
- Confirmá que la clave no fue revocada y que el agente está **activo**.
- Si regeneraste la clave (rotate), usá la nueva; la anterior queda revocada.
- El lookup usa el prefix (primeros 12 caracteres): no recortes ni alteres la clave.

### 429 Too Many Requests
Rate limiting activo: 120 req/min general y 30 req/min para `/batch`. Ajustá `RateLimiting:PermitLimit` / `BatchPermitLimit` en la configuración si tu volumen lo requiere.

### Errores de CORS desde el frontend
El origen del frontend debe estar exactamente en `Cors__AllowedOrigins__0` (incluyendo `https://` y sin barra final). Para desarrollo local, `http://localhost:5173` ya está permitido.

### Concurrencia / DbUpdateException en producción
`JobOffer` y `Application` usan `rowversion`. Si dos escrituras chocan, reintentá la operación; los lotes ya reintentan por ítem y reportan `Rejected` con el motivo.

## Frontend

### Pantalla blanca tras el deploy
- Verificá que `VITE_API_BASE_URL` apunte al backend público **con https** y sin barra final.
- Revisá la consola del navegador: un 404 en `/assets/…` indica que el "Root directory" o el "Output directory" de Cloudflare Pages están mal (deben ser `frontend` y `dist`).
- Confirmá que exista `frontend/public/_redirects` (`/*  /index.html  200`) para el enrutamiento SPA.

### No puedo iniciar sesión / errores de red
1. Abrí `https://TU-BACKEND/health` — debe responder Healthy.
2. Probá el login con cURL contra el backend directamente.
3. Si el navegador muestra error CORS, revisá el punto anterior (configuración del backend).
4. Si la respuesta es 401 con "Cuenta bloqueada temporalmente", esperá 15 minutos (5 intentos fallidos).

### La sesión se cierra sola
Los access tokens duran 30 minutos; el frontend renueva automáticamente con el refresh token. Si el backend se reinició con otra `Jwt:SigningKey`, todos los tokens quedan inválidos: volvé a iniciar sesión.

### La PWA no se instala
- Chrome exige HTTPS (Cloudflare Pages lo provee) y que `manifest.webmanifest` + service worker respondan correctamente.
- Verificá `/manifest.webmanifest` y `/sw.js` en el sitio desplegado.
- El SW solo se registra en build de producción (`npm run build`), no con `npm run dev`.

## Base de datos

### "Role ADMIN does not exist" / seed falla
Resuelto en el código actual (el seed crea el rol antes de asignarlo). Si lo ves en una versión anterior, actualizá al código de este repositorio.

### Reset de datos de prueba
La base InMemory de pruebas no persiste nada. En producción, eliminá registros con cuidado: las ofertas tienen `IsActive` (soft-delete), las postulaciones admiten eliminación controlada, y el archivado es reversible.

## Desarrollo local

### Correr sin SQL Server instalado
```bash
cd backend/src/JobTracker.Api
export Database__Provider=InMemory        # solo para pruebas locales
export Database__Name=dev-local
export Jwt__SigningKey=una-clave-larga-de-prueba-0123456789abcdef-0123456789abcdef
export Admin__Email=admin@local.test
export Admin__InitialPassword=Cambiar-Esto-2026!
dotnet run
```
**Nunca** uses `Database:Provider=InMemory` en producción: los datos no se persisten.

### Las pruebas de integración fallan en paralelo
El proyecto define `xunit.runner.json` con `parallelizeTestCollections=false`; cada factory usa su propia base InMemory (`Database:Name` aleatorio). No quites esa configuración.

## Datos y duplicados

### Llegaron ofertas duplicadas
Revisá `GET /api/v1/job-offers/{id}/sources`: si aparecen varias fuentes, el sistema detectó el duplicado y consolidó las fuentes (comportamiento esperado). Si existen dos ofertas con la misma empresa+puesto pero URLs distintas, son "posibles duplicados" y **no** se fusionan automáticamente por diseño; podés archivar una de ellas manualmente.

### El agente reporta `Rejected` por todos los ítems
Leé `message` en `items`: suele ser URL no absoluta, campos obligatorios vacíos o enums con valores no aceptados. Validá contra `docs/batch-payload.schema.json` antes de enviar.
