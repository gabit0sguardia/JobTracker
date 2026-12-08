using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Application.Interfaces;
using JobTracker.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace JobTracker.Application.Features.Auth;

public record LoginCommand(LoginRequest Request) : IRequest<LoginResponse>;
public record RefreshCommand(RefreshRequest Request) : IRequest<RefreshResponse>;
public record LogoutCommand(string RefreshToken) : IRequest<bool>;
public record ChangePasswordCommand(ChangePasswordRequest Request) : IRequest<bool>;
public record GetMeQuery : IRequest<MeResponse>;

public class LoginHandler(
    IIdentityService identity,
    IApplicationDbContext db,
    ITokenService tokens,
    IConfiguration config)
    : IRequestHandler<LoginCommand, LoginResponse>
{
    public async Task<LoginResponse> Handle(LoginCommand request, CancellationToken ct)
    {
        var user = await identity.FindByEmailAsync(request.Request.Email, ct)
            ?? throw new UnauthorizedAccessException("Credenciales inválidas.");

        if (!user.IsActive) throw new UnauthorizedAccessException("La cuenta está desactivada.");
        if (await identity.IsLockedOutAsync(user))
            throw new UnauthorizedAccessException("Cuenta bloqueada temporalmente por intentos fallidos.");

        if (!await identity.CheckPasswordAsync(user, request.Request.Password))
        {
            await identity.AccessFailedAsync(user);
            throw new UnauthorizedAccessException("Credenciales inválidas.");
        }

        return await IssueTokensAsync(user, tokens, db, config, ct);
    }

    public static async Task<LoginResponse> IssueTokensAsync(
        ApplicationUser user, ITokenService tokens, IApplicationDbContext db,
        IConfiguration config, CancellationToken ct)
    {
        var roles = await Task.FromResult<IList<string>>(new List<string>());
        var (accessToken, expiresAt) = tokens.GenerateAccessToken(user.Id, user.Email!, Array.Empty<string>());
        var lifetimeMinutes = config.GetValue("Jwt:RefreshTokenDays", 7);
        var refresh = GenerateRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = tokens.HashToken(refresh),
            ExpiresAt = DateTime.UtcNow.AddDays(lifetimeMinutes),
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return new LoginResponse(accessToken, expiresAt, refresh, user.Id, user.Email!,
            $"{user.FirstName} {user.LastName}".Trim());
    }

    public static string GenerateRefreshToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
}

public class RefreshHandler(
    IIdentityService identity,
    IApplicationDbContext db,
    ITokenService tokens,
    IConfiguration config)
    : IRequestHandler<RefreshCommand, RefreshResponse>
{
    public async Task<RefreshResponse> Handle(RefreshCommand request, CancellationToken ct)
    {
        var hash = tokens.HashToken(request.Request.RefreshToken);
        var stored = await db.RefreshTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct)
            ?? throw new UnauthorizedAccessException("Refresh token inválido.");

        if (stored.RevokedAt is not null)
        {
            // Reuse detection: revoke the whole family.
            var family = await db.RefreshTokens
                .Where(t => t.UserId == stored.UserId && (t.TokenHash == hash || t.ReplacedByTokenHash == hash))
                .ToListAsync(ct);
            family.ForEach(t => t.RevokedAt ??= DateTime.UtcNow);
            await db.SaveChangesAsync(ct);
            throw new UnauthorizedAccessException("Refresh token reutilizado; sesión revocada.");
        }

        if (stored.ExpiresAt <= DateTime.UtcNow)
            throw new UnauthorizedAccessException("Refresh token vencido.");
        if (!stored.User.IsActive)
            throw new UnauthorizedAccessException("La cuenta está desactivada.");

        var (accessToken, expiresAt) = tokens.GenerateAccessToken(stored.UserId, stored.User.Email!, Array.Empty<string>());
        var newToken = LoginHandler.GenerateRefreshToken();
        stored.RevokedAt = DateTime.UtcNow;
        stored.ReplacedByTokenHash = tokens.HashToken(newToken);
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = stored.UserId,
            TokenHash = tokens.HashToken(newToken),
            ExpiresAt = DateTime.UtcNow.AddDays(config.GetValue("Jwt:RefreshTokenDays", 7)),
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return new RefreshResponse(accessToken, expiresAt, newToken);
    }
}

public class LogoutHandler(IApplicationDbContext db, ITokenService tokens)
    : IRequestHandler<LogoutCommand, bool>
{
    public async Task<bool> Handle(LogoutCommand request, CancellationToken ct)
    {
        var hash = tokens.HashToken(request.RefreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null || stored.RevokedAt is not null) return false;
        stored.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public class ChangePasswordHandler(IIdentityService identity, ICurrentUserService currentUser)
    : IRequestHandler<ChangePasswordCommand, bool>
{
    public async Task<bool> Handle(ChangePasswordCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var user = await identity.FindByIdAsync(userId, ct)
            ?? throw new NotFoundException("Usuario", userId);
        var result = await identity.ChangePasswordAsync(user, request.Request.CurrentPassword, request.Request.NewPassword);
        if (!result.Succeeded)
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["newPassword"] = result.Errors.Select(e => e.Description).ToArray()
            });
        return true;
    }
}

public class GetMeHandler(IIdentityService identity, ICurrentUserService currentUser)
    : IRequestHandler<GetMeQuery, MeResponse>
{
    public async Task<MeResponse> Handle(GetMeQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var user = await identity.FindByIdAsync(userId, ct)
            ?? throw new NotFoundException("Usuario", userId);
        var roles = await identity.GetRolesAsync(user);
        return new MeResponse(user.Id, user.Email!, user.FirstName, user.LastName, user.TimeZone, roles.ToList());
    }
}
