using JobTracker.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace JobTracker.Api.Auth;

/// <summary>
/// Representa en Swagger los esquemas de autenticación reales de cada endpoint:
/// usuarios (Bearer), agentes (ApiKey) o ambos como alternativas (NUNCA requeridos
/// simultáneamente). Endpoints públicos (login, health, version) no muestran candado.
/// </summary>
public class SwaggerAuthOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        // Explicit [AllowAnonymous] wins.
        if (context.MethodInfo.GetCustomAttributes(true).OfType<AllowAnonymousAttribute>().Any() &&
            !context.MethodInfo.DeclaringType!.GetCustomAttributes(true).OfType<AllowAnonymousAttribute>().Any())
        { /* attribute on the action itself → public */ }
        var anonymous =
            context.MethodInfo.GetCustomAttributes(true).OfType<AllowAnonymousAttribute>().Any() ||
            context.MethodInfo.DeclaringType?.GetCustomAttributes(true).OfType<AllowAnonymousAttribute>().Any() == true;
        if (anonymous) return;

        var authAttr =
            context.MethodInfo.GetCustomAttributes(true).OfType<EndpointAuthAttribute>().FirstOrDefault()
            ?? context.MethodInfo.DeclaringType?.GetCustomAttributes(true).OfType<EndpointAuthAttribute>().FirstOrDefault();

        var schemes = authAttr?.Schemes is { Length: > 0 } s
            ? s
            : ["Bearer"]; // fallback policy: user-only

        // Each scheme is added as a SEPARATE security requirement (OpenAPI OR semantics).
        operation.Security.Clear();
        foreach (var scheme in schemes)
        {
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = scheme }
                }] = []
            });
        }
    }
}
