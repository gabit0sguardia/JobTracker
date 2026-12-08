using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Application.Interfaces;
using JobTracker.Domain.Entities;
using JobTracker.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using AppEntity = JobTracker.Domain.Entities.Application;

namespace JobTracker.Application.Features.JobOffers;

// ======================= Shared ingestion service =======================

/// <summary>Implements the ingestion pipeline: validate → normalize → dedup → create/update → register source.</summary>
public class IngestService(IApplicationDbContext db, ICurrentUserService currentUser)
{
    public const string ResultCreated = "Created";
    public const string ResultUpdated = "Updated";
    public const string ResultDuplicate = "Duplicate";
    public const string ResultRejected = "Rejected";

    public static int MaxOffersPerBatch = 200;

    /// <summary>Validates one submitted offer and returns a rejection message, or null when valid.</summary>
    public static string? ValidateSubmission(JobOfferSubmissionDto dto)
    {
        if (dto is null) return "La oferta es obligatoria.";
        if (string.IsNullOrWhiteSpace(dto.Title)) return "El título es obligatorio.";
        if (dto.Title.Length > 300) return "El título supera el límite de 300 caracteres.";
        if (string.IsNullOrWhiteSpace(dto.Company)) return "La empresa es obligatoria.";
        if (dto.Company.Length > 200) return "La empresa supera el límite de 200 caracteres.";
        if (string.IsNullOrWhiteSpace(dto.Portal)) return "El portal es obligatorio.";
        if (dto.Portal.Length > 100) return "El portal supera el límite de 100 caracteres.";
        if (string.IsNullOrWhiteSpace(dto.OriginalUrl)) return "La URL original es obligatoria.";
        if (!IsValidHttpUrl(dto.OriginalUrl))
            return "La URL original no es válida (debe ser absoluta y usar http o https).";
        if (!string.IsNullOrEmpty(dto.ApplicationUrl) && !IsValidHttpUrl(dto.ApplicationUrl))
            return "La URL de postulación no es válida (debe ser absoluta y usar http o https).";
        if (dto.SalaryMinimum is < 0 || dto.SalaryMaximum is < 0) return "El salario no puede ser negativo.";
        if (dto.SalaryMinimum is { } min && dto.SalaryMaximum is { } max && max < min)
            return "El salario máximo no puede ser menor al mínimo.";
        if (dto.CompatibilityScore is < 0 or > 100) return "La compatibilidad debe estar entre 0 y 100.";
        if (dto.PublishedAt is { } p && (p < new DateTime(1990, 1, 1) || p > DateTime.UtcNow.AddDays(2)))
            return "La fecha de publicación está fuera de rango.";
        if (dto.LastVerifiedAt is { } v && (v < new DateTime(1990, 1, 1) || v > DateTime.UtcNow.AddDays(2)))
            return "La fecha de verificación está fuera de rango.";
        if (!string.IsNullOrEmpty(dto.ExternalId) && dto.ExternalId.Length > 200)
            return "El identificador externo supera el límite de 200 caracteres.";
        if (dto.Technologies is { Count: > 50 }) return "Máximo 50 tecnologías por oferta.";
        return null;
    }

