using System.Security.Claims;
using System.Text.Encodings.Web;
using JobTracker.Api.Services;
using JobTracker.Application.Common;
using JobTracker.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobTracker.Api.Auth;

/// <summary>
/// Authentication scheme "ApiKey": reads the X-API-Key header, resolves the key
/// (prefix lookup + cryptographic verification), and issues a principal carrying
/// the owner user id, the agent id and the key permissions.
/// </summary>
public class ApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    JobTrackerDbContext db,
    IApiKeyService apiKeyService)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "ApiKey";
    public const string HeaderName = "X-API-Key";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var headerValue) || string.IsNullOrWhiteSpace(headerValue))
            return AuthenticateResult.NoResult();

        var resolved = await AgentPermissions.ResolveAsync(db, apiKeyService, headerValue.ToString(), Context.RequestAborted);
        if (resolved is null)
            return AuthenticateResult.Fail("API Key inválida, vencida o revocada.");

        var (key, user, agent) = resolved.Value;

        // Update last usage (fire-and-forget-ish, but persisted synchronously; cheap on indexed row).
        key.LastUsedAt = DateTime.UtcNow;
        key.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(Context.RequestAborted);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new("agentId", agent.Id.ToString()),
            new("agentName", agent.Name),
            new("permissions", key.Permissions)
        };
        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);
        return AuthenticateResult.Success(ticket);
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.ContentType = "application/problem+json";
        return Response.WriteAsJsonAsync(new
        {
            type = "https://tools.ietf.org/html/rfc9110#section-15.5.1",
            title = "No autorizado",
            status = 401,
            detail = "Se requiere autenticación: JWT (Authorization: Bearer) o X-API-Key para agentes."
        }, Context.RequestAborted);
    }
}
