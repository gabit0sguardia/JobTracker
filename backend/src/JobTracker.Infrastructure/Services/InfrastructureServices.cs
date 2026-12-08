using System.Security.Cryptography;
using JobTracker.Application.Common;
using JobTracker.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using JobTracker.Infrastructure.Persistence;

namespace JobTracker.Infrastructure.Services;

/// <summary>API keys: 43-char URL-safe random key, stored as PBKDF2-style hash via ASP.NET Identity password hasher.</summary>
public class ApiKeyService(IPasswordHasher<object> hasher) : IApiKeyService
{
    private const string Prefix = "jtk";

    public (string RawKey, string KeyPrefix, string KeyHash) Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        var raw = Prefix + "_" + Convert.ToBase64String(bytes)
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        var prefix = raw[..12];
        var hash = hasher.HashPassword(new object(), raw);
        return (raw, prefix, hash);
    }

    public bool Verify(string rawKey, string storedHash) =>
        hasher.VerifyHashedPassword(new object(), storedHash, rawKey) != PasswordVerificationResult.Failed;
}

/// <summary>Short-lived JWT access tokens + SHA-256 hashing for refresh tokens.</summary>
public class TokenService(IConfiguration config) : ITokenService
{
    private readonly string _signingKey = config["Jwt:SigningKey"]
        ?? throw new InvalidOperationException("Jwt:SigningKey no está configurado.");
    private readonly string _issuer = config["Jwt:Issuer"] ?? "JobTrackerAI";
    private readonly string _audience = config["Jwt:Audience"] ?? "JobTrackerAI";
    private readonly int _minutes = config.GetValue("Jwt:AccessTokenMinutes", 30);

    public (string Token, DateTime ExpiresAt) GenerateAccessToken(Guid userId, string email, IEnumerable<string> roles)
    {
        var claims = new List<System.Security.Claims.Claim>
        {
            new(System.Security.Claims.ClaimTypes.NameIdentifier, userId.ToString()),
            new(System.Security.Claims.ClaimTypes.Email, email),
            new("jti", Guid.NewGuid().ToString())
        };
        claims.AddRange(roles.Select(r => new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, r)));

        var expiresAt = DateTime.UtcNow.AddMinutes(_minutes);
        var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(_signingKey));
        var creds = new Microsoft.IdentityModel.Tokens.SigningCredentials(key, Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256);
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer: _issuer, audience: _audience, claims: claims,
            expires: expiresAt, signingCredentials: creds);
        return (new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }

    public string HashToken(string token)
    {
        var bytes = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}

/// <summary>Wraps ASP.NET Core Identity UserManager for the Application layer.</summary>
public class IdentityService(UserManager<ApplicationUser> userManager) : Application.Interfaces.IIdentityService
{
    public Task<ApplicationUser?> FindByEmailAsync(string email, CancellationToken ct = default) =>
        userManager.FindByEmailAsync(email);

    public Task<ApplicationUser?> FindByIdAsync(Guid id, CancellationToken ct = default) =>
        userManager.FindByIdAsync(id.ToString());

    public Task<bool> CheckPasswordAsync(ApplicationUser user, string password) =>
        userManager.CheckPasswordAsync(user, password);

    public async Task<IdentityResult> CreateAsync(ApplicationUser user, string password) =>
        await userManager.CreateAsync(user, password);

    public Task<IdentityResult> ChangePasswordAsync(ApplicationUser user, string currentPassword, string newPassword) =>
        userManager.ChangePasswordAsync(user, currentPassword, newPassword);

    public Task<IdentityResult> UpdateAsync(ApplicationUser user) => userManager.UpdateAsync(user);

    public Task<bool> IsLockedOutAsync(ApplicationUser user) => userManager.IsLockedOutAsync(user);

    public Task<IdentityResult> AccessFailedAsync(ApplicationUser user) => userManager.AccessFailedAsync(user);

    public Task<IList<string>> GetRolesAsync(ApplicationUser user) => userManager.GetRolesAsync(user);
}

/// <summary>Seeds technologies, roles and the initial admin from configuration (no default passwords in code).</summary>
public class DatabaseSeeder(
    JobTrackerDbContext db,
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole<Guid>> roles,
    ILogger<DatabaseSeeder> logger)
{
    private static readonly (string Name, string Category)[] SeedTechnologies =
    [
        ("C#", "Lenguaje"), (".NET", "Framework"), ("SQL Server", "Base de datos"), ("JavaScript", "Lenguaje"),
        ("TypeScript", "Lenguaje"), ("React", "Frontend"), ("Angular", "Frontend"), ("Vue", "Frontend"),
        ("Node.js", "Runtime"), ("Python", "Lenguaje"), ("Java", "Lenguaje"), ("Go", "Lenguaje"),
        ("Docker", "DevOps"), ("Azure", "Cloud"), ("AWS", "Cloud"), ("Git", "Herramienta"),
        ("Entity Framework Core", "ORM"), ("Tailwind CSS", "Frontend"), ("React Native", "Mobile"), ("Kotlin", "Lenguaje")
    ];

    public async Task SeedAsync(CancellationToken ct = default)
    {
        foreach (var (name, category) in SeedTechnologies)
        {
            var normalized = UrlNormalizer.NormalizeText(name);
            if (!await db.Technologies.AnyAsync(t => t.NormalizedName == normalized, ct))
                db.Technologies.Add(new Technology { Name = name, NormalizedName = normalized, Category = category, IsActive = true });
        }
        await db.SaveChangesAsync(ct);

        var adminEmail = Environment.GetEnvironmentVariable("Admin__Email");
        var adminPassword = Environment.GetEnvironmentVariable("Admin__InitialPassword");
        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
        {
            logger.LogInformation("Seed: sin Admin__Email/Admin__InitialPassword; se omite la creación del administrador.");
            return;
        }

        if (await users.FindByEmailAsync(adminEmail) is not null)
        {
            logger.LogInformation("Seed: el administrador ya existe.");
            return;
        }

        if (!await roles.RoleExistsAsync("Admin"))
        {
            await roles.CreateAsync(new IdentityRole<Guid>("Admin"));
            logger.LogInformation("Seed: rol Admin creado.");
        }

        var admin = new ApplicationUser
        {
            UserName = adminEmail,
            Email = adminEmail,
            EmailConfirmed = true,
            FirstName = "Administrador",
            LastName = "JobTracker AI",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        var result = await users.CreateAsync(admin, adminPassword);
        if (result.Succeeded)
        {
            await users.AddToRoleAsync(admin, "Admin");
            logger.LogInformation("Seed: administrador creado para {Email}.", adminEmail);
        }
        else
        {
            logger.LogError("Seed: no se pudo crear el administrador: {Errors}", string.Join("; ", result.Errors.Select(e => e.Description)));
        }
    }
}