    /// <summary>
    /// URL http/https absoluta con límite de longitud. Al restringir el esquema a http/https
    /// se rechazan también protocolos peligrosos (javascript:, data:, file:, vbscript:, etc.).
    /// </summary>
    public static bool IsValidHttpUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || url.Length > 2000) return false;
        return Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    private static TEnum? ParseEnum<TEnum>(string? value) where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return Enum.TryParse<TEnum>(value, ignoreCase: true, out var parsed) ? parsed : null;
    }

    public async Task<BatchItemResultDto> IngestOneAsync(
        Guid userId, Guid agentId, Guid? executionId, JobOfferSubmissionDto dto, CancellationToken ct)
    {
        var validationError = ValidateSubmission(dto);
        if (validationError is not null)
            return new BatchItemResultDto { Index = -1, Result = ResultRejected, Message = validationError };

        var now = DateTime.UtcNow;
        var normalizedUrl = UrlNormalizer.Normalize(dto.OriginalUrl);
        var normalizedAppUrl = UrlNormalizer.Normalize(dto.ApplicationUrl);
        var title = dto.Title.Trim();
        var company = dto.Company.Trim();
        var portal = dto.Portal.Trim();
        var verifiedAt = dto.LastVerifiedAt;
        var verStatus = ParseEnum<VerificationStatus>(dto.VerificationStatus) ?? VerificationStatus.PendingVerification;
        var datePrecision = ParseEnum<PublicationDatePrecision>(dto.PublicationDatePrecision) ?? PublicationDatePrecision.Unknown;

        // ---- Confirmed duplicate search (external id, normalized original or application URL) ----
        // Sources are checked too: an offer may already exist because ANOTHER source registered it
        // with a different normalized original URL but the same external id or application URL.
        var candidateQuery = db.JobOffers.Where(j => j.UserId == userId);
        var byUrl = await candidateQuery
            .Where(j => (j.NormalizedUrl == normalizedUrl)
                        || (!string.IsNullOrEmpty(normalizedAppUrl) && j.NormalizedUrl == normalizedAppUrl))
            .ToListAsync(ct);
        JobOffer? existing = null;
        if (!string.IsNullOrEmpty(dto.ExternalId))
        {
            existing = await candidateQuery
                .FirstOrDefaultAsync(j => j.ExternalId == dto.ExternalId && j.Portal == portal, ct);
        }
        if (existing is null && byUrl.Count == 0)
        {
            // Source-level lookup: same external id in the same portal, same normalized source URL
            // or same normalized application URL registered by any prior source.
            var sourceOwnedOfferIds = await db.JobOfferSources.AsNoTracking()
                .Where(s => s.JobOffer.UserId == userId &&
                    ((!string.IsNullOrEmpty(dto.ExternalId) && s.ExternalId == dto.ExternalId && s.Portal == portal) ||
                     (s.SourceUrlNormalized == normalizedUrl) ||
                     (!string.IsNullOrEmpty(normalizedAppUrl) && s.SourceUrlNormalized == normalizedAppUrl)))
                .Select(s => s.JobOfferId)
                .Distinct()
                .ToListAsync(ct);
            if (sourceOwnedOfferIds.Count > 0)
                existing = await candidateQuery.FirstOrDefaultAsync(j => sourceOwnedOfferIds.Contains(j.Id), ct);
        }
        existing ??= byUrl.FirstOrDefault();

        if (existing is not null)
        {
            // Confirmed duplicate: refresh discovery metadata, fill missing data, add source.
            existing.LastDiscoveredAt = now;
            existing.LastVerifiedAt ??= verifiedAt;
            existing.VerificationStatus = verStatus != VerificationStatus.PendingVerification
                ? verStatus
                : existing.VerificationStatus;

            if (!existing.IsManuallyEdited)
            {
                if (existing.SalaryMinimum is null && dto.SalaryMinimum is not null) existing.SalaryMinimum = dto.SalaryMinimum;
                if (existing.SalaryMaximum is null && dto.SalaryMaximum is not null) existing.SalaryMaximum = dto.SalaryMaximum;
                if (string.IsNullOrEmpty(existing.SalaryCurrency) && !string.IsNullOrEmpty(dto.SalaryCurrency)) existing.SalaryCurrency = dto.SalaryCurrency;
                if (string.IsNullOrEmpty(existing.SalaryPeriod) && !string.IsNullOrEmpty(dto.SalaryPeriod)) existing.SalaryPeriod = dto.SalaryPeriod;
                if (existing.CompatibilityScore is null && dto.CompatibilityScore is not null) existing.CompatibilityScore = dto.CompatibilityScore;
                if (string.IsNullOrEmpty(existing.CompatibilityExplanation) && !string.IsNullOrEmpty(dto.CompatibilityExplanation)) existing.CompatibilityExplanation = dto.CompatibilityExplanation;
                if (existing.WorkMode == WorkMode.NotSpecified && ParseEnum<WorkMode>(dto.WorkMode) is { } wm) existing.WorkMode = wm;
                if (existing.EmploymentType == EmploymentType.NotSpecified && ParseEnum<EmploymentType>(dto.EmploymentType) is { } et) existing.EmploymentType = et;
                if (existing.Seniority == Seniority.NotSpecified && ParseEnum<Seniority>(dto.Seniority) is { } sen) existing.Seniority = sen;
                if (existing.PublishedAt is null && dto.PublishedAt is not null) { existing.PublishedAt = dto.PublishedAt; existing.PublicationDatePrecision = datePrecision; }
                if (string.IsNullOrEmpty(existing.ApplicationUrl) && !string.IsNullOrEmpty(dto.ApplicationUrl)) existing.ApplicationUrl = dto.ApplicationUrl.Trim();
            }

            // ATOMICIDAD POR OFERTA: la actualización de la oferta, sus tecnologías y la nueva
            // fuente se agregan al ChangeTracker y se confirman con UN solo SaveChangesAsync
            // (EF Core lo ejecuta dentro de una única transacción). Antes había dos llamadas:
            // si la segunda fallaba, la oferta quedaba actualizada sin su fuente mientras la
            // respuesta la identificaba como rechazada.
            var sourceExists = await db.JobOfferSources.AnyAsync(s =>
                s.JobOfferId == existing.Id && s.AiAgentId == agentId &&
                (executionId == null || s.SearchExecutionId == executionId), ct);
            if (!sourceExists)
            {
                db.JobOfferSources.Add(new JobOfferSource
                {
                    JobOfferId = existing.Id,
                    AiAgentId = agentId,
                    SearchExecutionId = executionId,
                    Portal = portal,
                    ExternalId = dto.ExternalId,
                    SourceUrl = dto.OriginalUrl.Trim(),
                    SourceUrlNormalized = UrlNormalizer.Normalize(dto.OriginalUrl),
                    PublishedAt = dto.PublishedAt,
                    DiscoveredAt = now,
                    LastVerifiedAt = verifiedAt,
                    VerificationStatus = verStatus,
                    CompatibilityScore = dto.CompatibilityScore,
                    CompatibilityExplanation = dto.CompatibilityExplanation
                });
            }

            await AddTechnologiesAsync(existing, userId, dto.Technologies, ct);
            await db.SaveChangesAsync(ct); // única confirmación: oferta + tecnologías + fuente

            return sourceExists
                ? new BatchItemResultDto { JobOfferId = existing.Id, Result = ResultDuplicate, Message = "La oferta ya estaba registrada por este agente." }
                : new BatchItemResultDto { JobOfferId = existing.Id, Result = ResultUpdated, Message = "Oferta existente actualizada con nueva fuente." };
        }

        // ---- New offer (possible duplicates by title+company+location are NOT merged, per business rules) ----
        var offer = new JobOffer
        {
            UserId = userId,
            ExternalId = dto.ExternalId,
            Title = title,
            NormalizedTitle = UrlNormalizer.NormalizeText(title),
            Company = company,
            NormalizedCompany = UrlNormalizer.NormalizeText(company),
            Description = Truncate(dto.Description, 20000),
            Requirements = Truncate(dto.Requirements, 20000),
            Responsibilities = Truncate(dto.Responsibilities, 20000),
            Benefits = Truncate(dto.Benefits, 20000),
            Seniority = ParseEnum<Seniority>(dto.Seniority) ?? Seniority.NotSpecified,
            Country = Truncate(dto.Country, 100),
            Location = Truncate(dto.Location, 200),
            WorkMode = ParseEnum<WorkMode>(dto.WorkMode) ?? WorkMode.NotSpecified,
            EmploymentType = ParseEnum<EmploymentType>(dto.EmploymentType) ?? EmploymentType.NotSpecified,
            SalaryMinimum = dto.SalaryMinimum,
            SalaryMaximum = dto.SalaryMaximum,
            SalaryCurrency = dto.SalaryCurrency,
            SalaryPeriod = dto.SalaryPeriod,
            PublishedAt = dto.PublishedAt,
            PublicationDatePrecision = datePrecision,
            FirstDiscoveredAt = now,
            LastDiscoveredAt = now,
            LastVerifiedAt = verifiedAt,
            OriginalUrl = dto.OriginalUrl.Trim(),
            NormalizedUrl = normalizedUrl,
            ApplicationUrl = string.IsNullOrEmpty(dto.ApplicationUrl) ? null : dto.ApplicationUrl.Trim(),
            Portal = portal,
            CompatibilityScore = dto.CompatibilityScore,
            CompatibilityExplanation = Truncate(dto.CompatibilityExplanation, 4000),
            VerificationStatus = verStatus,
            IsActive = true,
            IsArchived = false,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.JobOffers.Add(offer);
        await AddTechnologiesAsync(offer, userId, dto.Technologies, ct);

        db.JobOfferSources.Add(new JobOfferSource
        {
            JobOfferId = offer.Id,
            AiAgentId = agentId,
            SearchExecutionId = executionId,
            Portal = portal,
            ExternalId = dto.ExternalId,
            SourceUrl = dto.OriginalUrl.Trim(),
            SourceUrlNormalized = normalizedUrl,
            PublishedAt = dto.PublishedAt,
            DiscoveredAt = now,
            LastVerifiedAt = verifiedAt,
            VerificationStatus = verStatus,
            CompatibilityScore = dto.CompatibilityScore,
            CompatibilityExplanation = dto.CompatibilityExplanation
        });

        db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            AiAgentId = agentId,
            Action = "JobOfferCreated",
            EntityType = "JobOffer",
            EntityId = offer.Id.ToString(),
            Result = "Created",
            CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
        return new BatchItemResultDto { JobOfferId = offer.Id, Result = ResultCreated, Message = "Oferta registrada correctamente." };
    }

    private async Task AddTechnologiesAsync(JobOffer offer, Guid userId, List<string> technologies, CancellationToken ct)
    {
        foreach (var rawTech in technologies.Where(t => !string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.OrdinalIgnoreCase).Take(50))
        {
            var name = rawTech.Trim();
            var normalized = UrlNormalizer.NormalizeText(name);
            var tech = await db.Technologies.FirstOrDefaultAsync(t => t.NormalizedName == normalized, ct);
            if (tech is null)
            {
                tech = new Technology { Name = name, NormalizedName = normalized, IsActive = true, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
                db.Technologies.Add(tech);
            }
            var alreadyLinked = await db.JobOfferTechnologies
                .AnyAsync(jt => jt.JobOfferId == offer.Id && jt.Technology.NormalizedName == normalized, ct);
            if (alreadyLinked) continue;
            db.JobOfferTechnologies.Add(new JobOfferTechnology { JobOfferId = offer.Id, TechnologyId = tech.Id });
        }
    }

    private static string? Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) ? value : (value.Length <= max ? value : value[..max]);
}

