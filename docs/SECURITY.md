# SECURITY — Seguridad de JobTracker AI

## Modelo de autenticación

### Usuarios (frontend) — estrategia de tokens (v1.1)

**AccessToken en memoria, refresh token en cookie HttpOnly con respaldo** (decisión documentada):

| Componente | Dónde vive | Motivo |
| --- | --- | --- |
| Access token (30 min) | **Solo memoria** (Zustand sin persist) | Ventana XSS mínima; se recupera con refresh silencioso al recargar |
| Refresh token (7 días) | **Cookie HttpOnly** `jtrt` (SameSite=None; Secure; Path=/api/v1/auth) **+ respaldo en localStorage** | Dominios distintos (Cloudflare Pages ↔ MonsterASP.NET) hacen la cookie de TERCEROS: Safari/iOS la bloquean y Chromium está en fase de eliminación; el respaldo garantiza login en todos los navegadores modernos sin degradar la seguridad cuando la cookie funciona |
| Modo seguro | Cookie presente → el backend NUNCA devuelve el refresh token al JavaScript | HttpOnly = invisible a XSS |
| Modo respaldo | Cookie ausente → el nuevo refresh token viaja en el cuerpo, rotado y revocable server-side | El frontend limpia el respaldo en cuanto el modo cookie vuelve a funcionar |

Defensas CSRF del flujo con cookie:
1. `POST /api/v1/auth/refresh` y `/logout` exigen el encabezado personalizado `X-Requested-With` (un sitio cruzado no puede agregar encabezados sin pasar por CORS).
2. Validación del encabezado `Origin` contra la lista CORS permitida **en ambos endpoints** (refresh y logout, v1.2).
3. Cookie con `Path=/api/v1/auth` (solo esos endpoints la reciben) y `SameSite=None; Secure` en producción.

### Cierre de sesión (v1.2)

- El frontend llama a `logoutApi()` **siempre**, incluso cuando el store no tiene refreshToken (modo cookie): el request incluye `credentials: include` (envía la cookie HttpOnly) y `X-Requested-With`.
- El backend revoca el token recibido **desde la cookie o el cuerpo** y borra la cookie con los **mismos atributos** con los que la creó (nombre + Path `/api/v1/auth`): sin Path idéntico el navegador no la elimina.
- `logout()` del store incrementa `sessionEpoch`; toda renovación asíncrona captura la época al iniciar y **descarta su resultado** si cambió (una renovación concurrente nunca restaura una sesión cerrada).
- Tras logout, el refreshToken persistido es null: al recargar la página el guard de arranque no dispara refresh silencioso (no hay re-autenticación automática). Riesgo residual: si el backend es inalcanzable durante el logout, la cookie sobrevive hasta su vencimiento o hasta el próximo logout; el access token en memoria ya no existe y el guard de arranque no se ejecuta (sin refreshToken local), por lo que la sesión no se restaura sola.

### Riesgo residual del refresh token en LocalStorage y alternativa (v1.2)

En modo respaldo (navegadores que bloquean cookies de terceros) el refresh token vive en localStorage: un XSS podría leerlo. Mitigaciones vigentes: access token solo en memoria, rotación con detección de reutilización (revoca la familia), CSP recomendada al publicar. **Alternativa más segura documentada** — proxy same-origin con Cloudflare Pages Functions (viable en el plan gratuito: los Workers/Pages Functions del plan Free incluyen 100.000 requests/día sin costo, developers.cloudflare.com/workers/platform/pricing):

1. Crear `functions/api/[[path]].ts` en el repositorio de Cloudflare Pages que reenvíe `/api/*` al backend de MonsterASP.NET (fetch con reescritura de Host y sin exponer el dominio backend).
2. El frontend llama a `/api/...` **same-origin**: la cookie deja de ser de terceros (`SameSite=Lax/Strict`), Safari/iOS la aceptan y el modo respaldo de localStorage deja de ser necesario.
3. Costo: 0 USD dentro de los límites del plan gratuito (100k requests/día); si el uso diario supera ese límite, no es viable sin plan de pago — mantener el modo híbrido actual como fallback.
4. Configuración adicional: `VITE_API_BASE_URL` vacío (rutas relativas) y CORS solo con el propio origen. Esta alternativa queda documentada como evolución recomendada, no implementada en v1.2 para no alterar la arquitectura desplegada.

