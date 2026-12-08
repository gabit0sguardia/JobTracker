using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Application.Interfaces;
using JobTracker.Domain.Entities;
using JobTracker.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JobTracker.Application.Features.Agents;

// ======================= Agents =======================

public record ListAgentsQuery : IRequest<List<AiAgentDto>>;
public record GetAgentQuery(Guid Id) : IRequest<AiAgentDto>;
public record CreateAgentCommand(CreateAgentDto Dto) : IRequest<Guid>;
public record UpdateAgentCommand(Guid Id, CreateAgentDto Dto) : IRequest<bool>;
public record SetAgentStatusCommand(Guid Id, bool IsActive) : IRequest<bool>;
public record DeleteAgentCommand(Guid Id) : IRequest<bool>;

public class ListAgentsHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<ListAgentsQuery, List<AiAgentDto>>
{
    public async Task<List<AiAgentDto>> Handle(ListAgentsQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var agents = await db.AiAgents.AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderBy(a => a.Name)
            .ToListAsync(ct);
        var ids = agents.Select(a => a.Id).ToList();
        var executions = await db.SearchExecutions.AsNoTracking()
            .Where(e => ids.Contains(e.AiAgentId)).ToListAsync(ct);
        // GroupBy compuesto no traducible en todos los proveedores: conteo en memoria.
        var activeKeyOwners = await db.ApiKeys.AsNoTracking()
            .Where(k => ids.Contains(k.AiAgentId) && k.IsActive && k.RevokedAt == null)
            .Select(k => k.AiAgentId)
            .ToListAsync(ct);
        var keyCounts = activeKeyOwners.GroupBy(k => k).ToDictionary(g => g.Key, g => g.Count());

        return agents.Select(a =>
        {
            var execs = executions.Where(e => e.AiAgentId == a.Id).ToList();
            var successful = execs.Count(e => e.Status is SearchExecutionStatus.Completed or SearchExecutionStatus.PartiallyCompleted);
            return new AiAgentDto
            {
                Id = a.Id,
                Name = a.Name,
                Provider = a.Provider,
                Description = a.Description,
                Color = a.Color,
                IsActive = a.IsActive,
                CreatedAt = a.CreatedAt,
                LastExecutionAt = a.LastExecutionAt,
                LastSuccessfulExecutionAt = a.LastSuccessfulExecutionAt,
                TotalExecutions = execs.Count,
                SuccessfulExecutions = successful,
                SuccessRate = execs.Count == 0 ? 0 : Math.Round(successful * 100.0 / execs.Count, 1),
                TotalOffers = execs.Sum(e => e.OffersFound),
                OffersCreated = execs.Sum(e => e.OffersCreated),
                DuplicatesDetected = execs.Sum(e => e.DuplicatesDetected),
                Errors = execs.Sum(e => e.OffersRejected) + execs.Count(e => e.Status == SearchExecutionStatus.Failed),
                ActiveApiKeys = keyCounts.GetValueOrDefault(a.Id, 0)
            };
        }).ToList();
    }
}

public class GetAgentHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<GetAgentQuery, AiAgentDto>
{
    public async Task<AiAgentDto> Handle(GetAgentQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var list = await new ListAgentsHandler(db, currentUser).Handle(new ListAgentsQuery(), ct);
        var agent = list.FirstOrDefault(a => a.Id == request.Id)
            ?? await (from a in db.AiAgents.AsNoTracking()
                      where a.Id == request.Id && a.UserId == userId
                      select new AiAgentDto
                      {
                          Id = a.Id, Name = a.Name, Provider = a.Provider, Description = a.Description,
                          Color = a.Color, IsActive = a.IsActive, CreatedAt = a.CreatedAt,
                          LastExecutionAt = a.LastExecutionAt, LastSuccessfulExecutionAt = a.LastSuccessfulExecutionAt
                      }).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Agente", request.Id);
        return agent;
    }
}