// ======================= Batch reception =======================

public record ReceiveBatchCommand(BatchRequestDto Request) : IRequest<BatchResponseDto>;

/// <summary>
/// Batch reception. Three outcomes are tracked independently:
/// 1. execution.Status = the SEARCH outcome reported by the agent (preserved verbatim: a "Failed"
///    search with zero offers stays Failed and is never counted as successful);
/// 2. response counters = the PERSISTENCE outcome of this batch (created/updated/duplicates/rejected);
/// 3. per-offer errors are contained: a failed offer never blocks the rest of the batch and never
///    leaves invalid entities in the ChangeTracker (details go only to the server log).
/// </summary>
public class ReceiveBatchHandler(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IngestService ingest,
    Microsoft.Extensions.Logging.ILogger<ReceiveBatchHandler> logger)
    : IRequestHandler<ReceiveBatchCommand, BatchResponseDto>
{
    public async Task<BatchResponseDto> Handle(ReceiveBatchCommand request, CancellationToken ct)
    {
        var agentId = currentUser.AgentId ?? throw new UnauthorizedAgentException("El endpoint requiere autenticación de agente mediante X-API-Key.");
        var userId = currentUser.UserId ?? throw new UnauthorizedAgentException("No se pudo resolver el propietario de la API Key.");
        // Permissions are enforced by the authorization policy ("AgentBatch"); defense-in-depth kept minimal here.

        var batch = request.Request;
        var response = new BatchResponseDto { Received = batch.Offers.Count };

        if (batch.Offers.Count > IngestService.MaxOffersPerBatch)
        {
            response.Errors.Add($"El lote supera el máximo de {IngestService.MaxOffersPerBatch} ofertas por solicitud.");
            return response;
        }

        var agent = await db.AiAgents.FirstOrDefaultAsync(a => a.Id == agentId && a.UserId == userId, ct)
            ?? throw new UnauthorizedAgentException("Agente no encontrado o inactivo.");
        if (!agent.IsActive)
            throw new UnauthorizedAgentException("El agente está desactivado.");

        var agentReportedStatus = ParseStatus(batch.ExecutionStatus);
        var execution = new SearchExecution
        {
            UserId = userId,
            AiAgentId = agentId,
            ExternalExecutionId = batch.ExternalExecutionId,
            StartedAt = batch.StartedAt ?? DateTime.UtcNow,
            FinishedAt = batch.FinishedAt,
            Status = agentReportedStatus, // preserved verbatim (search outcome)
            OffersFound = batch.OffersFound,
            OffersReceived = batch.Offers.Count,
            PortalsConsulted = System.Text.Json.JsonSerializer.Serialize(batch.PortalsConsulted),
            Errors = System.Text.Json.JsonSerializer.Serialize(batch.Errors),
            CreatedAt = DateTime.UtcNow
        };
        db.SearchExecutions.Add(execution);
        await db.SaveChangesAsync(ct); // persist execution first so offers can reference it

        // In-batch duplicate detection: repeated offers inside the same request never reach the DB twice.
        var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenExternalIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (dto, index) in batch.Offers.Select((o, i) => (o, i)))
        {
            try
            {
                var result = IsInBatchDuplicate(dto, seenUrls, seenExternalIds)
                    ? new BatchItemResultDto { Result = IngestService.ResultDuplicate, Message = "Oferta repetida dentro del mismo lote." }
                    : await ingest.IngestOneAsync(userId, agentId, execution.Id, dto, ct);
                result.Index = index;
                response.Items.Add(result);
                RegisterSeenKeys(dto, seenUrls, seenExternalIds);
                switch (result.Result)
                {
                    case IngestService.ResultCreated: response.Created++; break;
                    case IngestService.ResultUpdated: response.Updated++; break;
                    case IngestService.ResultDuplicate: response.Duplicates++; break;
                    case IngestService.ResultRejected: response.Rejected++; break;
                }
            }
            catch (DbUpdateException ex)
            {
                // Containment: log technical details server-side only (never expose InnerException to the client),
                // clear the tracker so the failed entities cannot be re-persisted, re-attach the shared
                // entities saved earlier, and continue with the remaining offers.
                logger.LogError(ex, "Persistencia falló para la oferta #{Index} del agente {AgentId}.", index, agentId);
                db.ChangeTracker.Clear();
                db.SearchExecutions.Attach(execution);
                db.AiAgents.Attach(agent);
                response.Rejected++;
                response.Items.Add(new BatchItemResultDto
                {
                    Index = index,
                    Result = IngestService.ResultRejected,
                    Message = "Error interno al persistir la oferta; el resto del lote continúa procesándose."
                });
            }
        }

        // Reception diagnostics (do NOT rewrite the agent-reported Status):
        execution.OffersCreated = response.Created;
        execution.OffersUpdated = response.Updated;
        execution.DuplicatesDetected = response.Duplicates;
        execution.OffersRejected = response.Rejected;
        execution.FinishedAt ??= DateTime.UtcNow;
        var receptionErrors = response.Items
            .Where(i => i.Result == IngestService.ResultRejected)
            .Select(i => $"Ítem {i.Index}: {i.Message}")
            .ToList();
        if (receptionErrors.Count > 0)
            execution.Errors = System.Text.Json.JsonSerializer.Serialize(batch.Errors.Concat(receptionErrors).ToList());

        agent.LastExecutionAt = DateTime.UtcNow;
        if (agentReportedStatus is SearchExecutionStatus.Completed or SearchExecutionStatus.PartiallyCompleted)
            agent.LastSuccessfulExecutionAt = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        response.ExecutionId = execution.Id;
        response.Success = true; // partially valid batches are OK; per-item results tell the story
        return response;
    }

    private static bool IsInBatchDuplicate(JobOfferSubmissionDto dto, HashSet<string> urls, HashSet<string> externalIds)
    {
        var url = UrlNormalizer.Normalize(dto.OriginalUrl);
        var appUrl = UrlNormalizer.Normalize(dto.ApplicationUrl);
        if (!string.IsNullOrEmpty(url) && urls.Contains(url)) return true;
        if (!string.IsNullOrEmpty(appUrl) && urls.Contains(appUrl)) return true;
        if (!string.IsNullOrEmpty(dto.ExternalId) && externalIds.Contains($"{dto.Portal.Trim()}|{dto.ExternalId.Trim()}")) return true;
        return false;
    }

    private static void RegisterSeenKeys(JobOfferSubmissionDto dto, HashSet<string> urls, HashSet<string> externalIds)
    {
        var url = UrlNormalizer.Normalize(dto.OriginalUrl);
        if (!string.IsNullOrEmpty(url)) urls.Add(url);
        var appUrl = UrlNormalizer.Normalize(dto.ApplicationUrl);
        if (!string.IsNullOrEmpty(appUrl)) urls.Add(appUrl);
        if (!string.IsNullOrEmpty(dto.ExternalId)) externalIds.Add($"{dto.Portal.Trim()}|{dto.ExternalId.Trim()}");
    }

    private static SearchExecutionStatus ParseStatus(string? value) =>
        Enum.TryParse<SearchExecutionStatus>(value, ignoreCase: true, out var s) ? s : SearchExecutionStatus.Completed;
}

