# Servidor MCP de JobTracker AI

JobTracker AI expone un **servidor MCP (Model Context Protocol) remoto** en la ruta **`/mcp`** del backend, construido con el **SDK oficial de C#** (`ModelContextProtocol.AspNetCore 2.5.0`, compatible con .NET 10), transporte **HTTP Streamable** (JSON-RPC sobre POST + SSE). Esto permite que IAs remotas (Claude, ChatGPT, Gemini, Perplexity y cualquier cliente MCP compatible) **busquen ofertas laborales y las guarden directamente** en JobTracker AI.

La integración **reutiliza el pipeline exacto** del endpoint REST `POST /api/v1/job-offers/batch`: el comando `ReceiveBatchCommand` pasa por la misma validación (FluentValidation), la misma deduplicación (URL normalizada, external id, fuentes previas) y el mismo `IngestService`. Un lote enviado por MCP y el mismo lote enviado por REST se comportan de forma idéntica.

## Herramientas expuestas

| Herramienta | Tipo | Qué hace |
| --- | --- | --- |
| `verificar_conexion` | solo lectura | Verifica conectividad y autenticación; devuelve usuario, agente, versión del servidor y límites |
| `agregar_oferta` | escritura | Guarda **una** oferta: título, empresa y **URL original obligatoria**; ubicación, modalidad, tecnologías, nivel, fecha, fuente, descripción, salarios y URL de postulación opcionales |
| `agregar_ofertas_lote` | escritura | Guarda varias ofertas de una vez (máx. 50 por llamada MCP; el REST permite hasta 200) |
| `consultar_ofertas` | solo lectura | Consulta ofertas guardadas con filtros: texto, empresa, ubicación, país, tecnología, nivel, fuente, paginación |

Cada resultado de escritura informa: cuántas se **guardaron** (`guardadas`), cuáles estaban **duplicadas** (`duplicadas`/`actualizadas` — misma URL ya registrada no se crea dos veces) y cuáles **fallaron** (`rechazadas` con su motivo, p. ej. URL inválida), más un detalle por oferta.

## Autenticación y seguridad

- **Sin escritura anónima**: `/mcp` exige autenticación; un request sin credenciales recibe `401` antes de entrar al protocolo MCP (verificado por prueba).
- Se **reutiliza la autenticación existente** de la API: `X-API-Key` de agente (la vía natural para IAs) o JWT `Authorization: Bearer` de usuario (solo lectura de ofertas; el guardado exige agente porque el pipeline de lote lo requiere).
- **Permisos de escritura exigidos explícitamente** (v1.3.1): `agregar_oferta` y `agregar_ofertas_lote` requieren que la API Key del agente tenga el permiso `SubmitBatch` o `SubmitOffers` — la validación ocurre en el servidor MCP antes de despachar el comando (igual que la política `AgentBatch` del REST). Una key sin ese permiso autentica correctamente (lectura OK) pero toda escritura devuelve error controlado sin guardar nada.
- **Aislamiento por usuario**: cada agente/API Key pertenece a un usuario; `consultar_ofertas` devuelve únicamente las ofertas del dueño de la key (mismo filtro `UserId` que el REST). No existe forma de consultar ofertas de otro usuario.
- **Normalización de campos (v1.3.1)**: los valores de `nivelExperiencia` y `modalidad` aceptan español e inglés: `semi_senior`/`semi-senior` → `SemiSenior`; `remoto`/`hibrido`/`presencial` → `Remote`/`Hybrid`/`OnSite`; tipos de empleo `full_time`, `contrato`, `freelance`, etc. se mapean a los enums del dominio (antes valores no exactos quedaban en blanco). `descripcion` y `requisitos` se truncan a `Mcp:MaxDescriptionLength` (default 20 000 caracteres).
- Validación de datos idéntica a la del REST: título/empresa/URL obligatorios, URL http/https verificada (se rechazan `javascript:`, `data:` y otros esquemas), límites de longitud y de lote.
- Dedup por URL: la misma oferta enviada dos veces resulta `Updated`/`Duplicate`, nunca dos registros.
- OAuth: el estándar MCP para servidores remotos públicos es OAuth 2.1 (es lo que exigen los "Connectors"/"Apps" de ChatGPT y Claude para servidores públicos). Este servidor usa **API Key por header** (compatible con Claude Desktop/Claude API vía header y con clientes que aceptan headers custom); si en el futuro se publican "Apps" públicas en los catálogos de ChatGPT/Claude, se puede añadir OAuth encima sin romper la API Key (ambos esquemas ya conviven en el pipeline de autenticación).

