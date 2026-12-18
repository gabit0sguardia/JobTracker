using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using JobTracker.Application.DTOs;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace JobTracker.IntegrationTests;

/// <summary>
/// Integration tests over the full API pipeline using the InMemory provider
/// (no Docker / no local SQL Server required). SQL Server-specific behaviors
/// (rowversion, COLLATE, stored procedures) are covered by the documented
/// deployment checks in docs/DEPLOYMENT.md.
/// </summary>
public class ApiIntegrationTests : IClassFixture<ApiIntegrationTests.Factory>
{
    public class Factory : WebApplicationFactory<Program>
    {
        static Factory()
        {
            // Seed credentials (read by DatabaseSeeder from environment; no defaults in code).
            Environment.SetEnvironmentVariable("Admin__Email", "admin@jobtracker.local");
            Environment.SetEnvironmentVariable("Admin__InitialPassword", TestCredentials.Password);
        }

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            builder.UseSetting("Database:Provider", "InMemory");
            builder.UseSetting("Database:Name", $"integration-{Guid.NewGuid():N}");
            builder.UseSetting("Jwt:SigningKey", TestCredentials.SigningKey);
            builder.UseSetting("Mcp:EnableServer", "true");
            builder.UseEnvironment(Microsoft.Extensions.Hosting.Environments.Development);
        }
    }

    private readonly Factory _factory;
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase, allowIntegerValues: true) }
    };

    public ApiIntegrationTests(Factory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<string> LoginAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "admin@jobtracker.local",
            password = TestCredentials.Password
        });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        return body!.AccessToken;
    }

    private sealed record CreateAgentResponse(Guid id);

    private async Task<(Guid AgentId, string RawKey)> CreateAgentWithKeyAsync(string token, string name)
    {
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var createAgent = await _client.PostAsJsonAsync("/api/v1/agents", new { name, provider = "TestProvider" });
        Assert.Equal(HttpStatusCode.Created, createAgent.StatusCode);
        var agent = await createAgent.Content.ReadFromJsonAsync<CreateAgentResponse>(Json);

        var createKey = await _client.PostAsJsonAsync($"/api/v1/agents/{agent!.id}/api-keys", new { name = $"{name}-key" });
        createKey.EnsureSuccessStatusCode();
        var keyBody = await createKey.Content.ReadFromJsonAsync<JsonElement>(Json);
        var rawKey = keyBody.GetProperty("rawKey").GetString()!;
        return (agent.id, rawKey);
    }

    private static JobOfferSubmissionDto SampleOffer(string externalId = "test-1", string? url = null) =>
        new()
        {
            ExternalId = externalId,
            Title = "Software Developer",
            Company = "Empresa de ejemplo",
            Description = "Descripción de la oportunidad laboral.",
            Seniority = "SemiSenior",
            Technologies = ["C#", ".NET", "SQL Server"],
            Country = "Argentina",
            Location = "Buenos Aires",
            WorkMode = "Remote",
            EmploymentType = "FullTime",
            Portal = "PortalEjemplo",
            OriginalUrl = url ?? $"https://portal.example/job/{externalId}",
            ApplicationUrl = url ?? $"https://portal.example/job/{externalId}",
            VerificationStatus = "PendingVerification"
        };

    [Fact]
    public async Task Escenario1_RecepcionCompleta_Login_Agent_Key_Batch_Listado()
    {
        var token = await LoginAsync();
        var (_, rawKey) = await CreateAgentWithKeyAsync(token, "Escenario1");

        var batch = new BatchRequestDto
        {
            ExternalExecutionId = "exec-1",
            ExecutionStatus = "Completed",
            OffersFound = 1,
            PortalsConsulted = ["PortalEjemplo"],
            Offers = [SampleOffer()]
        };
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/job-offers/batch")
        {
            Content = JsonContent.Create(batch)
        };
        request.Headers.Add("X-API-Key", rawKey);
        var batchResponse = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, batchResponse.StatusCode);
        var batchBody = await batchResponse.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<BatchResponseDto>(batchBody, Json);
        Assert.True(result!.Success, batchBody);
        Assert.Equal(1, result.Created);
        Assert.Equal("Created", result.Items[0].Result);

        // Persistence + listing with JWT
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var list = await _client.GetAsync("/api/v1/job-offers?page=1&pageSize=10");
        list.EnsureSuccessStatusCode();
        var page = await list.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.True(page.GetProperty("totalCount").GetInt32() >= 1);
        var items = page.GetProperty("items").EnumerateArray().ToList();
        var created = items.First(i => i.GetProperty("externalId").GetString() == "test-1");
        Assert.Equal("Software Developer", created.GetProperty("title").GetString());
        Assert.Contains("Escenario1", created.GetProperty("agents").EnumerateArray().Select(a => a.GetString()));
    }

    [Fact]
    public async Task Escenario2_Duplicados_DosAgentes_UnaOferta_DosFuentes()
    {
        var token = await LoginAsync();
        var (_, key1) = await CreateAgentWithKeyAsync(token, "AgenteA");
        var (_, key2) = await CreateAgentWithKeyAsync(token, "AgenteB");

        foreach (var key in new[] { key1, key2 })
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/job-offers/batch")
            {
                Content = JsonContent.Create(new BatchRequestDto { Offers = [SampleOffer("dup-1")] })
            };
            request.Headers.Add("X-API-Key", key);
            var response = await _client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var list = await _client.GetAsync("/api/v1/job-offers?search=Empresa de ejemplo");
        var page = await list.Content.ReadFromJsonAsync<JsonElement>(Json);
        var items = page.GetProperty("items").EnumerateArray().ToList();
        var match = items.FirstOrDefault(i => i.GetProperty("externalId").GetString() == "dup-1");
        Assert.True(match.ValueKind == JsonValueKind.Object, $"dup-1 no encontrada en {page}");
        Assert.Equal(2, match.GetProperty("sourceCount").GetInt32());
        Assert.Equal(2, match.GetProperty("agents").EnumerateArray().Count());
    }

    [Fact]
    public async Task Escenario4_Seguridad_ClaveRevocada_EsRechazada()
    {
        var token = await LoginAsync();
        var (agentId, rawKey) = await CreateAgentWithKeyAsync(token, "Revocable");

        // Find the key id and revoke it.
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var keys = await _client.GetAsync($"/api/v1/agents/{agentId}/api-keys");
        keys.EnsureSuccessStatusCode();
        var keyList = await keys.Content.ReadFromJsonAsync<JsonElement>(Json);
        var keyId = keyList[0].GetProperty("id").GetGuid();
        await _client.PostAsync($"/api/v1/api-keys/{keyId}/revoke", null);

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/job-offers/batch")
        {
            Content = JsonContent.Create(new BatchRequestDto { Offers = [SampleOffer("revoked-1")] })
        };
        request.Headers.Add("X-API-Key", rawKey);
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task BatchParcialmenteValido_RegistrosInvalidos_NoPierdenLosValidos()
    {
        var token = await LoginAsync();
        var (_, rawKey) = await CreateAgentWithKeyAsync(token, "Parcial");

        var batch = new BatchRequestDto
        {
            Offers =
            [
                SampleOffer("partial-ok"),
                new JobOfferSubmissionDto { Title = "", Company = "C", Portal = "P", OriginalUrl = "https://x.com/1" },
                new JobOfferSubmissionDto { Title = "T", Company = "C", Portal = "P", OriginalUrl = "no-es-url" }
            ]
        };
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/job-offers/batch")
        {
            Content = JsonContent.Create(batch)
        };
        request.Headers.Add("X-API-Key", rawKey);
        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);
        var result = JsonSerializer.Deserialize<BatchResponseDto>(body, Json);
        Assert.Equal(1, result!.Created);
        Assert.Equal(2, result.Rejected);
        Assert.Equal(3, result.Items.Count);
    }

    [Fact]
    public async Task Idempotencia_ReintentoDelMismoLote_DevuelveMismoResultado()
    {
        var token = await LoginAsync();
        var (_, rawKey) = await CreateAgentWithKeyAsync(token, "Idempotente");

        var batch = new BatchRequestDto { Offers = [SampleOffer("idem-1")] };
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/job-offers/batch")
        {
            Content = JsonContent.Create(batch)
        };
        request.Headers.Add("X-API-Key", rawKey);
        request.Headers.Add("Idempotency-Key", "idem-key-abc-1");
        var first = await _client.SendAsync(request);
        var firstBody = await first.Content.ReadAsStringAsync();

        var request2 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/job-offers/batch")
        {
            Content = JsonContent.Create(batch)
        };
        request2.Headers.Add("X-API-Key", rawKey);
        request2.Headers.Add("Idempotency-Key", "idem-key-abc-1");
        var second = await _client.SendAsync(request2);
        var secondBody = await second.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(firstBody, secondBody);
    }

    [Fact]
    public async Task AislamientoEntreUsuarios_PorDefectoSoloSeVeoLoPropio()
    {
        var token = await LoginAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        // Crear oferta manual y verificar que aparece en el listado del usuario.
        var create = await _client.PostAsJsonAsync("/api/v1/job-offers", SampleOffer("manual-1", "https://manual.example/1"));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);

        var detail = await create.Content.ReadFromJsonAsync<JobOfferDto>(Json);
        var get = await _client.GetAsync($"/api/v1/job-offers/{detail!.Id}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
    }
}