// ======================= Listing / detail =======================

public record ListJobOffersQuery(JobOfferFilter Filter) : IRequest<PagedResult<JobOfferDto>>;

public class ListJobOffersHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<ListJobOffersQuery, PagedResult<JobOfferDto>>
{
    public async Task<PagedResult<JobOfferDto>> Handle(ListJobOffersQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var f = request.Filter;
        f.Page = Math.Max(1, f.Page);
        f.PageSize = Math.Clamp(f.PageSize, 1, 100);

        var query = db.JobOffers.AsNoTracking().Where(j => j.UserId == userId && j.IsArchived == f.Archived);

        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = f.Search.Trim();
            query = query.Where(j =>
                EF.Functions.Like(j.Title, $"%{s}%") ||
                EF.Functions.Like(j.Company, $"%{s}%") ||
                EF.Functions.Like(j.Description!, $"%{s}%") ||
                EF.Functions.Like(j.Location!, $"%{s}%"));
        }
        if (!string.IsNullOrWhiteSpace(f.Company)) query = query.Where(j => EF.Functions.Like(j.Company, $"%{f.Company.Trim()}%"));
        if (!string.IsNullOrWhiteSpace(f.Title)) query = query.Where(j => EF.Functions.Like(j.Title, $"%{f.Title.Trim()}%"));
        if (!string.IsNullOrWhiteSpace(f.Country)) query = query.Where(j => j.Country == f.Country);
        if (!string.IsNullOrWhiteSpace(f.Location)) query = query.Where(j => EF.Functions.Like(j.Location!, $"%{f.Location.Trim()}%"));
        if (!string.IsNullOrWhiteSpace(f.Portal)) query = query.Where(j => j.Portal == f.Portal);
        if (!string.IsNullOrWhiteSpace(f.Technology))
            query = query.Where(j => j.Technologies.Any(t => t.Technology.Name == f.Technology));
        if (f.Seniority is not null) query = query.Where(j => j.Seniority == f.Seniority);
        if (f.WorkMode is not null) query = query.Where(j => j.WorkMode == f.WorkMode);
        if (f.EmploymentType is not null) query = query.Where(j => j.EmploymentType == f.EmploymentType);
        if (f.VerificationStatus is not null) query = query.Where(j => j.VerificationStatus == f.VerificationStatus);
        if (f.AgentId is not null) query = query.Where(j => j.Sources.Any(s => s.AiAgentId == f.AgentId));
        if (f.PublishedFrom is not null) query = query.Where(j => j.PublishedAt >= f.PublishedFrom);
        if (f.PublishedTo is not null) query = query.Where(j => j.PublishedAt <= f.PublishedTo);
        if (f.DiscoveredFrom is not null) query = query.Where(j => j.FirstDiscoveredAt >= f.DiscoveredFrom);
        if (f.DiscoveredTo is not null) query = query.Where(j => j.FirstDiscoveredAt <= f.DiscoveredTo);
        if (f.MinCompatibility is not null) query = query.Where(j => j.CompatibilityScore >= f.MinCompatibility);
        if (f.MaxCompatibility is not null) query = query.Where(j => j.CompatibilityScore <= f.MaxCompatibility);
        if (f.MinSalary is not null) query = query.Where(j => (j.SalaryMaximum ?? j.SalaryMinimum) >= f.MinSalary);
        if (f.TagId is not null) query = query.Where(j => j.Tags.Any(t => t.TagId == f.TagId));
        if (f.ApplicationStatus is not null) query = query.Where(j => db.Applications.Any(a => a.JobOfferId == j.Id && a.Status == f.ApplicationStatus));