## Variables de entorno (MonsterASP.NET)

```text
Mcp__EnableServer = true        # OBLIGATORIO para activar /mcp (default false: responde 404)
Mcp__MaxOffersPerBatch = 50     # opcional: límite de ofertas por llamada MCP (default 50)
Mcp__MaxDescriptionLength = 20000  # opcional: límite de caracteres de descripción (default 20000)
```

Las demás variables (JWT, conexión a SQL Server, CORS, Admin) son las ya documentadas en `docs/DEPLOYMENT.md`. **Nunca** subas claves, contraseñas ni cadenas de conexión a GitHub: configúralas como variables de entorno en el panel de MonsterASP.NET.

## URL del servidor MCP (después de publicar)

```text
https://jobtrackerai-api.runasp.net/mcp
```

**Estado real**: implementado, probado localmente (initialize/tools/call con API Key y JWT, 9 pruebas de integración en verde) y **pendiente de desplegar** en MonsterASP.NET. No puedo verificar la publicación desde este entorno: una vez que hagas el deploy con `Mcp__EnableServer=true`, verifica con `curl -i https://jobtrackerai-api.runasp.net/mcp` (sin auth debe devolver 401, nunca 404) y con la IA que uses.

## Cómo conectar cada IA (y limitaciones de sus planes)

### Claude (Anthropic) — el camino más directo

- **Claude Desktop / Claude.ai → Settings → Connectors → Add custom connector**: URL `https://jobtrackerai-api.runasp.net/mcp`. Los conectores personalizados de Claude aceptan servidores remotos con autenticación por API Key (header configurado en el conector). Claude registra el header en la configuración del connector (p. ej. `X-API-Key`).
- **Vía API (Messages API / MCP connector)**: también soporta servidores remotos; ver `platform.claude.com/docs/en/agents-and-tools/mcp-connector`.
- Planes: los conectores remotos están disponibles en Claude.ai con límites según plan; la API se factura por uso (sin servicios pagos obligatorios para probar: el tier gratuito de Claude.ai alcanza para uso personal).
- Necesitas una **API Key de agente** de JobTracker AI (creada en la UI → Agentes externos → API Keys, con permisos `SubmitBatch`/`SubmitOffers`).

### ChatGPT (OpenAI)

- **Settings → Apps & Connectors → Developer mode**: requiere servidor MCP **remoto HTTPS** y **OAuth** para conectores publicados; en modo developer se puede conectar un conector con autenticación por API Key/header para uso propio. Requisitos y flujo: `developers.openai.com/api/docs/guides/tools-connectors-mcp`.
- **Limitación real**: los "Connectors" de ChatGPT están habilitados para planes Plus/Pro/Team/Enterprise (no en el plan gratuito). El modo developer (conector privado con API Key) es la vía sin costo adicional sobre una suscripción ya existente.
- Si ChatGPT exige OAuth estricto para tu conector, ese bloque queda como evolución (el servidor ya está preparado para añadirlo sin romper la API Key).

### Gemini (Google)

- **Gemini → Settings → Connected Apps / "Apps"**: soporta servidores MCP remotos. La conexión se configura desde la UI de Gemini (Connected Apps) o desde Gemini CLI (`gemini mcp add` con headers).
- **Limitación real**: las "Connected Apps" de Gemini están en despliegue progresivo por cuenta/región (algunas cuentas las ven, otras no). Si tu cuenta no tiene la opción, **Gemini CLI** (gratuito) soporta MCP remoto con headers custom y funciona igual: `gemini mcp add jobtracker --transport http https://jobtrackerai-api.runasp.net/mcp --header "X-API-Key: TU_CLAVE"`.

### Perplexity

- **Perplexity → Settings → Connectors (Labs)**: permite añadir servidores MCP remotos personalizados. Requiere HTTPS público y autenticación del servidor (API Key en header).
- **Limitación real**: los conectores custom de Perplexity están restringidos a ciertos planes (Pro/Max) y en fase Labs; disponibilidad variable.

### Otros clientes MCP compatibles (sin limitaciones de plan)