- **ASP.NET Core Identity** con contraseñas hasheadas (PBKDF2 del framework).
- **JWT de corta duración** (30 min por defecto, configurable) firmado con HmacSha256; en producción la clave debe tener al menos 32 caracteres (256 bits) o el backend se niega a arrancar.
- **Refresh tokens**: almacenados como SHA-256 (nunca en claro), con **rotación** en cada uso y **detección de reutilización** (una clave usada dos veces revoca toda la familia de tokens).
- **Revocación y cierre de sesión**: `POST /auth/logout` revoca el refresh token activo.
- **Bloqueo temporal**: 5 intentos fallidos → bloqueo de 15 minutos (Identity Lockout).
- **Cambio de contraseña** con política (mínimo 10 caracteres, mayúscula, minúscula, número).

### Agentes externos (API Keys)
- Claves generadas con **`RandomNumberGenerator` (CSPRNG)**, formato `jtk_…` (~43 caracteres de entropía).
- Se almacenan **solo como hash** (PasswordHasher PBKDF2) junto con un **prefix de 12 caracteres** para lookup eficiente.
- La clave completa se muestra **una única vez** en su creación; `rotate` revoca la anterior y genera una nueva; `revoke` la desactiva.
- Vencimiento opcional (`ExpiresAt`) y registro de `LastUsedAt` en cada uso.
- **Permisos restringidos** por clave (`SubmitOffers`, `SubmitBatch`, `CheckDuplicates`, `ManageExecutions`), validados en los handlers.

### Aislamiento de datos
- Toda consulta filtra por `UserId` del principal; los agentes heredan el usuario dueño de su clave.
- Los agentes **no pueden**: eliminar ofertas, modificar postulaciones, consultar notas personales ni administrar usuarios/agentes (los controllers lo rechazan y los handlers lo validan).

## Registro público deshabilitado

No existe endpoint de registro. El administrador inicial se crea por **configuración segura** (`Admin__Email` + `Admin__InitialPassword` en variables de entorno del hosting); no hay contraseñas predeterminadas en el código y el seed omite la creación si no hay configuración.

## Protecciones implementadas

| Riesgo | Mitigación |
| --- | --- |
| Inyección SQL | Exclusivamente LINQ parametrizado vía EF Core; sin SQL dinámico |
| XSS | React escapa por defecto; no se renderiza HTML externo; contenido de agentes mostrado como texto |
| SSRF | El backend **no realiza solicitudes HTTP** a URLs enviadas por agentes (solo las almacena y valida sintácticamente) |
| Enumeración / fuerza bruta en login | Lockout temporal + mensajes genéricos de credenciales |
| Rate abuse | Rate limiting por IP (120 req/min general, 30/min batch, 429 en exceso) |
| Replays de lote | Idempotencia vía `Idempotency-Key` + tabla de respuestas |
| Concurrencia | `rowversion` (SQL Server) en `JobOffer` y `Application` |
| Sobreescritura por agentes | Políticas de actualización: no nulos sobre valores existentes, respeto de ediciones manuales (`isManuallyEdited`), nunca tocan notas/favoritos/estado de postulación |
| Inyección de fórmulas en CSV/Excel | Sanitización de celdas que comienzan con `= + - @` |
| Secretos filtrados | Cadena de conexión, `Jwt:SigningKey`, claves API y contraseñas solo por variables de entorno; sin secretos en `VITE_*`; exportaciones **excluyen** contraseñas, tokens y API Keys |
| Logging seguro | El manejo de excepciones devuelve ProblemDetails genéricos (500 sin stack trace); los logs no incluyen secretos |
| HTTPS | `UseHttpsRedirection` fuera de desarrollo; el hosting gratuito provee TLS |
| CORS | Lista blanca (`Cors:AllowedOrigins`); por defecto solo `http://localhost:5173` |
| Cache privada | El service worker de la PWA solo cachea assets estáticos; la API nunca se cachea |

## Auditoría

La tabla `AuditLog` registra acciones relevantes (creación de ofertas por agente, con usuario, agente, tipo de entidad, resultado y fecha). Los cambios de estado de postulaciones se registran en `ApplicationHistory` con autor (`ChangedByUserId`).

## Recomendaciones operativas

1. Rotá `Jwt:SigningKey` si sospechás fuga (invalida todos los access tokens; los refresh tokens siguen válidos porque se validan contra la base).
2. Revisá periódicamente `AuditLog` y `ImportHistory`.
3. Revocá y rotá API Keys de agentes inactivos o comprometidos.
4. Mantené el rate limiting activo en producción; ajustá los límites a tu uso real.
5. No expongas Swagger públicamente si no lo necesitás (ver `DEPLOYMENT.md`).
