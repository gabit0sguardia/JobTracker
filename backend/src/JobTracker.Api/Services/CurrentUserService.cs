using System.Security.Claims;
using JobTracker.Application.Common;
using JobTracker.Domain.Enums;
using JobTracker.Domain.Entities;
using JobTracker.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JobTracker.Api.Services;

/// <summary>
/// Resolves the current principal. Two cases:
/// - JWT user: UserId claim, no agent.
/// - API key agent: UserId + AgentId claims set by ApiKeyAuthenticationHandler (permissions included).
/// </summary>
public class CurrentUserService(IHttpContextAccessor accessor) : ICurrentUserService
{
    public Guid? UserId
    {
        get
        {
            var value = accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public Guid? AgentId
    {
        get
        {
            var value = accessor.HttpContext?.User.FindFirstValue("agentId");
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public bool IsAgent => AgentId is not null;

    public IReadOnlyList<string> Permissions
    {
        get
        {
            var raw = accessor.HttpContext?.User.FindFirstValue("permissions");
            if (string.IsNullOrEmpty(raw)) return [];
            return raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }
    }
}

/// <summary>Checks the agent permission list (claim "permissions") for a given capability.</summary>
public static class AgentPermissions
{
    public static bool Has(ICurrentUserService user, ApiKeyPermission permission) =>
        user.Permissions.Contains(permission.ToString());

    /// <summary>Resolves an API key from the store by prefix + full hash comparison.</summary>
    public static async Task<(ApiKey Key, ApplicationUser User, AiAgent Agent)?> ResolveAsync(
        JobTrackerDbContext db, IApiKeyService apiKeyService, string rawKey, CancellationToken ct)
    {
        var prefix = rawKey.Length >= 12 ? rawKey[..12] : rawKey;
        var candidates = await db.ApiKeys.AsNoTracking()
            .Include(k => k.AiAgent)
            .Where(k => k.KeyPrefix == prefix)
            .ToListAsync(ct);
        foreach (var key in candidates)
        {
            if (!apiKeyService.Verify(rawKey, key.KeyHash)) continue;
            if (!key.IsActive || key.RevokedAt is not null) return null;
            if (key.ExpiresAt is not null && key.ExpiresAt <= DateTime.UtcNow) return null;
            if (!key.AiAgent.IsActive) return null;
            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == key.UserId, ct);
            if (user is null || !user.IsActive) return null;
            return (key, user, key.AiAgent);
        }
        return null;
    }
}