        var apps = db.Applications.AsNoTracking().Where(a => a.UserId == userId);
        if (f.FavoritesOnly == true) query = query.Where(j => apps.Any(a => a.JobOfferId == j.Id && a.IsFavorite));
        if (f.Priority is not null) query = query.Where(j => apps.Any(a => a.JobOfferId == j.Id && a.Priority == f.Priority));

        var totalCount = await query.CountAsync(ct);

        query = f.SortBy switch
        {
            "discovered_asc" => query.OrderBy(j => j.FirstDiscoveredAt),
            "compatibility_desc" => query.OrderByDescending(j => j.CompatibilityScore),
            "compatibility_asc" => query.OrderBy(j => j.CompatibilityScore),
            "salary_desc" => query.OrderByDescending(j => j.SalaryMaximum ?? j.SalaryMinimum),
            "company" => query.OrderBy(j => j.Company).ThenBy(j => j.Title),
            "title" => query.OrderBy(j => j.Title),
            "updated_desc" => query.OrderByDescending(j => j.UpdatedAt),
            "published_desc" => query.OrderByDescending(j => j.PublishedAt),
            _ => query.OrderByDescending(j => j.FirstDiscoveredAt)
        };

        var page = await query
            .Skip((f.Page - 1) * f.PageSize)
            .Take(f.PageSize)
            .Include(j => j.Technologies).ThenInclude(jt => jt.Technology)
            .Include(j => j.Tags).ThenInclude(jt => jt.Tag)
            .Include(j => j.Sources).ThenInclude(s => s.AiAgent)
            .ToListAsync(ct);

