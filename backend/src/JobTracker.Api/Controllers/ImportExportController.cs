using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Application.Features.Import;
using JobTracker.Application.Features.JobOffers;
using JobTracker.Api.Services;
using JobTracker.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using CsvHelper;

namespace JobTracker.Api.Controllers;

[ApiController]
[Route("api/v1/import")]
[Authorize(Policy = Policies.UserOnly)]
[EndpointAuth("Bearer")]
public class ImportController(IMediator mediator) : ControllerBase
{
    /// <summary>Vista previa de una importación JSON (pegada o desde archivo) con detección de duplicados.</summary>
    [HttpPost("json/preview")]
    public async Task<IActionResult> JsonPreview([FromBody] JsonImportBody body, CancellationToken ct)
    {
        var (records, errors) = ImportJsonParser.Parse(body.Json ?? string.Empty);
        if (errors.Count > 0) throw new AppValidationException(new Dictionary<string, string[]> { ["json"] = errors.ToArray() });
        var preview = await mediator.Send(new PreviewJsonImportCommand(records, body.AgentId), ct);
        return Ok(preview);
    }

    /// <summary>Confirma e importa un JSON validado previamente.</summary>
    [HttpPost("json")]
    public async Task<IActionResult> JsonImport([FromBody] JsonImportBody body, CancellationToken ct)
    {
        var (records, errors) = ImportJsonParser.Parse(body.Json ?? string.Empty);
        if (errors.Count > 0) throw new AppValidationException(new Dictionary<string, string[]> { ["json"] = errors.ToArray() });
        var result = await mediator.Send(new ImportJsonCommand(records, body.AgentId,
            body.FromFile == true ? "json-file" : "json-clipboard", body.FileName), ct);
        return Ok(result);
    }

    /// <summary>Vista previa de CSV: devuelve los encabezados detectados y las primeras filas para el mapeo de columnas.</summary>
    [HttpPost("csv/preview")]
    public async Task<IActionResult> CsvPreview(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new AppValidationException(new Dictionary<string, string[]> { ["file"] = ["Debe seleccionar un archivo CSV."] });
        if (file.Length > 5 * 1024 * 1024)
            throw new AppValidationException(new Dictionary<string, string[]> { ["file"] = ["El archivo supera el límite de 5 MB."] });

        using var reader = new StreamReader(file.OpenReadStream());
        var rows = new List<Dictionary<string, string?>>();
        string?[]? headers = null;
        var count = 0;
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var cells = SplitCsvLine(line);
            if (headers is null)
            {
                headers = cells;
                continue;
            }
            if (count < 20)
            {
                var row = new Dictionary<string, string?>();
                for (var i = 0; i < headers.Length; i++)
                    row[headers[i] ?? $"col{i}"] = i < cells.Length ? cells[i] : null;
                rows.Add(row);
            }
            count++;
        }
        if (headers is null)
            throw new AppValidationException(new Dictionary<string, string[]> { ["file"] = ["El CSV está vacío o no tiene encabezados."] });
        return Ok(new CsvPreviewDto
        {
            Headers = headers.Where(h => !string.IsNullOrEmpty(h)).Select(h => h!).ToList(),
            SampleRows = rows,
            TotalRows = count
        });
    }

    /// <summary>Importa un CSV ya mapeado por el frontend a la estructura estándar de ofertas.</summary>
    [HttpPost("csv")]
    public async Task<IActionResult> CsvImport([FromBody] CsvImportBody body, CancellationToken ct)
    {
        if (body.Records.Count == 0)
            throw new AppValidationException(new Dictionary<string, string[]> { ["records"] = ["No hay registros para importar."] });
        var result = await mediator.Send(new ImportJsonCommand(body.Records, body.AgentId, "csv-file", body.FileName), ct);
        return Ok(result);
    }

    [HttpGet("history")]
    public async Task<IActionResult> History(CancellationToken ct)
        => Ok(await mediator.Send(new ListImportHistoryQuery(), ct));

    private static string[] SplitCsvLine(string line)
    {
        var result = new List<string>();
        var sb = new System.Text.StringBuilder();
        var inQuotes = false;
        foreach (var ch in line)
        {
            if (ch == '"') inQuotes = !inQuotes;
            else if (ch == ',' && !inQuotes)
            {
                result.Add(sb.ToString());
                sb.Clear();
            }
            else sb.Append(ch);
        }
        result.Add(sb.ToString());
        return result.ToArray();
    }
}

public class JsonImportBody
{
    public string? Json { get; set; }
    public Guid? AgentId { get; set; }
    public string? FileName { get; set; }
    public bool FromFile { get; set; }
}

public class CsvPreviewDto
{
    public List<string> Headers { get; set; } = [];
    public List<Dictionary<string, string?>> SampleRows { get; set; } = [];
    public int TotalRows { get; set; }
}

public class CsvImportBody
{
    public List<JobOfferSubmissionDto> Records { get; set; } = [];
    public Guid? AgentId { get; set; }
    public string? FileName { get; set; }
}

[ApiController]
[Route("api/v1/export")]
[Authorize(Policy = Policies.UserOnly)]
[EndpointAuth("Bearer")]
public class ExportController(IExportService exportService, JobTracker.Infrastructure.Persistence.JobTrackerDbContext db,
    ICurrentUserService currentUser) : ControllerBase
{
    private Guid RequireUser() => currentUser.UserId
        ?? throw new UnauthorizedAccessException("No autenticado.");

    /// <summary>Exporta ofertas (todas o filtradas) en JSON.</summary>
    [HttpGet("json")]
    public Task<IActionResult> Json([FromQuery] JobOfferFilter filter, CancellationToken ct)
        => exportService.ExportJobOffersJson(filter, RequireUser(), ct);

    [HttpGet("csv")]
    public Task<IActionResult> Csv([FromQuery] JobOfferFilter filter, CancellationToken ct)
        => exportService.ExportJobOffersCsv(filter, RequireUser(), ct);

    [HttpGet("excel")]
    public Task<IActionResult> Excel([FromQuery] JobOfferFilter filter, CancellationToken ct)
        => exportService.ExportJobOffersExcel(filter, RequireUser(), ct);

    [HttpGet("applications-csv")]
    public Task<IActionResult> ApplicationsCsv(CancellationToken ct)
        => exportService.ExportApplicationsCsv(RequireUser(), ct);

    [HttpGet("executions-csv")]
    public Task<IActionResult> ExecutionsCsv(CancellationToken ct)
        => exportService.ExportExecutionsCsv(RequireUser(), ct);
}