public class CreateAgentHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<CreateAgentCommand, Guid>
{
    public async Task<Guid> Handle(CreateAgentCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        if (string.IsNullOrWhiteSpace(request.Dto.Name)) throw new AppValidationException(new Dictionary<string, string[]> { ["name"] = ["El nombre es obligatorio."] });
        var agent = new AiAgent
        {
            UserId = userId,
            Name = request.Dto.Name.Trim(),
            Provider = (request.Dto.Provider ?? "Otro").Trim(),
            Description = request.Dto.Description,
            Color = string.IsNullOrWhiteSpace(request.Dto.Color) ? "#6366f1" : request.Dto.Color,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.AiAgents.Add(agent);
        await db.SaveChangesAsync(ct);
        return agent.Id;
    }
}

public class UpdateAgentHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<UpdateAgentCommand, bool>
{
    public async Task<bool> Handle(UpdateAgentCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var agent = await db.AiAgents.FirstOrDefaultAsync(a => a.Id == request.Id && a.UserId == userId, ct)
            ?? throw new NotFoundException("Agente", request.Id);
        agent.Name = string.IsNullOrWhiteSpace(request.Dto.Name) ? agent.Name : request.Dto.Name.Trim();
        agent.Provider = string.IsNullOrWhiteSpace(request.Dto.Provider) ? agent.Provider : request.Dto.Provider.Trim();
        agent.Description = request.Dto.Description;
        agent.Color = string.IsNullOrWhiteSpace(request.Dto.Color) ? agent.Color : request.Dto.Color;
        agent.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public class SetAgentStatusHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<SetAgentStatusCommand, bool>
{
    public async Task<bool> Handle(SetAgentStatusCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var agent = await db.AiAgents.FirstOrDefaultAsync(a => a.Id == request.Id && a.UserId == userId, ct)
            ?? throw new NotFoundException("Agente", request.Id);
        agent.IsActive = request.IsActive;
        agent.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public class DeleteAgentHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<DeleteAgentCommand, bool>
{
    public async Task<bool> Handle(DeleteAgentCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var agent = await db.AiAgents
            .Include(a => a.ApiKeys)
            .FirstOrDefaultAsync(a => a.Id == request.Id && a.UserId == userId, ct)
            ?? throw new NotFoundException("Agente", request.Id);
        var used = await db.JobOfferSources.AnyAsync(s => s.AiAgentId == agent.Id, ct);
        if (used)
        {
            // Keep referential history: deactivate instead of deleting.
            agent.IsActive = false;
            agent.UpdatedAt = DateTime.UtcNow;
            foreach (var key in agent.ApiKeys) { key.IsActive = false; key.RevokedAt = DateTime.UtcNow; }
            await db.SaveChangesAsync(ct);
            throw new BusinessRuleException("El agente tiene ofertas registradas; se desactivó en lugar de eliminarse para conservar la trazabilidad.");
        }
        db.ApiKeys.RemoveRange(agent.ApiKeys);
        db.AiAgents.Remove(agent);
        await db.SaveChangesAsync(ct);
        return true;
    }
}

// ======================= API Keys =======================

public record ListApiKeysQuery(Guid AgentId) : IRequest<List<ApiKeyDto>>;
public record CreateApiKeyCommand(Guid AgentId, CreateApiKeyDto Dto) : IRequest<ApiKeyCreatedDto>;
public record RevokeApiKeyCommand(Guid KeyId) : IRequest<bool>;
public record RotateApiKeyCommand(Guid KeyId) : IRequest<ApiKeyCreatedDto>;

public class ListApiKeysHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<ListApiKeysQuery, List<ApiKeyDto>>
{
    public async Task<List<ApiKeyDto>> Handle(ListApiKeysQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var owns = await db.AiAgents.AnyAsync(a => a.Id == request.AgentId && a.UserId == userId, ct);
        if (!owns) throw new NotFoundException("Agente", request.AgentId);
        return await db.ApiKeys.AsNoTracking()
            .Where(k => k.AiAgentId == request.AgentId)
            .OrderByDescending(k => k.CreatedAt)
            .Select(k => new ApiKeyDto
            {
                Id = k.Id, AiAgentId = k.AiAgentId, Name = k.Name, KeyPrefix = k.KeyPrefix,
                Permissions = k.Permissions, CreatedAt = k.CreatedAt, ExpiresAt = k.ExpiresAt,
                LastUsedAt = k.LastUsedAt, RevokedAt = k.RevokedAt,
                IsActive = k.IsActive && k.RevokedAt == null && (k.ExpiresAt == null || k.ExpiresAt > DateTime.UtcNow)
            })
            .ToListAsync(ct);
    }
}

public class CreateApiKeyHandler(IApplicationDbContext db, ICurrentUserService currentUser, IApiKeyService apiKeyService)
    : IRequestHandler<CreateApiKeyCommand, ApiKeyCreatedDto>
{
    public async Task<ApiKeyCreatedDto> Handle(CreateApiKeyCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var agent = await db.AiAgents.FirstOrDefaultAsync(a => a.Id == request.AgentId && a.UserId == userId, ct)
            ?? throw new NotFoundException("Agente", request.AgentId);
        if (string.IsNullOrWhiteSpace(request.Dto.Name))
            throw new AppValidationException(new Dictionary<string, string[]> { ["name"] = ["El nombre es obligatorio."] });

        var validPermissions = request.Dto.Permissions
            .Where(p => Enum.TryParse<ApiKeyPermission>(p, true, out _))
            .Select(p => Enum.Parse<ApiKeyPermission>(p, true).ToString())
            .Distinct()
            .ToList();
        if (validPermissions.Count == 0)
            validPermissions = [ApiKeyPermission.SubmitOffers.ToString()];

        var (rawKey, prefix, hash) = apiKeyService.Generate();
        var key = new ApiKey
        {
            UserId = userId,
            AiAgentId = agent.Id,
            Name = request.Dto.Name.Trim(),
            KeyHash = hash,
            KeyPrefix = prefix,
            Permissions = string.Join(",", validPermissions),
            ExpiresAt = request.Dto.ExpiresAt,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.ApiKeys.Add(key);
        await db.SaveChangesAsync(ct);
        return new ApiKeyCreatedDto
        {
            RawKey = rawKey,
            Key = new ApiKeyDto
            {
                Id = key.Id, AiAgentId = key.AiAgentId, Name = key.Name, KeyPrefix = key.KeyPrefix,
                Permissions = key.Permissions, CreatedAt = key.CreatedAt, ExpiresAt = key.ExpiresAt, IsActive = true
            }
        };
    }
}

public class RevokeApiKeyHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<RevokeApiKeyCommand, bool>
{
    public async Task<bool> Handle(RevokeApiKeyCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var key = await db.ApiKeys.FirstOrDefaultAsync(k => k.Id == request.KeyId && k.UserId == userId, ct)
            ?? throw new NotFoundException("API Key", request.KeyId);
        key.RevokedAt = DateTime.UtcNow;
        key.IsActive = false;
        key.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public class RotateApiKeyHandler(IApplicationDbContext db, ICurrentUserService currentUser, IApiKeyService apiKeyService)
    : IRequestHandler<RotateApiKeyCommand, ApiKeyCreatedDto>
{
    public async Task<ApiKeyCreatedDto> Handle(RotateApiKeyCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var key = await db.ApiKeys.FirstOrDefaultAsync(k => k.Id == request.KeyId && k.UserId == userId, ct)
            ?? throw new NotFoundException("API Key", request.KeyId);
        key.RevokedAt = DateTime.UtcNow;
        key.IsActive = false;

        var (rawKey, prefix, hash) = apiKeyService.Generate();
        var newKey = new ApiKey
        {
            UserId = key.UserId,
            AiAgentId = key.AiAgentId,
            Name = key.Name,
            KeyHash = hash,
            KeyPrefix = prefix,
            Permissions = key.Permissions,
            ExpiresAt = key.ExpiresAt,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.ApiKeys.Add(newKey);
        await db.SaveChangesAsync(ct);
        return new ApiKeyCreatedDto
        {
            RawKey = rawKey,
            Key = new ApiKeyDto
            {
                Id = newKey.Id, AiAgentId = newKey.AiAgentId, Name = newKey.Name, KeyPrefix = newKey.KeyPrefix,
                Permissions = newKey.Permissions, CreatedAt = newKey.CreatedAt, ExpiresAt = newKey.ExpiresAt, IsActive = true
            }
        };
    }
}

// ======================= Search executions =======================

public record ListSearchExecutionsQuery(Guid? AgentId, SearchExecutionStatus? Status, DateTime? From, DateTime? To,
    int Page, int PageSize) : IRequest<PagedResult<SearchExecutionDto>>;
public record GetSearchExecutionQuery(Guid Id) : IRequest<SearchExecutionDto>;
public record CreateExecutionCommand(ExecutionRegisterDto Dto) : IRequest<Guid>;
public record UpdateExecutionCommand(Guid Id, ExecutionRegisterDto Dto) : IRequest<bool>;

public class ListSearchExecutionsHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<ListSearchExecutionsQuery, PagedResult<SearchExecutionDto>>
{
    public async Task<PagedResult<SearchExecutionDto>> Handle(ListSearchExecutionsQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var query = db.SearchExecutions.AsNoTracking()
            .Include(e => e.AiAgent)
            .Where(e => e.UserId == userId);
        if (request.AgentId is not null) query = query.Where(e => e.AiAgentId == request.AgentId);
        if (request.Status is not null) query = query.Where(e => e.Status == request.Status);
        if (request.From is not null) query = query.Where(e => e.StartedAt >= request.From);
        if (request.To is not null) query = query.Where(e => e.StartedAt <= request.To);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(e => e.StartedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(e => new SearchExecutionDto
            {
                Id = e.Id, AiAgentId = e.AiAgentId, AgentName = e.AiAgent.Name, ExternalExecutionId = e.ExternalExecutionId,
                StartedAt = e.StartedAt, FinishedAt = e.FinishedAt, Status = e.Status, OffersFound = e.OffersFound,
                OffersReceived = e.OffersReceived, OffersCreated = e.OffersCreated, OffersUpdated = e.OffersUpdated,
                DuplicatesDetected = e.DuplicatesDetected, OffersRejected = e.OffersRejected,
                PortalsConsulted = ParseList(e.PortalsConsulted), Errors = ParseList(e.Errors)
            })
            .ToListAsync(ct);
        return new PagedResult<SearchExecutionDto> { Items = items, Page = page, PageSize = pageSize, TotalCount = total };
    }

    public static List<string> ParseList(string? json)
    {
        if (string.IsNullOrEmpty(json)) return [];
        try { return System.Text.Json.JsonSerializer.Deserialize<List<string>>(json) ?? []; }
        catch { return []; }
    }
}

public class GetSearchExecutionHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<GetSearchExecutionQuery, SearchExecutionDto>
{
    public async Task<SearchExecutionDto> Handle(GetSearchExecutionQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var e = await db.SearchExecutions.AsNoTracking()
            .Include(x => x.AiAgent)
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.UserId == userId, ct)
            ?? throw new NotFoundException("Ejecución", request.Id);
        return new SearchExecutionDto
        {
            Id = e.Id, AiAgentId = e.AiAgentId, AgentName = e.AiAgent.Name, ExternalExecutionId = e.ExternalExecutionId,
            StartedAt = e.StartedAt, FinishedAt = e.FinishedAt, Status = e.Status, OffersFound = e.OffersFound,
            OffersReceived = e.OffersReceived, OffersCreated = e.OffersCreated, OffersUpdated = e.OffersUpdated,
            DuplicatesDetected = e.DuplicatesDetected, OffersRejected = e.OffersRejected,
            PortalsConsulted = ListSearchExecutionsHandler.ParseList(e.PortalsConsulted),
            Errors = ListSearchExecutionsHandler.ParseList(e.Errors)
        };
    }
}

// ======================= Execution register/update (agents) =======================

/// <summary>
/// Registra una ejecución de búsqueda informada por un agente (permiso ManageExecutions).
/// El estado informado por el agente se conserva tal cual: una búsqueda fallida sin ofertas
/// queda registrada como Failed y NO se cuenta como exitosa.
/// </summary>
public class CreateExecutionHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<CreateExecutionCommand, Guid>
{
    public async Task<Guid> Handle(CreateExecutionCommand request, CancellationToken ct)
    {
        var agentId = currentUser.AgentId
            ?? throw new UnauthorizedAgentException("El registro de ejecuciones requiere autenticación de agente mediante X-API-Key.");
        var userId = currentUser.UserId
            ?? throw new UnauthorizedAgentException("No se pudo resolver el propietario de la API Key.");

        var agent = await db.AiAgents.FirstOrDefaultAsync(a => a.Id == agentId && a.UserId == userId, ct)
            ?? throw new UnauthorizedAgentException("Agente no encontrado o inactivo.");
        if (!agent.IsActive)
            throw new UnauthorizedAgentException("El agente está desactivado.");

        var dto = request.Dto;
        var status = ParseStatus(dto.ExecutionStatus);
        if (dto.StartedAt is { } s && dto.FinishedAt is { } f && f < s)
            throw new AppValidationException(new Dictionary<string, string[]> { ["finishedAt"] = ["finishedAt no puede ser anterior a startedAt."] });

        var execution = new SearchExecution
        {
            UserId = userId,
            AiAgentId = agentId,
            ExternalExecutionId = dto.ExternalExecutionId,
            StartedAt = dto.StartedAt ?? DateTime.UtcNow,
            FinishedAt = dto.FinishedAt,
            Status = status, // estado informado por el agente, preservado
            OffersFound = Math.Max(0, dto.OffersFound),
            OffersReceived = 0, // las ofertas se contabilizan al enviar el lote
            PortalsConsulted = System.Text.Json.JsonSerializer.Serialize(dto.PortalsConsulted),
            Errors = System.Text.Json.JsonSerializer.Serialize(dto.Errors),
            CreatedAt = DateTime.UtcNow
        };
        db.SearchExecutions.Add(execution);
        agent.LastExecutionAt = DateTime.UtcNow;
        if (status is SearchExecutionStatus.Completed or SearchExecutionStatus.PartiallyCompleted)
            agent.LastSuccessfulExecutionAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return execution.Id;
    }

    private static SearchExecutionStatus ParseStatus(string? value) =>
        Enum.TryParse<SearchExecutionStatus>(value, ignoreCase: true, out var s) ? s : SearchExecutionStatus.Completed;
}

/// <summary>Permite a un agente actualizar SOLO sus propias ejecuciones (permiso ManageExecutions).</summary>
public class UpdateExecutionHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<UpdateExecutionCommand, bool>
{
    public async Task<bool> Handle(UpdateExecutionCommand request, CancellationToken ct)
    {
        var agentId = currentUser.AgentId
            ?? throw new UnauthorizedAgentException("La actualización de ejecuciones requiere autenticación de agente mediante X-API-Key.");
        var userId = currentUser.UserId
            ?? throw new UnauthorizedAgentException("No se pudo resolver el propietario de la API Key.");

        var execution = await db.SearchExecutions
            .FirstOrDefaultAsync(e => e.Id == request.Id && e.AiAgentId == agentId && e.UserId == userId, ct)
            ?? throw new NotFoundException("Ejecución", request.Id);

        var dto = request.Dto;
        if (!string.IsNullOrWhiteSpace(dto.ExecutionStatus) &&
            !Enum.TryParse<SearchExecutionStatus>(dto.ExecutionStatus, ignoreCase: true, out _))
            throw new AppValidationException(new Dictionary<string, string[]> { ["executionStatus"] = ["executionStatus no es un valor aceptado."] });
        if (dto.StartedAt is { } s && dto.FinishedAt is { } f && f < s)
            throw new AppValidationException(new Dictionary<string, string[]> { ["finishedAt"] = ["finishedAt no puede ser anterior a startedAt."] });

        if (dto.ExternalExecutionId is not null) execution.ExternalExecutionId = dto.ExternalExecutionId;
        if (dto.StartedAt is not null) execution.StartedAt = dto.StartedAt.Value;
        if (dto.FinishedAt is not null) execution.FinishedAt = dto.FinishedAt.Value;
        if (!string.IsNullOrWhiteSpace(dto.ExecutionStatus) &&
            Enum.TryParse<SearchExecutionStatus>(dto.ExecutionStatus, ignoreCase: true, out var status))
            execution.Status = status; // estado informado por el agente, preservado
        execution.OffersFound = Math.Max(0, dto.OffersFound);
        if (dto.PortalsConsulted.Count > 0)
            execution.PortalsConsulted = System.Text.Json.JsonSerializer.Serialize(dto.PortalsConsulted);
        if (dto.Errors.Count > 0)
            execution.Errors = System.Text.Json.JsonSerializer.Serialize(dto.Errors);
        execution.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }
}