        var ids = page.Select(j => j.Id).ToList();
        var appMap = await apps.Where(a => ids.Contains(a.JobOfferId))
            .ToDictionaryAsync(a => a.JobOfferId, ct);

        var items = page.Select(j =>
        {
            appMap.TryGetValue(j.Id, out var app);
            return MapToDto(j, app);
        }).ToList();

        return new PagedResult<JobOfferDto> { Items = items, Page = f.Page, PageSize = f.PageSize, TotalCount = totalCount };
    }

    public static JobOfferDto MapToDto(JobOffer j, AppEntity? app) => new()
    {
        Id = j.Id,
        ExternalId = j.ExternalId,
        Title = j.Title,
        Company = j.Company,
        Description = j.Description,
        Requirements = j.Requirements,
        Responsibilities = j.Responsibilities,
        Benefits = j.Benefits,
        Seniority = j.Seniority,
        Country = j.Country,
        Location = j.Location,
        WorkMode = j.WorkMode,
        EmploymentType = j.EmploymentType,
        SalaryMinimum = j.SalaryMinimum,
        SalaryMaximum = j.SalaryMaximum,
        SalaryCurrency = j.SalaryCurrency,
        SalaryPeriod = j.SalaryPeriod,
        PublishedAt = j.PublishedAt,
        PublicationDatePrecision = j.PublicationDatePrecision,
        FirstDiscoveredAt = j.FirstDiscoveredAt,
        LastDiscoveredAt = j.LastDiscoveredAt,
        LastVerifiedAt = j.LastVerifiedAt,
        ExpirationDate = j.ExpirationDate,
        OriginalUrl = j.OriginalUrl,
        ApplicationUrl = j.ApplicationUrl,
        Portal = j.Portal,
        RecruiterName = j.RecruiterName,
        RecruiterContact = j.RecruiterContact,
        CompatibilityScore = j.CompatibilityScore,
        CompatibilityExplanation = j.CompatibilityExplanation,
        VerificationStatus = j.VerificationStatus,
        IsArchived = j.IsArchived,
        Technologies = j.Technologies.Select(t => t.Technology.Name).ToList(),
        Tags = j.Tags.Select(t => t.Tag.Name).ToList(),
        Agents = j.Sources.Select(s => s.AiAgent.Name).Distinct().ToList(),
        SourceCount = j.Sources.Count,
        ApplicationId = app?.Id,
        ApplicationStatus = app?.Status,
        Priority = app?.Priority,
        IsFavorite = app?.IsFavorite ?? false
    };
}

public record GetJobOfferQuery(Guid Id) : IRequest<JobOfferDto>;

public class GetJobOfferHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<GetJobOfferQuery, JobOfferDto>
{
    public async Task<JobOfferDto> Handle(GetJobOfferQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var offer = await db.JobOffers.AsNoTracking()
            .Include(j => j.Technologies).ThenInclude(jt => jt.Technology)
            .Include(j => j.Tags).ThenInclude(jt => jt.Tag)
            .Include(j => j.Sources).ThenInclude(s => s.AiAgent)
            .FirstOrDefaultAsync(j => j.Id == request.Id && j.UserId == userId, ct)
            ?? throw new NotFoundException("Oferta laboral", request.Id);
        var app = await db.Applications.AsNoTracking().FirstOrDefaultAsync(a => a.JobOfferId == offer.Id && a.UserId == userId, ct);
        return ListJobOffersHandler.MapToDto(offer, app);
    }
}

public record CheckDuplicateQuery(JobOfferSubmissionDto Submission) : IRequest<CheckDuplicateResponseDto>;

