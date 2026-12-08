using FluentValidation;
using JobTracker.Api.Auth;
using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Application.Features.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace JobTracker.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
[EndpointAuth("Bearer")] // se ajusta por acción (login/refresh son públicos)
public class AuthController(
    IMediator mediator,
    IValidator<LoginRequest> loginValidator,
    IValidator<ChangePasswordRequest> changePasswordValidator,
    IConfiguration config,
    IWebHostEnvironment env) : ControllerBase
{
    /// <summary>Inicia sesión. Devuelve JWT + refresh token (el refresh token también se establece como cookie HttpOnly).</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EndpointAuth()] // público
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var validation = await loginValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            throw new AppValidationException(validation.ToDictionary());
        var result = await mediator.Send(new LoginCommand(request), ct);

        // Hybrid strategy: cookie HttpOnly (invisible a XSS) + token en el cuerpo como fallback
        // para navegadores que bloquean cookies de terceros (se limpia al confirmarse el modo cookie).
        Response.Cookies.Append(RefreshTokenCookie.Name, result.RefreshToken, RefreshTokenCookie.Create(env, config));
        return Ok(result);
    }

    /// <summary>
    /// Renueva el access token. Requiere el header X-Requested-With (defensa CSRF del flujo con cookie).
    /// Modo seguro (cookie presente): el nuevo refresh token SOLO se establece como cookie HttpOnly.
    /// Modo de respaldo (cookie ausente por bloqueo de cookies de terceros): el nuevo refresh token
    /// viaja en el cuerpo y el cliente lo guarda hasta que el modo cookie vuelva a funcionar.
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EndpointAuth()] // público; autenticación por refresh token (cookie o cuerpo)
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest request, CancellationToken ct)
    {
        RequireAntiForgeryHeader();
        ValidateOrigin();

        var cookieToken = Request.Cookies.TryGetValue(RefreshTokenCookie.Name, out var cookieValue) ? cookieValue : null;
        var effectiveToken = !string.IsNullOrWhiteSpace(request.RefreshToken) ? request.RefreshToken : cookieToken;
        if (string.IsNullOrWhiteSpace(effectiveToken))
            return Problem(statusCode: 401, title: "No autorizado",
                detail: "No se recibió refresh token (ni cookie ni cuerpo).");

        var result = await mediator.Send(new RefreshCommand(new RefreshRequest(effectiveToken)), ct);

        Response.Cookies.Append(RefreshTokenCookie.Name, result.RefreshToken, RefreshTokenCookie.Create(env, config));
        // Secure mode: cookie arrived → never echo the refresh token back to JavaScript.
        var bodyToken = cookieToken is not null ? null : result.RefreshToken;
        return Ok(new RefreshResponse(result.AccessToken, result.AccessTokenExpiresAt, bodyToken));
    }

    /// <summary>
    /// Revoca el refresh token (cuerpo o cookie HttpOnly) y elimina la cookie.
    /// Requiere X-Requested-With (defensa CSRF) y valida el Origin contra la lista CORS,
    /// igual que /refresh: en modo cookie el token solo existe en la cookie HttpOnly,
    /// por lo que este endpoint es la ÚNICA vía de revocación del cliente.
    /// </summary>
    [HttpPost("logout")]
    [Authorize]
    [EndpointAuth("Bearer")]
    public async Task<IActionResult> Logout([FromBody] RefreshRequest request, CancellationToken ct)
    {
        RequireAntiForgeryHeader();
        ValidateOrigin();
        var cookieToken = Request.Cookies.TryGetValue(RefreshTokenCookie.Name, out var cookieValue) ? cookieValue : null;
        var effectiveToken = !string.IsNullOrWhiteSpace(request.RefreshToken) ? request.RefreshToken : cookieToken;
        // Revocación efectiva también en modo cookie: LogoutCommand revoca el hash del token recibido.
        var revoked = effectiveToken is not null && await mediator.Send(new LogoutCommand(effectiveToken), ct);
        // Borrado con los MISMOS atributos usados al crear la cookie (nombre + Path + dominio):
        // sin Path idéntico el navegador no elimina la cookie original.
        Response.Cookies.Delete(RefreshTokenCookie.Name, RefreshTokenCookie.Create(env, config));
        return Ok(new { revoked });
    }

    /// <summary>Usuario actual. Solo JWT.</summary>
    [HttpGet("me")]
    [Authorize]
    [EndpointAuth("Bearer")]
    public async Task<IActionResult> Me(CancellationToken ct)
        => Ok(await mediator.Send(new GetMeQuery(), ct));

    /// <summary>Cambio de contraseña. Solo JWT.</summary>
    [HttpPost("change-password")]
    [Authorize]
    [EndpointAuth("Bearer")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
    {
        var validation = await changePasswordValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            throw new AppValidationException(validation.ToDictionary());
        await mediator.Send(new ChangePasswordCommand(request), ct);
        return Ok(new { success = true });
    }

    // ---------- CSRF defenses for the cookie flow ----------

    private void RequireAntiForgeryHeader()
    {
        // Un sitio cruzado no puede agregar encabezados personalizados sin pasar por CORS,
        // por lo que exigir este header neutraliza CSRF aunque la cookie se envíe (SameSite=None).
        if (!Request.Headers.ContainsKey(RefreshTokenCookie.AntiForgeryHeader))
            throw new UnauthorizedAccessException(
                "Falta el encabezado X-Requested-With (defensa CSRF obligatoria para el flujo con cookie).");
    }

    private void ValidateOrigin()
    {
        if (!Request.Headers.TryGetValue("Origin", out var origin) || string.IsNullOrWhiteSpace(origin))
            return; // clientes no-navegador (Postman, agentes, curl) no envían Origin
        var allowed = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? ["http://localhost:5173"];
        if (!allowed.Contains(origin.ToString(), StringComparer.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Origen no permitido para operar con cookies de sesión.");
    }
}
