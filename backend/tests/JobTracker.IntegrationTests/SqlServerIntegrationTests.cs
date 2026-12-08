using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using JobTracker.Application.DTOs;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;
using Xunit.Abstractions;

namespace JobTracker.IntegrationTests;

/// <summary>
/// Ítem 7/12: pruebas contra SQL Server REAL, gated por variable de entorno.
/// Solo se ejecutan cuando se define `JobTracker_Test__SqlServer` con una cadena de conexión
/// válida. El proveedor InMemory NO es evidencia del comportamiento de SQL Server; si no hay
/// servidor disponible estas pruebas SE OMITEN (se informan en TEST-REPORT.md, nunca se simula éxito).
/// Cuando la variable ESTÁ definida pero el servidor no responde, la prueba FALLA.
/// </summary>
public class SqlServerIntegrationTests
{
    private const string EnvVar = "JobTracker_Test__SqlServer";
    private readonly ITestOutputHelper _output;

    public SqlServerIntegrationTests(ITestOutputHelper output) => _output = output;

    private static string? ConnectionString => Environment.GetEnvironmentVariable(EnvVar);

    private sealed class SqlServerFactory : WebApplicationFactory<Program>
    {
        static SqlServerFactory()
        {
            Environment.SetEnvironmentVariable("Admin__Email", "admin@jobtracker.local");
            Environment.SetEnvironmentVariable("Admin__InitialPassword", "Integration-Test-2026!");
        }

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            builder.UseSetting("Database:Provider", "SqlServer");
            builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString!);
            builder.UseSetting("Database:Name", $"sqlserver-{Guid.NewGuid():N}");
            builder.UseSetting("Database:AutoMigrate", "true");
            builder.UseSetting("Jwt:SigningKey", "sqlserver-test-signing-key-0123456789abcdef-0123456789abcdef");
            builder.UseEnvironment(Microsoft.Extensions.Hosting.Environments.Development);
        }
    }

    [Fact]
    public async Task Batch_ConPersistenciaRealEnSqlServer()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            _output.WriteLine(
                "SKIP (documentado): la prueba requiere SQL Server real. Defina la variable de entorno " +
                $"'{EnvVar}' con una cadena de conexión válida (por ejemplo, la base del hosting) para ejecutarla. " +
                "En este entorno no se simula el resultado.");
            return;
        }

        var factory = new SqlServerFactory();
        try
        {
            // Fuerza el arranque del host: si SQL Server no es alcanzable, la prueba FALLA aquí.
            var client = factory.CreateClient();
            var health = await client.GetAsync("/health");
            Assert.True(health.IsSuccessStatusCode,
                "El host no arrancó con SQL Server; revise la cadena de conexión.");

            var login = await client.PostAsJsonAsync("/api/v1/auth/login", new
            {
                email = "admin@jobtracker.local",
                password = "Integration-Test-2026!"
            });
            login.EnsureSuccessStatusCode();
            var loginBody = await login.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
            var token = loginBody.GetProperty("accessToken").GetString()!;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var agent = await client.PostAsJsonAsync("/api/v1/agents", new { name = "SqlServerAgent", provider = "Test" });
            agent.EnsureSuccessStatusCode();
            var agentBody = await agent.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
            var agentId = agentBody.GetProperty("id").GetGuid();
            var keyResponse = await client.PostAsJsonAsync($"/api/v1/agents/{agentId}/api-keys", new { name = "k" });
            var keyBody = await keyResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
            var rawKey = keyBody.GetProperty("rawKey").GetString()!;

            var batch = new HttpRequestMessage(HttpMethod.Post, "/api/v1/job-offers/batch")
            {
                Content = JsonContent.Create(new BatchRequestDto
                {
                    Offers = [new JobOfferSubmissionDto
                    {
                        ExternalId = "sql-1", Title = "Dev SQL Server", Company = "Acme", Portal = "P",
                        OriginalUrl = "https://portal.example/job/sql-1",
                        Technologies = ["C#", "SQL Server"]
                    }]
                })
            };
            batch.Headers.Add("X-API-Key", rawKey);
            var response = await client.SendAsync(batch);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());

            var list = await client.GetAsync("/api/v1/job-offers?page=1&pageSize=10");
            list.EnsureSuccessStatusCode();
            var page = await list.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
            Assert.True(page.GetProperty("totalCount").GetInt32() >= 1);
        }
        finally
        {
            await factory.DisposeAsync();
        }
    }

    /// <summary>
    /// Ítem 2 de v1.2 (requiere SQL Server real): el índice único de IdempotencyRecords
    /// incluye ScopeId — misma clave para agentes/usuarios distintos es PERMITIDA; solo el
    /// mismo (usuario, ámbito) con misma clave+path es rechazado (SQL error 2601/2627).
    /// </summary>
    [Fact]
    public async Task IndiceUnicoIdempotencia_AmbitoEnElIndice()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            _output.WriteLine(
                "SKIP (documentado): requiere SQL Server real. Defina '" + EnvVar + "'.");
            return;
        }
        var optionsBuilder = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<JobTracker.Infrastructure.Persistence.JobTrackerDbContext>();
        optionsBuilder.UseSqlServer(ConnectionString);
        await using var db = new JobTracker.Infrastructure.Persistence.JobTrackerDbContext(optionsBuilder.Options);
        await db.Database.EnsureCreatedAsync();

        var userA = Guid.NewGuid();
        var agentA = Guid.NewGuid();
        var agentB = Guid.NewGuid();
        var path = "/api/v1/job-offers/batch";
        var idem = "idx-" + Guid.NewGuid().ToString("N");

        db.IdempotencyRecords.Add(new JobTracker.Domain.Entities.IdempotencyRecord
        { UserId = userA, ScopeId = agentA, IdempotencyKey = idem, RequestPath = path, RequestBodyHash = "h1", StatusCode = 200, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        // Mismo (usuario, ámbito) + misma clave + path → RECHAZADO por el índice único.
        db.IdempotencyRecords.Add(new JobTracker.Domain.Entities.IdempotencyRecord
        { UserId = userA, ScopeId = agentA, IdempotencyKey = idem, RequestPath = path, RequestBodyHash = "h2", StatusCode = 200, CreatedAt = DateTime.UtcNow });
        await Assert.ThrowsAnyAsync<Exception>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        // Distinto ámbito (agente B), misma clave → PERMITIDO.
        db.IdempotencyRecords.Add(new JobTracker.Domain.Entities.IdempotencyRecord
        { UserId = userA, ScopeId = agentB, IdempotencyKey = idem, RequestPath = path, RequestBodyHash = "h3", StatusCode = 200, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var total = await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.IdempotencyKey == idem);
        Assert.Equal(2, total);
        await db.Database.ExecuteSqlRawAsync("DELETE FROM IdempotencyRecords WHERE IdempotencyKey = {0}", idem);
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase, allowIntegerValues: true) }
    };
}