public class CheckDuplicateHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<CheckDuplicateQuery, CheckDuplicateResponseDto>
{
    public async Task<CheckDuplicateResponseDto> Handle(CheckDuplicateQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var dto = request.Submission;
        var validationError = IngestService.ValidateSubmission(dto);
        if (validationError is not null)
            throw new AppValidationException(new Dictionary<string, string[]> { ["submission"] = [validationError] });
        var normalizedUrl = UrlNormalizer.Normalize(dto.OriginalUrl);
        var normalizedAppUrl = UrlNormalizer.Normalize(dto.ApplicationUrl);

        var offers = await db.JobOffers.AsNoTracking()
            .Where(j => j.UserId == userId &&
                (j.NormalizedUrl == normalizedUrl ||
                 (!string.IsNullOrEmpty(normalizedAppUrl) && j.NormalizedUrl == normalizedAppUrl) ||
                 (dto.ExternalId != null && j.ExternalId == dto.ExternalId && j.Portal == dto.Portal) ||
                 (j.NormalizedTitle == UrlNormalizer.NormalizeText(dto.Title) &&
                  j.NormalizedCompany == UrlNormalizer.NormalizeText(dto.Company))))
            .Take(20)
            .Select(j => new { j.Id, j.NormalizedUrl, j.ApplicationUrl, j.ExternalId, j.Portal, j.NormalizedTitle, j.NormalizedCompany, j.Location })
            .ToListAsync(ct);

        var incoming = new DuplicateDetector.Candidate(normalizedUrl, normalizedAppUrl, dto.ExternalId, dto.Portal,
            UrlNormalizer.NormalizeText(dto.Title), UrlNormalizer.NormalizeText(dto.Company), dto.Location);

        var response = new CheckDuplicateResponseDto();
        var matchIds = new List<(Guid Id, DuplicateDetector.MatchKind Kind)>();
        foreach (var o in offers)
        {
            var existing = new DuplicateDetector.Candidate(o.NormalizedUrl, UrlNormalizer.Normalize(o.ApplicationUrl),
                o.ExternalId, o.Portal, o.NormalizedTitle, o.NormalizedCompany, o.Location);
            var kind = DuplicateDetector.Match(existing, incoming);
            if (kind != DuplicateDetector.MatchKind.None) matchIds.Add((o.Id, kind));
        }

        var idList = matchIds.Select(m => m.Id).ToList();
        var loaded = await db.JobOffers.AsNoTracking()
            .Include(j => j.Technologies).ThenInclude(jt => jt.Technology)
            .Include(j => j.Tags).ThenInclude(jt => jt.Tag)
            .Include(j => j.Sources).ThenInclude(s => s.AiAgent)
            .Where(j => idList.Contains(j.Id)).ToListAsync(ct);
        foreach (var (id, kind) in matchIds)
        {
            var offer = loaded.First(j => j.Id == id);
            var dtoOffer = ListJobOffersHandler.MapToDto(offer, null);
            if (kind == DuplicateDetector.MatchKind.Confirmed)
            {
                response.ConfirmedMatches.Add(dtoOffer);
                response.IsConfirmedDuplicate = true;
            }
            else response.PossibleMatches.Add(dtoOffer);
        }
        return response;
    }
}

// ======================= Manual create / edit / lifecycle =======================

public record CreateJobOfferCommand(JobOfferSubmissionDto Submission) : IRequest<Guid>;

public class CreateJobOfferHandler(IApplicationDbContext db, ICurrentUserService currentUser, IngestService ingest)
    : IRequestHandler<CreateJobOfferCommand, Guid>
{
    public async Task<Guid> Handle(CreateJobOfferCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var error = IngestService.ValidateSubmission(request.Submission);
        if (error is not null) throw new AppValidationException(new Dictionary<string, string[]> { ["submission"] = [error] });

        // Manual creation skips agent-source registration but reuses normalization + tech handling.
        var result = await ingest.IngestOneAsync(userId, userId, null, request.Submission, ct);
        if (result.Result == IngestService.ResultRejected)
            throw new AppValidationException(new Dictionary<string, string[]> { ["submission"] = [result.Message] });
        if (result.JobOfferId is null) throw new BusinessRuleException("No se pudo registrar la oferta.");
        var offer = await db.JobOffers.FirstAsync(j => j.Id == result.JobOfferId, ct);
        offer.IsManuallyEdited = true;
        // Manual offers do not need the "source" row pointing at the user as an agent.
        var fakeSources = await db.JobOfferSources.Where(s => s.JobOfferId == offer.Id && s.AiAgentId == userId).ToListAsync(ct);
        db.JobOfferSources.RemoveRange(fakeSources);
        await db.SaveChangesAsync(ct);
        return offer.Id;
    }
}

public record UpdateJobOfferCommand(Guid Id, JobOfferSubmissionDto Submission) : IRequest<bool>;

