using System.Security.Claims;
using JobTracker.Domain.Enums;
using Microsoft.AspNetCore.Authorization;

namespace JobTracker.Api.Auth;

/// <summary>Nombres de las políticas de autorización explícitas del sistema.</summary>
public static class Policies
{
    /// <summary>Solo usuarios con JWT. Es la política de reserva (fallback) de toda la API.</summary>
    public const string UserOnly = "UserOnly";

    /// <summary>Agente autenticado con API Key y permiso SubmitBatch (o SubmitOffers).</summary>
    public const string AgentBatch = "AgentBatch";

    /// <summary>Servidor MCP (/mcp): usuario JWT o agente con API Key, ambos esquemas válidos.</summary>
    public const string McpServer = "McpServer";

    /// <summary>Agente autenticado con API Key y permiso CheckDuplicates.</summary>
    public const string AgentDuplicate = "AgentDuplicate";

    /// <summary>Agente autenticado con API Key y permiso ManageExecutions.</summary>
    public const string AgentExecution = "AgentExecution";

    /// <summary>Usuario JWT, o agente con permiso SubmitBatch/SubmitOffers (POST /job-offers).</summary>
    public const string OfferSubmit = "OfferSubmit";

    /// <summary>Usuario JWT, o agente con permiso CheckDuplicates (POST /job-offers/check-duplicate).</summary>
    public const string DuplicateCheck = "DuplicateCheck";
}

/// <summary>Exige que el principal esté autenticado con un esquema concreto (Bearer o ApiKey).</summary>
public class SchemeRequirement(string scheme) : IAuthorizationRequirement
{
    public string Scheme { get; } = scheme;
}

/// <summary>
/// Exige el esquema de usuario. Nota: el AuthenticationType de la identidad JWT NO es
/// "Bearer" (TokenValidationParameters.AuthenticationType por defecto), por lo que el
/// criterio es el principal: autenticado SIN el claim "agentId" (que solo emite el
/// handler de API Keys). El AuthenticationType también se fija explícitamente en Program.cs.
/// </summary>
public class SchemeRequirementHandler : AuthorizationHandler<SchemeRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, SchemeRequirement requirement)
    {
        if (requirement.Scheme == "Bearer")
        {
            if (context.User.Identities.Any(i => i.IsAuthenticated && !i.HasClaim(c => c.Type == "agentId")))
                context.Succeed(requirement);
        }
        else if (context.User.Identities.Any(i =>
                     i.IsAuthenticated && i.AuthenticationType == requirement.Scheme))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Exige un principal de agente (API Key: claim agentId) con al menos uno de los permisos indicados.
/// Los permisos viajan en el claim "permissions" emitido por ApiKeyAuthenticationHandler.
/// </summary>
public class AgentPermissionRequirement(params ApiKeyPermission[] allowedPermissions) : IAuthorizationRequirement
{
    public IReadOnlyList<ApiKeyPermission> AllowedPermissions { get; } = allowedPermissions;
}

public class AgentPermissionHandler : AuthorizationHandler<AgentPermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AgentPermissionRequirement requirement)
    {
        var isAgent = context.User.HasClaim(c => c.Type == "agentId");
        if (!isAgent) return Task.CompletedTask;
        if (PermissionChecks.SatisfiesPermissions(context.User, requirement.AllowedPermissions))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Usuario JWT **o** agente con los permisos indicados (endpoints híbridos: p. ej. POST /job-offers).
/// Si el agente no tiene el permiso, la política NO se satisface aunque la API Key sea válida.
/// </summary>
public class UserOrAgentPermissionRequirement(params ApiKeyPermission[] agentPermissions) : IAuthorizationRequirement
{
    public IReadOnlyList<ApiKeyPermission> AgentPermissions { get; } = agentPermissions;
}

public class UserOrAgentPermissionHandler : AuthorizationHandler<UserOrAgentPermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, UserOrAgentPermissionRequirement requirement)
    {
        // Usuario: autenticado sin el claim de agente (la identidad JWT no siempre expone
        // AuthenticationType == "Bearer"; ver SchemeRequirementHandler).
        if (context.User.Identities.Any(i => i.IsAuthenticated && !i.HasClaim(c => c.Type == "agentId")))
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }
        if (context.User.HasClaim(c => c.Type == "agentId") &&
            PermissionChecks.SatisfiesPermissions(context.User, requirement.AgentPermissions))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

/// <summary>Lee el claim "permissions" emitido por ApiKeyAuthenticationHandler.</summary>
internal static class PermissionChecks
{
    public static bool SatisfiesPermissions(System.Security.Claims.ClaimsPrincipal user, IReadOnlyList<ApiKeyPermission> allowed)
    {
        var granted = user.FindFirst("permissions")?.Value ?? string.Empty;
        var grantedSet = granted.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return allowed.Any(p => grantedSet.Contains(p.ToString(), StringComparer.OrdinalIgnoreCase));
    }
}

/// <summary>
/// Declara los esquemas de autenticación aceptados por un endpoint (para Swagger y para documentación).
/// Valores: "Bearer" (usuarios), "ApiKey" (agentes). Vacío = endpoint público.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public class EndpointAuthAttribute(params string[] schemes) : Attribute
{
    public string[] Schemes { get; } = schemes;
}

public static class AuthorizationRegistration
{
    public static IServiceCollection AddJobTrackerAuthorization(this IServiceCollection services)
    {
        services.AddSingleton<IAuthorizationHandler, SchemeRequirementHandler>();
        services.AddSingleton<IAuthorizationHandler, AgentPermissionHandler>();
        services.AddSingleton<IAuthorizationHandler, UserOrAgentPermissionHandler>();

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser()
                .AddRequirements(new SchemeRequirement("Bearer")).Build())
            .AddPolicy(Policies.UserOnly, p => p.RequireAuthenticatedUser()
                .AddRequirements(new SchemeRequirement("Bearer")))
            .AddPolicy(Policies.AgentBatch, p => p.RequireAuthenticatedUser()
                .AddRequirements(new AgentPermissionRequirement(ApiKeyPermission.SubmitBatch, ApiKeyPermission.SubmitOffers)))
            .AddPolicy(Policies.AgentDuplicate, p => p.RequireAuthenticatedUser()
                .AddRequirements(new AgentPermissionRequirement(ApiKeyPermission.CheckDuplicates)))
            .AddPolicy(Policies.AgentExecution, p => p.RequireAuthenticatedUser()
                .AddRequirements(new AgentPermissionRequirement(ApiKeyPermission.ManageExecutions)))
            .AddPolicy(Policies.OfferSubmit, p => p.RequireAuthenticatedUser()
                .AddRequirements(new UserOrAgentPermissionRequirement(ApiKeyPermission.SubmitBatch, ApiKeyPermission.SubmitOffers)))
            // MCP: cualquier principal autenticado (JWT Bearer de usuario o X-API-Key de agente);
            // las herramientas aplican sus propios chequeos de permiso según operación.
            .AddPolicy(Policies.McpServer, p => p.RequireAuthenticatedUser()
                .AddAuthenticationSchemes("Bearer", "ApiKey"))
            .AddPolicy(Policies.DuplicateCheck, p => p.RequireAuthenticatedUser()
                .AddRequirements(new UserOrAgentPermissionRequirement(ApiKeyPermission.CheckDuplicates)));
        return services;
    }
}
