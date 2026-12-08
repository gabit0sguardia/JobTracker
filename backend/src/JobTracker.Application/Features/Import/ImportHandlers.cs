using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Application.Features.JobOffers;
using JobTracker.Application.Interfaces;
using JobTracker.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace JobTracker.Application.Features.Import;

public record PreviewJsonImportCommand(List<JobOfferSubmissionDto> Records, Guid? AgentId) : IRequest<ImportPreviewDto>;
public record ImportJsonCommand(List<JobOfferSubmissionDto> Records, Guid? AgentId, string? Source, string? FileName) : IRequest<ImportResultDto>;

/// <summary>Preview/confirm import flow shared by the JSON and CSV endpoints.</summary>
public class ImportService(IApplicationDbContext db, ICurrentUserService currentUser, IngestService ingest)
{
    private static readonly string[] KnownSources = ["json-clipboard", "json-file", "csv-file"];

    public async Task<ImportPreviewDto> PreviewAsync(List<JobOfferSubmissionDto> records, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var preview = new ImportPreviewDto { TotalRecords = records.Count };
        foreach (var (record, index) in records.Select((r, i) => (r, i)))
        {
            var item = new ImportPreviewItemDto { Index = index, Data = record };
            var error = IngestService.ValidateSubmission(record);
            if (error is not null)
            {
                item.IsValid = false;
                item.Errors.Add(error);
                preview.InvalidRecords++;
            }
            else
            {
                item.IsValid = true;
                preview.ValidRecords++;
                var normalizedUrl = UrlNormalizer.Normalize(record.OriginalUrl);
                var confirmed = await db.JobOffers.AsNoTracking().AnyAsync(j =>
                    j.UserId == userId && (j.NormalizedUrl == normalizedUrl ||
                        (!string.IsNullOrEmpty(record.ExternalId) && j.ExternalId == record.ExternalId && j.Portal == record.Portal)), ct);
                if (confirmed)
                {
                    item.IsConfirmedDuplicate = true;
                    preview.ConfirmedDuplicates++;
                }
                else
                {
                    var possible = await db.JobOffers.AsNoTracking().AnyAsync(j =>
                        j.UserId == userId &&
                        j.NormalizedTitle == UrlNormalizer.NormalizeText(record.Title) &&
                        j.NormalizedCompany == UrlNormalizer.NormalizeText(record.Company), ct);
                    if (possible)
                    {
                        item.IsPossibleDuplicate = true;
                        preview.PossibleDuplicates++;
                    }
                }
            }
            preview.Items.Add(item);
        }
        return preview;
    }

