using System.ComponentModel;
using System.Security.Claims;
using System.Text.Json;
using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Domain.Enums;
using JobTracker.Application.Features.JobOffers;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;

namespace JobTracker.Api.Mcp;

/// <summary>
/// Servidor MCP (Model Context Protocol) de JobTracker AI: expone las herramientas
/// `verificar_conexion`, `agregar_oferta`, `agregar_ofertas_lote` y `consultar_ofertas`
/// para que IAs remotas (Claude, ChatGPT, Gemini, Perplexity…) busquen ofertas laborales
/// y las guarden directamente en JobTracker AI.
///
/// Reutiliza la MISMA lógica del endpoint REST POST /api/v1/job-offers/batch:
/// ReceiveBatchCommand → validación → deduplicación (URL normalizada, external id,
/// fuentes previas) → IngestService. Por eso el dedup por URL, la validación de datos,
/// el límite de lote y el procesamiento parcialmente válido son idénticos a los del REST.
///
/// Autenticación: la misma del resto de la API — X-API-Key de agente (principal esperado)
/// o JWT Bearer de usuario. Sin escritura anónima: /mcp exige [Authorize]; un request
/// sin credenciales recibe 401 antes de llegar al protocolo MCP.
/// </summary>
[McpServerToolType]
public sealed class JobTrackerMcpTools(
    IMediator mediator,
    ICurrentUserService currentUser,
    IOptions<McpOptions> options,
    IHttpContextAccessor httpContext,
    ILogger<JobTrackerMcpTools> logger)
{
    private const string PortalMcp = "mcp";

    /// <summary>Nombre del agente autenticado (claim "agentName" de la API Key), si aplica.</summary>
    private string? AgentName =>
        httpContext.HttpContext?.User.FindFirstValue("agentName");

    // ----- helpers -----

    /// <summary>
    /// FIX v1.3.1: normaliza niveles/modalidades/tipos al nombre del enum del dominio. El
    /// pipeline usa Enum.TryParse exacto, así que "semi_senior"/"semi-senior" deben
    /// convertirse en "SemiSenior" y "remoto"/"hibrido"/"presencial" en "Remote"/"Hybrid"/"OnSite"
    /// (antes quedaban como NotSpecified silenciosamente).
    /// </summary>
    private static string? NormalizeEnumName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var v = value.Trim().Replace(' ', '_').Replace('-', '_');
        return v.ToLowerInvariant() switch
        {
            "semi_senior" or "semisenior" => "SemiSenior",
            "remoto" or "remote" or "remota" => "Remote",
            "hibrido" or "hybrid" or "hibrida" or "mixto" => "Hybrid",
            "presencial" or "onsite" or "oficina" => "OnSite",
            "full_time" or "fulltime" or "tiempo_completo" => "FullTime",
            "part_time" or "parttime" or "tiempo_parcial" => "PartTime",
            "contract" or "contrato" or "contractor" => "Contractor",
            "contratado" or "permanent" or "planta_permanente" => "Permanent",
            "freelance" or "freelancer" => "Freelance",
            "internship" or "pasantia" or "pasantía" => "Internship",
            "temporary" or "temporal" => "Temporary",
            _ => v,
        };
    }

    private static JobOfferSubmissionDto ToSubmission(McpOfferInput o) => new()
    {
        Title = o.Titulo,
        Company = o.Empresa,
        Description = o.Descripcion,
        Requirements = o.Requisitos,
        Technologies = o.Tecnologias ?? [],
        Seniority = NormalizeEnumName(o.NivelExperiencia),
        Country = o.Pais,
        Location = o.Ubicacion,
        WorkMode = NormalizeEnumName(o.Modalidad),
        EmploymentType = NormalizeEnumName(o.TipoEmpleo),
        PublishedAt = o.FechaPublicacion,
        PublicationDatePrecision = o.FechaPublicacion is null ? null : "Day",
        Portal = string.IsNullOrWhiteSpace(o.Fuente) ? PortalMcp : o.Fuente.Trim(),
        OriginalUrl = o.Url, // obligatoria: validada por el mismo validador del REST
        ApplicationUrl = o.UrlPostulacion,
        SalaryMinimum = o.SalarioMinimo,
        SalaryMaximum = o.SalarioMaximo,
        SalaryCurrency = o.Moneda,
        SalaryPeriod = o.PeriodoSalario,
        ExternalId = o.IdExterno,
    };

    /// <summary>Resumen legible del resultado del lote: cuántas se guardaron, duplicadas y fallidas.</summary>
    private static string Summarize(BatchResponseDto r)
    {
        if (r.Received == 0) return "El lote llegó vacío: no se guardó ninguna oferta.";
        var parts = new List<string> { $"recibidas: {r.Received}" };
        if (r.Created > 0) parts.Add($"guardadas (nuevas): {r.Created}");
        if (r.Updated > 0) parts.Add($"actualizadas (nueva fuente en oferta existente): {r.Updated}");
        if (r.Duplicates > 0) parts.Add($"duplicadas (ya registradas): {r.Duplicates}");
        if (r.Rejected > 0) parts.Add($"rechazadas (datos inválidos, p. ej. URL): {r.Rejected}");
        return string.Join(", ", parts) + ".";
    }

    // ----- herramientas -----

    /// <summary>Verifica conectividad y autenticación contra JobTracker AI. Devuelve usuario, agente y permisos.</summary>
    [McpServerTool(Name = "verificar_conexion", Idempotent = true, ReadOnly = true)]
    [Description("Verifica la conexión y autenticación con JobTracker AI. Úsala primero: devuelve el usuario autenticado, el agente y el servidor. No modifica datos.")]
    public string VerificarConexion()
    {
        var who = currentUser.IsAgent
            ? $"agente '{AgentName ?? "(sin nombre)"}'"
            : "usuario JWT";
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException(
            "No autenticado: MCP requiere X-API-Key de agente o JWT Bearer de usuario.");
        logger.LogInformation("MCP verificar_conexion: {Who}", who);
        return JsonSerializer.Serialize(new
        {
            conectado = true,
            servidor = "JobTracker AI MCP",
            version = "1.0",
            autenticadoComo = who,
            usuarioId = userId,
            herramientas = new[]
            {
                "agregar_oferta", "agregar_ofertas_lote", "consultar_ofertas", "verificar_conexion"
            },
            limiteLote = IngestService.MaxOffersPerBatch,
        }, McpJson.Options);
    }

    /// <summary>Guarda UNA oferta laboral en JobTracker AI (deduplicada por URL).</summary>
    [McpServerTool(Name = "agregar_oferta")]
    [Description("Guarda una oferta laboral en JobTracker AI. La URL original es obligatoria y se valida; si la oferta ya existe (misma URL normalizada) se informa como duplicada y no se crea dos veces. Devuelve el resultado por oferta: guardada / duplicada / actualizada / rechazada con motivo.")]
    public async Task<string> AgregarOferta(
        [Description("Título del puesto, obligatorio.")] string titulo,
        [Description("Empresa, obligatorio.")] string empresa,
        [Description("URL original de la oferta, obligatoria (http/https).")] string url,
        [Description("Ubicación (ciudad/provincia), opcional.")] string? ubicacion = null,
        [Description("Modalidad de trabajo: remoto, hibrido o presencial (opcional).")] string? modalidad = null,
        [Description("Tecnologías del puesto (opcional).")] List<string>? tecnologias = null,
        [Description("Nivel de experiencia: junior, semi_senior, senior o lead (opcional).")] string? nivelExperiencia = null,
        [Description("Fecha de publicación si se conoce, ISO 8601 (opcional).")] DateTime? fechaPublicacion = null,
        [Description("Fuente o portal donde se encontró (opcional; default 'mcp').")] string? fuente = null,
        [Description("Descripción de la oferta (opcional).")] string? descripcion = null,
        [Description("País (opcional; default según la búsqueda).")] string? pais = null,
        [Description("Tipo de empleo: full_time, part_time, contract, etc. (opcional).")] string? tipoEmpleo = null,
        [Description("Requisitos del puesto (opcional).")] string? requisitos = null,
        [Description("Salario mínimo (opcional).")] decimal? salarioMinimo = null,
        [Description("Salario máximo (opcional).")] decimal? salarioMaximo = null,
        [Description("Moneda del salario, p. ej. ARS (opcional).")] string? moneda = null,
        [Description("Período del salario: monthly, hourly (opcional).")] string? periodoSalario = null,
        [Description("URL de postulación si difiere de la original (opcional).")] string? urlPostulacion = null,
        [Description("Identificador externo en el portal, si existe (opcional).")] string? idExterno = null,
        CancellationToken ct = default)
    {
        var input = new McpOfferInput
        {
            Titulo = titulo, Empresa = empresa, Url = url, Ubicacion = ubicacion, Modalidad = modalidad,
            Tecnologias = tecnologias, NivelExperiencia = nivelExperiencia, FechaPublicacion = fechaPublicacion,
            Fuente = fuente, Descripcion = descripcion, Pais = pais, TipoEmpleo = tipoEmpleo,
            Requisitos = requisitos, SalarioMinimo = salarioMinimo, SalarioMaximo = salarioMaximo,
            Moneda = moneda, PeriodoSalario = periodoSalario, UrlPostulacion = urlPostulacion, IdExterno = idExterno,
        };
        return await SubmitBatchAsync([input], ct);
    }

    /// <summary>Guarda un lote de ofertas (máx. 200) con resultados por oferta.</summary>
    [McpServerTool(Name = "agregar_ofertas_lote")]
    [Description("Guarda varias ofertas laborales de una sola vez en JobTracker AI (máximo 200 por lote, igual que el REST). Cada oferta debe llevar título, empresa y URL original obligatorios. El resultado detalla cuántas se guardaron, cuáles estaban duplicadas y cuáles fallaron con su motivo.")]
    public async Task<string> AgregarOfertasLote(
        [Description("Ofertas a guardar. Cada una: titulo, empresa y url obligatorios.")] List<McpOfferInput> ofertas,
        CancellationToken ct = default)
    {
        if (ofertas.Count == 0)
            return JsonSerializer.Serialize(new { exito = false, mensaje = "El lote llegó vacío: nada que guardar." }, McpJson.Options);
        return await SubmitBatchAsync(ofertas, ct);
    }

    private async Task<string> SubmitBatchAsync(List<McpOfferInput> ofertas, CancellationToken ct)
    {
        // Limitación de tamaño: además del límite de IngestService (200), un límite propio de MCP
        // configurable (default 50) acota lotes desde IAs antes de llegar al pipeline.
        if (options.Value.MaxOffersPerBatch is > 0 and var max && ofertas.Count > max)
            return JsonSerializer.Serialize(new
            {
                exito = false,
                mensaje = $"El lote supera el máximo de {max} ofertas por llamada MCP. Divídalo en lotes más chicos.",
            }, McpJson.Options);

        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");

        // FIX v1.3.1: el handler de ReceiveBatchCommand presupone que la autorización REST ya
        // validó los permisos; vía MCP no hay política AgentBatch en el request, así que se
        // exige aquí EXPLÍCITAMENTE: agente autenticado (no JWT de usuario) con permiso
        // SubmitBatch o SubmitOffers — igual que [Authorize(Policy = AgentBatch)] del REST.
        var agentId = currentUser.AgentId
            ?? throw new UnauthorizedAccessException(
                "Guardar ofertas vía MCP requiere autenticación de agente (X-API-Key); " +
                "los JWT de usuario no tienen agente asociado.");
        var permissions = currentUser.Permissions;
        if (!permissions.Contains(ApiKeyPermission.SubmitBatch.ToString()) &&
            !permissions.Contains(ApiKeyPermission.SubmitOffers.ToString()))
            throw new UnauthorizedAccessException(
                "La API Key del agente no tiene permiso de escritura: se requiere SubmitBatch o SubmitOffers " +
                "(el permiso se asigna al crear o rotar la API Key).");

        // FIX v1.3.1: aplicar límite de longitud de descripción ANTES de llegar al pipeline.
        var maxDesc = options.Value.MaxDescriptionLength;
        if (maxDesc > 0)
        {
            foreach (var o in ofertas)
            {
                if (o.Descripcion?.Length > maxDesc)
                    o.Descripcion = o.Descripcion[..maxDesc];
                if (o.Requisitos?.Length > maxDesc)
                    o.Requisitos = o.Requisitos[..maxDesc];
            }
        }

        var batch = new BatchRequestDto
        {
            ExecutionStatus = SearchExecutionStatus.Completed.ToString(),
            Offers = ofertas.Select(ToSubmission).ToList(),
        };

        // Mismo comando del REST POST /api/v1/job-offers/batch: valida, deduplica por URL
        // normalizada/external id/fuentes y procesa ítems parcialmente válidos.
        var result = await mediator.Send(new ReceiveBatchCommand(batch), ct);

        var items = result.Items ?? [];
        var detalles = items.Select(i => new
        {
            i.Index,
            resultado = i.Result, // Created | Updated | Duplicate | Rejected
            id = i.JobOfferId,
            mensaje = i.Message,
        });

        logger.LogInformation("MCP lote: usuario {UserId}, agente {AgentId}: {Summary}", userId, agentId, Summarize(result));

        return JsonSerializer.Serialize(new
        {
            exito = result.Success,
            resumen = Summarize(result),
            guardadas = result.Created,
            actualizadas = result.Updated,
            duplicadas = result.Duplicates,
            rechazadas = result.Rejected,
            recibidas = result.Received,
            errores = result.Errors?.Count > 0 ? result.Errors : null,
            detalles,
        }, McpJson.Options);
    }

    /// <summary>Consulta ofertas guardadas en JobTracker AI con filtros y paginación.</summary>
    [McpServerTool(Name = "consultar_ofertas", Idempotent = true, ReadOnly = true)]
    [Description("Consulta ofertas laborales ya guardadas en JobTracker AI con filtros (texto, empresa, ubicación, tecnología, seniority, país, portal) y paginación (default: primeras 20). Solo lectura.")]
    public async Task<string> ConsultarOfertas(
        [Description("Texto a buscar en título, empresa, descripción o ubicación.")] string? busqueda = null,
        [Description("Filtrar por empresa.")] string? empresa = null,
        [Description("Filtrar por ubicación.")] string? ubicacion = null,
        [Description("Filtrar por país.")] string? pais = null,
        [Description("Filtrar por una tecnología, p. ej. '.NET'.")] string? tecnologia = null,
        [Description("Nivel: junior, semi_senior, senior, lead.")] string? nivel = null,
        [Description("Fuente/portal, p. ej. 'mcp'.")] string? fuente = null,
        [Description("Página (default 1).")] int pagina = 1,
        [Description("Tamaño de página 1–100 (default 20).")] int tamanio = 20,
        CancellationToken ct = default)
    {
        // FIX v1.3.1: aislamiento por usuario garantizado por el MISMO handler del REST
        // (ListJobOffersHandler filtra j.UserId == userId del principal autenticado): un agente
        // con API Key de OTRO usuario jamás ve estas ofertas, y viceversa. No se acepta
        // ningún parámetro que permita consultar ofertas de otro usuario.
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");

        var filter = new JobOfferFilter
        {
            Search = busqueda,
            Company = empresa,
            Location = ubicacion,
            Country = pais,
            Technology = tecnologia,
            Portal = fuente,
            Page = pagina,
            PageSize = tamanio,
        };
        // FIX v1.3.1: mismo normalizador que la escritura ("semi_senior"/"semi-senior" → SemiSenior);
        // valores no reconocidos se ignoran (la consulta no falla por un filtro mal tipeado).
        var nivelNormalizado = NormalizeEnumName(nivel);
        if (!string.IsNullOrWhiteSpace(nivelNormalizado) &&
            Enum.TryParse<JobTracker.Domain.Enums.Seniority>(nivelNormalizado, true, out var sen))
            filter.Seniority = sen;

        var page = await mediator.Send(new ListJobOffersQuery(filter), ct);

        var items = page.Items.Select(j => new
        {
            j.Id,
            titulo = j.Title,
            empresa = j.Company,
            ubicacion = j.Location,
            pais = j.Country,
            modalidad = j.WorkMode.ToString(),
            nivel = j.Seniority.ToString(),
            tecnologias = j.Technologies,
            url = j.OriginalUrl,
            fuente = j.Portal,
            salario = j.SalaryMinimum is null && j.SalaryMaximum is null
                ? null
                : $"{j.SalaryMinimum?.ToString() ?? "?"} – {j.SalaryMaximum?.ToString() ?? "?"} {j.SalaryCurrency ?? ""}".Trim(),
            publicada = j.PublishedAt,
            archivada = j.IsArchived,
        });

        return JsonSerializer.Serialize(new
        {
            total = page.TotalCount,
            pagina = filter.Page,
            tamanioPagina = filter.PageSize,
            paginas = page.TotalPages,
            ofertas = items,
        }, McpJson.Options);
    }
}

/// <summary>Configuración del servidor MCP (sección "Mcp").</summary>
public sealed class McpOptions
{
    /// <summary>Habilita el servidor MCP (default false: /mcp responde 404 hasta habilitarlo explícitamente).</summary>
    public bool EnableServer { get; set; }
    /// <summary>Máximo de ofertas por llamada MCP (default 50, menor que el REST de 200).</summary>
    public int MaxOffersPerBatch { get; set; } = 50;
    /// <summary>Máximo de caracteres de descripción por oferta vía MCP (default 20 000, igual que el REST); 0 = sin límite propio.</summary>
    public int MaxDescriptionLength { get; set; } = 20000;
}

/// <summary>Opciones JSON compartidas por las herramientas MCP (nombres en español, fechas ISO).</summary>
public static class McpJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase, allowIntegerValues: true) },
    };
}