Cualquier cliente MCP estándar puede conectarse al transporte Streamable HTTP con la API Key en el header `X-API-Key`. Ejemplos gratuitos: Claude Desktop, Gemini CLI, VS Code (Copilot MCP), Continue, o cualquier cliente MCP genérico. Los "hosts" de escritorio/CLI no filtran por plan de suscripción: la limitación de planes aplica solo a las IA web (ChatGPT/Gemini/Perplexity) que ofrecen conectores como producto.

## Prompt listo para las IAs (búsqueda y carga automática)

Una vez conectado el servidor MCP con la API Key de un agente (p. ej. agente "IA-MCP"), pega este prompt en Claude/Claude Desktop (o el cliente MCP que uses):

```text
Sos un asistente de búsqueda laboral conectado a JobTracker AI mediante MCP.

Tu tarea: buscar ofertas laborales de desarrollador/a .NET, C#, Python, Java, React y Vue
en Argentina (remoto, híbrido o presencial, priorizando Buenos Aires, Córdoba y Rosario
cuando no sea remoto) y cargarlas automáticamente en JobTracker AI.

Procedimiento:
1) Llamá primero a la herramienta "verificar_conexion" para confirmar que el servidor MCP
   de JobTracker AI responde y está autenticado. Si falla, avisame y no intentes guardar nada.
2) Buscá en la web ofertas reales y actuales de esos stacks en Argentina. Solo usá portales
   verificables con URL pública de la oferta (LinkedIn, Computrabajo, Zonajobs, Bumeran,
   Glassdoor, portales de empresas). Descartá ofertas sin URL accesible.
3) Para cada oferta encontrada, guardala con "agregar_oferta" (o de a grupos con
   "agregar_ofertas_lote", máximo 50 por llamada) completando: titulo, empresa, url (la URL
   real de la oferta, obligatoria), ubicacion, modalidad (remoto/hibrido/presencial),
   tecnologias detectadas, nivelExperiencia si se indica, fechaPublicacion si figura,
   fuente (el portal, p. ej. "linkedin"), y descripcion breve con requisitos principales.
4) No dediques más de ~5 minutos a la búsqueda ni guardes más de 30 ofertas por corrida.
5) Al terminar, ejecutá "consultar_ofertas" y dame un resumen con: cuántas ofertas se
   guardaron nuevas, cuáles ya estaban duplicadas y cuáles fueron rechazadas con su motivo.
   No repitas ofertas que ya estén guardadas (la herramienta las detecta como duplicadas).

Reglas: solo ofertas reales con URL pública verificable; nunca inventes empresas, títulos
ni URLs; si un dato no está en la publicación, dejalo vacío en vez de adivinarlo.
```

## Publicación en MonsterASP.NET (instrucciones)

1. Commit/push a GitHub (`https://github.com/gabit0sguardia/JobTracker`) — el repo público no debe contener secretos: las API Keys se generan en la propia app y las cadenas van como variables de entorno.
2. En el panel de MonsterASP.NET de `jobtrackerai-api.runasp.net`: **Configuration → Application settings**, agregar la variable de entorno `Mcp__EnableServer` = `true` (y ajustar `Mcp__MaxOffersPerBatch` si se quiere).
3. Desplegar la nueva compilación (git pull / redeploy según el flujo configurado del sitio).
4. Verificar: `curl -i https://jobtrackerai-api.runasp.net/mcp` → debe responder **401** (servidor activo, autenticación exigida). Con 404 el flag no está activo.
5. Crear un agente y su API Key en la UI (`/agentes`), conectar la IA y correr el prompt de arriba.

## Detalle técnico para desarrolladores

- SDK: `ModelContextProtocol.AspNetCore 2.5.0` (+ `ModelContextProtocol.Core`), registrado con `AddMcpServer().WithHttpTransport().WithToolsFromAssembly()` y mapeado con `app.MapMcp("/mcp").RequireAuthorization(Policies.McpServer)`.
- La política `McpServer` acepta los esquemas `Bearer` y `ApiKey` (el fallback global exige solo Bearer y rechazaría a los agentes).
- Herramientas en `src/JobTracker.Api/Mcp/JobTrackerMcpTools.cs`, entrada de oferta en `McpOfferInput.cs` (espeja `JobOfferSubmissionDto`).
- Pruebas: `tests/JobTracker.IntegrationTests/McpServerTests.cs` (9 casos: 401 anónimo, initialize, tools/list, verificar_conexion, alta+duplicado, URL inválida, lote parcial, consulta y JWT).