public class UpdateJobOfferHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<UpdateJobOfferCommand, bool>
{
    public async Task<bool> Handle(UpdateJobOfferCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var offer = await db.JobOffers
            .Include(j => j.Technologies).ThenInclude(jt => jt.Technology)
            .FirstOrDefaultAsync(j => j.Id == request.Id && j.UserId == userId, ct)
            ?? throw new NotFoundException("Oferta laboral", request.Id);

        var s = request.Submission;
        // Same validation rules as agent ingestion apply to manual edits (URLs, enums, ranges, lengths).
        var validationError = IngestService.ValidateSubmission(s);
        if (validationError is not null)
            throw new AppValidationException(new Dictionary<string, string[]> { ["submission"] = [validationError] });

        offer.Title = s.Title.Trim();
        offer.NormalizedTitle = UrlNormalizer.NormalizeText(s.Title);
        offer.Company = s.Company.Trim();
        offer.NormalizedCompany = UrlNormalizer.NormalizeText(s.Company);
        offer.Description = s.Description;
        offer.Requirements = s.Requirements;
        offer.Responsibilities = s.Responsibilities;
        offer.Benefits = s.Benefits;
        offer.Seniority = Enum.TryParse<Seniority>(s.Seniority, true, out var sen) ? sen : offer.Seniority;
        offer.Country = s.Country;
        offer.Location = s.Location;
        offer.WorkMode = Enum.TryParse<WorkMode>(s.WorkMode, true, out var wm) ? wm : offer.WorkMode;
        offer.EmploymentType = Enum.TryParse<EmploymentType>(s.EmploymentType, true, out var et) ? et : offer.EmploymentType;
        offer.SalaryMinimum = s.SalaryMinimum;
        offer.SalaryMaximum = s.SalaryMaximum;
        offer.SalaryCurrency = s.SalaryCurrency;
        offer.SalaryPeriod = s.SalaryPeriod;
        offer.PublishedAt = s.PublishedAt;
        offer.ExpirationDate ??= null;
        if (!string.IsNullOrWhiteSpace(s.OriginalUrl)) { offer.OriginalUrl = s.OriginalUrl.Trim(); offer.NormalizedUrl = UrlNormalizer.Normalize(s.OriginalUrl); }
        offer.ApplicationUrl = s.ApplicationUrl;
        offer.CompatibilityScore = s.CompatibilityScore;
        offer.CompatibilityExplanation = s.CompatibilityExplanation;
        offer.IsManuallyEdited = true;
        offer.UpdatedAt = DateTime.UtcNow;

        offer.Technologies.Clear();
        var techNames = s.Technologies.Where(t => !string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.OrdinalIgnoreCase).Take(50).ToList();
        foreach (var name in techNames)
        {
            var normalized = UrlNormalizer.NormalizeText(name);
            var tech = await db.Technologies.FirstOrDefaultAsync(t => t.NormalizedName == normalized, ct)
                ?? new Technology { Name = name.Trim(), NormalizedName = normalized, IsActive = true };
            if (tech.Id == Guid.Empty) db.Technologies.Add(tech);
            offer.Technologies.Add(new JobOfferTechnology { JobOfferId = offer.Id, Technology = tech });
        }
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public record ArchiveJobOfferCommand(Guid Id) : IRequest<bool>;
public record RestoreJobOfferCommand(Guid Id) : IRequest<bool>;
public record DeleteJobOfferCommand(Guid Id) : IRequest<bool>;

public class ArchiveJobOfferHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<ArchiveJobOfferCommand, bool>
{
    public async Task<bool> Handle(ArchiveJobOfferCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var offer = await db.JobOffers.FirstOrDefaultAsync(j => j.Id == request.Id && j.UserId == userId, ct)
            ?? throw new NotFoundException("Oferta laboral", request.Id);
        offer.IsArchived = true;
        offer.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public class RestoreJobOfferHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<RestoreJobOfferCommand, bool>
{
    public async Task<bool> Handle(RestoreJobOfferCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var offer = await db.JobOffers.FirstOrDefaultAsync(j => j.Id == request.Id && j.UserId == userId, ct)
            ?? throw new NotFoundException("Oferta laboral", request.Id);
        offer.IsArchived = false;
        offer.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public class DeleteJobOfferHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<DeleteJobOfferCommand, bool>
{
    public async Task<bool> Handle(DeleteJobOfferCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var offer = await db.JobOffers
            .Include(j => j.Technologies)
            .Include(j => j.Tags)
            .Include(j => j.Sources)
            .FirstOrDefaultAsync(j => j.Id == request.Id && j.UserId == userId, ct)
            ?? throw new NotFoundException("Oferta laboral", request.Id);
        db.JobOfferTechnologies.RemoveRange(offer.Technologies);
        db.JobOfferTags.RemoveRange(offer.Tags);
        db.JobOfferSources.RemoveRange(offer.Sources);
        var apps = await db.Applications.Where(a => a.JobOfferId == offer.Id).ToListAsync(ct);
        db.Applications.RemoveRange(apps);
        db.JobOffers.Remove(offer);
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public record GetSourcesQuery(Guid Id) : IRequest<List<JobOfferSourceDto>>;

public class JobOfferSourceDto
{
    public Guid Id { get; set; }
    public string AgentName { get; set; } = string.Empty;
    public string Portal { get; set; } = string.Empty;
    public string? ExternalId { get; set; }
    public string? SourceUrl { get; set; }
    public DateTime DiscoveredAt { get; set; }
    public DateTime? LastVerifiedAt { get; set; }
    public VerificationStatus VerificationStatus { get; set; }
    public decimal? CompatibilityScore { get; set; }
}

public class GetSourcesHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<GetSourcesQuery, List<JobOfferSourceDto>>
{
    public async Task<List<JobOfferSourceDto>> Handle(GetSourcesQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var owns = await db.JobOffers.AnyAsync(j => j.Id == request.Id && j.UserId == userId, ct);
        if (!owns) throw new NotFoundException("Oferta laboral", request.Id);
        return await db.JobOfferSources.AsNoTracking()
            .Where(s => s.JobOfferId == request.Id)
            .OrderBy(s => s.DiscoveredAt)
            .Select(s => new JobOfferSourceDto
            {
                Id = s.Id,
                AgentName = s.AiAgent.Name,
                Portal = s.Portal,
                ExternalId = s.ExternalId,
                SourceUrl = s.SourceUrl,
                DiscoveredAt = s.DiscoveredAt,
                LastVerifiedAt = s.LastVerifiedAt,
                VerificationStatus = s.VerificationStatus,
                CompatibilityScore = s.CompatibilityScore
            })
            .ToListAsync(ct);
    }
}
