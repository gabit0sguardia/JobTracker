using System.Text;
using JobTracker.Api.Auth;
using JobTracker.Api.Middleware;
using JobTracker.Api.Services;
using JobTracker.Application;
using JobTracker.Application.Common;
using JobTracker.Domain.Entities;
using JobTracker.Infrastructure;
using JobTracker.Infrastructure.Persistence;
using JobTracker.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using JobTracker.Api.Mcp;
using ModelContextProtocol.AspNetCore;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// ---------- Configuration ----------
var services = builder.Services;
var configuration = builder.Configuration;

// ---------- Layers ----------
services.AddApplication();
services.AddInfrastructure(configuration);
services.AddScoped<ICurrentUserService, CurrentUserService>();
services.AddScoped<IExportService, ExportService>();
services.AddHttpContextAccessor();

// ---------- Controllers / ProblemDetails ----------
services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase, allowIntegerValues: true));
    });
services.Configure<RouteOptions>(o => o.LowercaseUrls = true);
services.AddProblemDetails();

// ---------- Authentication: JWT (users) + ApiKey (agents) ----------
var isProduction = !builder.Environment.IsDevelopment();
var signingKey = configuration["Jwt:SigningKey"]
    ?? throw new InvalidOperationException("Jwt:SigningKey no está configurado.");
if (string.IsNullOrWhiteSpace(signingKey))
    throw new InvalidOperationException("Jwt:SigningKey no puede estar vacío.");
// HMAC-SHA256 requiere al menos 256 bits de clave; en producción se exige entropía suficiente.
if (isProduction && signingKey.Length < 32)
    throw new InvalidOperationException(
        "Jwt:SigningKey debe tener al menos 32 caracteres (256 bits) en producción. " +
        "Genere una clave segura, por ejemplo con: openssl rand -base64 64.");
var issuer = configuration["Jwt:Issuer"] ?? "JobTrackerAI";
var audience = configuration["Jwt:Audience"] ?? "JobTrackerAI";

services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = issuer,
            ValidAudience = audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ClockSkew = TimeSpan.FromSeconds(30),
            // Explicito: la identidad JWT se crea con este AuthenticationType (el default es
            // "AuthenticationTypes.Federation", lo que rompe políticas por esquema).
            AuthenticationType = JwtBearerDefaults.AuthenticationScheme
        };
    })
    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(
        ApiKeyAuthenticationHandler.SchemeName, _ => { });

// Explicit authorization policies (users / agents / permissions) + user-only fallback policy.
services.AddJobTrackerAuthorization();

// ---------- Servidor MCP (Model Context Protocol) ----------
// /mcp expone 4 herramientas (verificar_conexion, agregar_oferta, agregar_ofertas_lote,
// consultar_ofertas) para IAs remotas. Autenticación: la MISMA del resto de la API
// (JWT Bearer de usuario o X-API-Key de agente); sin escritura anónima.
// "Mcp:EnableServer" (default false) lo habilita explícitamente en producción.
var mcpEnabled = configuration.GetValue("Mcp:EnableServer", false);
if (mcpEnabled)
{
    services.Configure<McpOptions>(configuration.GetSection("Mcp"));
    // Transporte HTTP Streamable MCP-protocolo (JSON-RPC sobre POST + SSE opcional).
    services.AddMcpServer(o =>
        {
            o.ServerInfo = new()
            {
                Name = "JobTracker AI",
                Version = "1.0",
            };
            // Solo JSON-RPC sobre HTTP POST (el binding AspNetCore mapea /mcp).
            o.Capabilities = new() { Tools = new() { ListChanged = false } };
        })
        .WithHttpTransport()
        .WithToolsFromAssembly(typeof(JobTrackerMcpTools).Assembly);
    services.AddHttpContextAccessor();
}

// ---------- CORS ----------
services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        if (origins.Length == 0)
            policy.WithOrigins("http://localhost:5173"); // dev default; configure Cors:AllowedOrigins in production
        else
            policy.WithOrigins(origins);
        policy.AllowAnyHeader().AllowAnyMethod();
        // Required for the HttpOnly refresh-token cookie (cross-domain Cloudflare Pages ↔ MonsterASP.NET).
        policy.AllowCredentials();
    });
});

// ---------- Rate limiting (protección de recursos en hosting gratuito) ----------
services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("api", limiter =>
    {
        limiter.PermitLimit = configuration.GetValue("RateLimiting:PermitLimit", 120);
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
    options.AddFixedWindowLimiter("batch", limiter =>
    {
        limiter.PermitLimit = configuration.GetValue("RateLimiting:BatchPermitLimit", 30);
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});

// ---------- Health checks ----------
services.AddHealthChecks()
    .AddCheck<DbContextHealthCheck>("database", tags: ["ready"]);

// ---------- Swagger / OpenAPI ----------
services.AddEndpointsApiExplorer();
services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "JobTracker AI API",
        Version = "v1",
        Description = "API REST para la recepción de ofertas laborales desde agentes externos (X-API-Key) " +
                      "y la gestión de postulaciones (JWT Bearer). Cada endpoint declara sus esquemas reales."
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT de usuario."
    });
    options.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
    {
        Name = ApiKeyAuthenticationHandler.HeaderName,
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Description = "API Key de agente externo."
    });
    // Per-endpoint security requirements are applied by the operation filter:
    // [EndpointAuth(...)] on each controller/action; unmarked endpoints fall back to Bearer (user-only).
    options.OperationFilter<SwaggerAuthOperationFilter>();
});

var app = builder.Build();

// ---------- Pipeline ----------
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseSwagger();
app.UseSwaggerUI(o =>
{
    o.SwaggerEndpoint("/swagger/v1/swagger.json", "JobTracker AI API v1");
    o.DocumentTitle = "JobTracker AI API";
});
app.UseCors("Frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
// Idempotency runs AFTER authentication and authorization: records are always associated
// with an authenticated principal (user + agent) and the request body hash (item 4).
app.UseMiddleware<IdempotencyMiddleware>();
// /mcp: servidor MCP remoto (Streamable HTTP). [Authorize] dentro del map evita acceso anónimo;
// IdempotencyMiddleware no aplica (solo POST /api/v1/job-offers/batch).
if (mcpEnabled)
{
    // Política propia: acepta JWT Bearer (usuario) y X-API-Key (agente) — el fallback
    // exige solo Bearer y rechazaría a las IAs autenticadas con API Key.
    app.MapMcp("/mcp").RequireAuthorization(JobTracker.Api.Auth.Policies.McpServer);
}
app.MapControllers();
app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = _ => true,
    ResponseWriter = async (context, report) =>
        await context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new { e.Key, status = e.Value.Status.ToString() })
        })
}).AllowAnonymous();

// ---------- Startup: migrate + seed ----------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<JobTrackerDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    try
    {
        if (db.Database.IsRelational() && configuration.GetValue("Database:AutoMigrate", false))
        {
            await db.Database.MigrateAsync();
            logger.LogInformation("Migraciones aplicadas.");
        }
        await new DatabaseSeeder(db,
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>(),
            scope.ServiceProvider.GetRequiredService<ILogger<DatabaseSeeder>>()).SeedAsync();
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Error durante la inicialización de la base de datos.");
        if (!app.Environment.IsDevelopment()) throw;
    }
}

app.Run();

// Exposes the implicit Program class for integration tests (WebApplicationFactory).
public partial class Program;
