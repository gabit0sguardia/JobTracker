using System.Text.Json.Serialization;

namespace JobTracker.Api.Mcp;

/// <summary>
/// Entrada de una oferta para las herramientas MCP (agregar_oferta / agregar_ofertas_lote).
/// Espeja los campos exigidos por el usuario (título, empresa, URL original obligatoria,
/// ubicación, modalidad, tecnologías, nivel, fecha, fuente y descripción) y se mapea 1:1 al
/// JobOfferSubmissionDto del REST, de modo que la validación y dedup sean idénticas.
/// </summary>
public sealed class McpOfferInput
{
    /// <summary>Título del puesto (obligatorio).</summary>
    public string Titulo { get; set; } = string.Empty;
    /// <summary>Empresa (obligatorio).</summary>
    public string Empresa { get; set; } = string.Empty;
    /// <summary>URL original de la oferta (obligatoria, http/https; base de la dedup).</summary>
    public string Url { get; set; } = string.Empty;
    /// <summary>Ubicación (ciudad/provincia).</summary>
    public string? Ubicacion { get; set; }
    /// <summary>País.</summary>
    public string? Pais { get; set; }
    /// <summary>Modalidad: remoto, hibrido, presencial.</summary>
    public string? Modalidad { get; set; }
    /// <summary>Tecnologías del puesto.</summary>
    public List<string>? Tecnologias { get; set; }
    /// <summary>Nivel de experiencia: junior, semi_senior, senior, lead.</summary>
    public string? NivelExperiencia { get; set; }
    /// <summary>Tipo de empleo: full_time, part_time, contract, freelance, internship.</summary>
    public string? TipoEmpleo { get; set; }
    /// <summary>Fecha de publicación (ISO 8601), si se conoce.</summary>
    public DateTime? FechaPublicacion { get; set; }
    /// <summary>Fuente o portal donde se encontró (default: "mcp").</summary>
    public string? Fuente { get; set; }
    /// <summary>Descripción de la oferta.</summary>
    public string? Descripcion { get; set; }
    /// <summary>Requisitos.</summary>
    public string? Requisitos { get; set; }
    /// <summary>Salario mínimo.</summary>
    public decimal? SalarioMinimo { get; set; }
    /// <summary>Salario máximo.</summary>
    public decimal? SalarioMaximo { get; set; }
    /// <summary>Moneda del salario (ARS, USD…).</summary>
    public string? Moneda { get; set; }
    /// <summary>Período del salario (monthly, hourly…).</summary>
    public string? PeriodoSalario { get; set; }
    /// <summary>URL de postulación si difiere de la original.</summary>
    public string? UrlPostulacion { get; set; }
    /// <summary>Identificador externo en el portal.</summary>
    public string? IdExterno { get; set; }
}