    public async Task<ImportResultDto> ImportAsync(List<JobOfferSubmissionDto> records, Guid? agentId, string source, string? fileName, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        Guid effectiveAgentId = agentId ?? Guid.Empty;
        if (effectiveAgentId == Guid.Empty)
        {
            // Use the user's own agent reserved for manual imports, or create one on demand.
            var importAgent = await db.AiAgents.FirstOrDefaultAsync(a => a.UserId == userId && a.Provider == "Importación manual", ct);
            if (importAgent is null)
            {
                importAgent = new AiAgent
                {
                    UserId = userId,
                    Name = "Importación manual",
                    Provider = "Importación manual",
                    Description = "Agente reservado para importaciones JSON/CSV del usuario.",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                db.AiAgents.Add(importAgent);
                await db.SaveChangesAsync(ct);
            }
            effectiveAgentId = importAgent.Id;
        }
        else
        {
            var ownsAgent = await db.AiAgents.AnyAsync(a => a.Id == agentId && a.UserId == userId, ct);
            if (!ownsAgent) throw new NotFoundException("Agente", agentId!.Value);
        }

        var result = new ImportResultDto { RecordsReceived = records.Count };
        foreach (var record in records)
        {
            try
            {
                var item = await ingest.IngestOneAsync(userId, effectiveAgentId, null, record, ct);
                switch (item.Result)
                {
                    case IngestService.ResultCreated: result.RecordsCreated++; break;
                    case IngestService.ResultUpdated: result.RecordsUpdated++; break;
                    case IngestService.ResultDuplicate: result.RecordsUpdated++; result.Errors.Add($"Duplicado omitido: {record.Title}"); break;
                    case IngestService.ResultRejected:
                        result.RecordsRejected++;
                        result.Errors.Add($"Rechazado: {record.Title} — {item.Message}");
                        break;
                }
            }
            catch (DbUpdateException)
            {
                result.RecordsRejected++;
                result.Errors.Add($"Error de persistencia: {record.Title}");
            }
        }
        result.Success = result.RecordsRejected < records.Count || records.Count == 0;

        if (!KnownSources.Contains(source)) source = "manual";
        db.ImportHistories.Add(new ImportHistory
        {
            UserId = userId,
            Source = source,
            Format = source.StartsWith("csv") ? "csv" : "json",
            FileName = fileName,
            RecordsReceived = result.RecordsReceived,
            RecordsCreated = result.RecordsCreated,
            RecordsUpdated = result.RecordsUpdated,
            RecordsRejected = result.RecordsRejected,
            ImportedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return result;
    }
}

public class PreviewJsonHandler(ImportService svc) : IRequestHandler<PreviewJsonImportCommand, ImportPreviewDto>
{
    public Task<ImportPreviewDto> Handle(PreviewJsonImportCommand request, CancellationToken ct)
        => svc.PreviewAsync(request.Records, ct);
}

public class ImportJsonHandler(ImportService svc) : IRequestHandler<ImportJsonCommand, ImportResultDto>
{
    public Task<ImportResultDto> Handle(ImportJsonCommand request, CancellationToken ct)
        => svc.ImportAsync(request.Records, request.AgentId, request.Source ?? "json-clipboard", request.FileName, ct);
}

public record ListImportHistoryQuery : IRequest<List<ImportHistoryDto>>;

public class ListImportHistoryHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<ListImportHistoryQuery, List<ImportHistoryDto>>
{
    public async Task<List<ImportHistoryDto>> Handle(ListImportHistoryQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        return await db.ImportHistories.AsNoTracking()
            .Where(h => h.UserId == userId)
            .OrderByDescending(h => h.ImportedAt).Take(100)
            .Select(h => new ImportHistoryDto
            {
                Id = h.Id, Source = h.Source, Format = h.Format, FileName = h.FileName,
                RecordsReceived = h.RecordsReceived, RecordsCreated = h.RecordsCreated,
                RecordsUpdated = h.RecordsUpdated, RecordsRejected = h.RecordsRejected, ImportedAt = h.ImportedAt
            })
            .ToListAsync(ct);
    }
}

/// <summary>Shared JSON parsing for clipboard/file imports. Tolerates both raw arrays and { "offers": [...] }.</summary>
public static class ImportJsonParser
{
    public static (List<JobOfferSubmissionDto> Records, List<string> Errors) Parse(string json)
    {
        var errors = new List<string>();
        json = json.Trim();
        try
        {
            using var doc = JsonDocument.Parse(json);
            JsonElement arrayElement;
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                arrayElement = doc.RootElement;
            }
            else if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                     doc.RootElement.TryGetProperty("offers", out var offers))
            {
                arrayElement = offers;
            }
            else
            {
                return ([], ["El JSON debe ser un arreglo de ofertas o un objeto con la propiedad 'offers'."]);
            }

            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var records = JsonSerializer.Deserialize<List<JobOfferSubmissionDto>>(arrayElement.GetRawText(), options) ?? [];
            if (records.Count == 0) errors.Add("No se encontraron registros válidos en el JSON.");
            return (records, errors);
        }
        catch (JsonException ex)
        {
            errors.Add($"JSON inválido: {ex.Message}");
            return ([], errors);
        }
    }
}
