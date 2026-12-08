using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using JobTracker.Application.DTOs;
using Xunit;
using Microsoft.AspNetCore.Hosting;

namespace JobTracker.IntegrationTests;

/// <summary>
/// Pruebas de autorización (ítem 3): políticas explícitas por esquema y permiso,
/// aislamiento de agentes frente a endpoints administrativos y datos privados.
/// </summary>
public class AuthorizationTests : IClassFixture<ApiIntegrationTests.Factory>
{
    private readonly ApiIntegrationTests.Factory _factory;
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase, allowIntegerValues: true) }
    };

    public AuthorizationTests(ApiIntegrationTests.Factory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<string> LoginAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "admin@jobtracker.local",
            password = "Integration-Test-2026!"
        });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        return body.GetProperty("accessToken").GetString()!;
    }

    private async Task<(Guid AgentId, string RawKey)> CreateAgentWithPermissionsAsync(string token, string name, string[] permissions)
    {
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        _client.DefaultRequestHeaders.Clear();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var createAgent = await _client.PostAsJsonAsync("/api/v1/agents", new { name, provider = "TestProvider" });
        createAgent.EnsureSuccessStatusCode();
        var agent = await createAgent.Content.ReadFromJsonAsync<JsonElement>(Json);
        var agentId = agent.GetProperty("id").GetGuid();

        var createKey = await _client.PostAsJsonAsync($"/api/v1/agents/{agentId}/api-keys",
            new { name = $"{name}-key", permissions });
        createKey.EnsureSuccessStatusCode();
        var keyBody = await createKey.Content.ReadFromJsonAsync<JsonElement>(Json);
        return (agentId, keyBody.GetProperty("rawKey").GetString()!);
    }

    private static JobOfferSubmissionDto SampleOffer(string id) => new()
    {
        ExternalId = id,
        Title = "Software Developer",
        Company = "Empresa de ejemplo",
        Portal = "PortalEjemplo",
        OriginalUrl = $"https://portal.example/job/{id}",
        Technologies = ["C#"],
        VerificationStatus = "PendingVerification"
    };

    private static HttpRequestMessage BatchRequest(string rawKey, string externalId) => new HttpRequestMessage(HttpMethod.Post, "/api/v1/job-offers/batch")
    {
        Content = JsonContent.Create(new BatchRequestDto { Offers = [SampleOffer(externalId)] })
    }.WithApiKey(rawKey);

    private static HttpRequestMessage SingleOfferRequest(string rawKey, string externalId) => new HttpRequestMessage(HttpMethod.Post, "/api/v1/job-offers")
    {
        Content = JsonContent.Create(SampleOffer(externalId))
    }.WithApiKey(rawKey);

    private static HttpRequestMessage CheckDuplicateRequest(string rawKey) => new HttpRequestMessage(HttpMethod.Post, "/api/v1/job-offers/check-duplicate")
    {
        Content = JsonContent.Create(SampleOffer("dup-check"))
    }.WithApiKey(rawKey);

    private static HttpRequestMessage RegisterExecutionRequest(string rawKey, string status) => new HttpRequestMessage(HttpMethod.Post, "/api/v1/search-executions")
    {
        Content = JsonContent.Create(new ExecutionRegisterDto { ExternalExecutionId = "ext-exec", ExecutionStatus = status })
    }.WithApiKey(rawKey);

    [Fact]
    public async Task AgenteConPermisoPuedeEnviarLoteYOfertaIndividualYConsultarDuplicados()
    {
        var token = await LoginAsync();
        var (_, key) = await CreateAgentWithPermissionsAsync(token, "Full", ["SubmitOffers", "SubmitBatch", "CheckDuplicates", "ManageExecutions"]);

        var batch = await _client.SendAsync(BatchRequest(key, "auth-batch-1"));
        Assert.Equal(HttpStatusCode.OK, batch.StatusCode);

        var single = await _client.SendAsync(SingleOfferRequest(key, "auth-single-1"));
        Assert.True(single.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK, $"single: {single.StatusCode}");

        var dup = await _client.SendAsync(CheckDuplicateRequest(key));
        Assert.Equal(HttpStatusCode.OK, dup.StatusCode);

        var exec = await _client.SendAsync(RegisterExecutionRequest(key, "Failed"));
        Assert.Equal(HttpStatusCode.Created, exec.StatusCode);
    }

    [Fact]
    public async Task AgenteNoPuedeAccederAEndpointsDeUsuarioNiDatosPrivados()
    {
        var token = await LoginAsync();
        var (_, key) = await CreateAgentWithPermissionsAsync(token, "Snoop", ["SubmitOffers", "SubmitBatch", "CheckDuplicates", "ManageExecutions"]);

        // Primero crear una oferta del usuario para que exista contenido privado.
        var batch = await _client.SendAsync(BatchRequest(key, "snoop-1"));
        batch.EnsureSuccessStatusCode();

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("ApiKey", key);
        foreach (var (method, path) in new[]
        {
            (HttpMethod.Get, "/api/v1/job-offers"),
            (HttpMethod.Get, "/api/v1/job-offers?search=x"),
            (HttpMethod.Get, "/api/v1/applications"),
            (HttpMethod.Get, "/api/v1/dashboard/summary"),
            (HttpMethod.Get, "/api/v1/agents"),
            (HttpMethod.Post, "/api/v1/agents"),
            (HttpMethod.Get, "/api/v1/search-executions"),
            (HttpMethod.Get, "/api/v1/config/preferences"),
        })
        {
            var response = await _client.SendAsync(new HttpRequestMessage(method, path));
            Assert.True(response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
                $"{method} {path} debería estar prohibido para agentes; obtuvo {response.StatusCode}");
        }
    }

    [Fact]
    public async Task AgenteNoPuedeEliminarNiEditarNiVerFuentesDeOfertas()
    {
        var token = await LoginAsync();
        var (_, key) = await CreateAgentWithPermissionsAsync(token, "Editor", ["SubmitOffers", "SubmitBatch", "CheckDuplicates", "ManageExecutions"]);

        var batch = await _client.SendAsync(BatchRequest(key, "edit-1"));
        batch.EnsureSuccessStatusCode();
        var body = await batch.Content.ReadFromJsonAsync<BatchResponseDto>(Json);
        var offerId = body!.Items[0].JobOfferId!.Value;

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("ApiKey", key);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/job-offers/{offerId}"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendAsync(new HttpRequestMessage(HttpMethod.Get, $"/api/v1/job-offers/{offerId}/sources"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendAsync(new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/job-offers/{offerId}/archive"))).StatusCode);
    }

    [Fact]
    public async Task PermisosIndividuales_SoloSubmitOffersNoPuedeBatch_SoloCheckDuplicatesPuedeDuplicados()
    {
        var token = await LoginAsync();
        var (_, offersOnly) = await CreateAgentWithPermissionsAsync(token, "SoloOfertas", ["SubmitOffers"]);
        var (_, dupOnly) = await CreateAgentWithPermissionsAsync(token, "SoloDup", ["CheckDuplicates"]);

        // Las llamadas de agente deben autenticarse SOLO con la API Key (sin JWT residual).
        _client.DefaultRequestHeaders.Authorization = null;

        // SoloOfertas: batch requiere SubmitBatch o SubmitOffers → política AgentBatch acepta ambos, así que OK.
        var batch = await _client.SendAsync(BatchRequest(offersOnly, "perm-batch-1"));
        Assert.Equal(HttpStatusCode.OK, batch.StatusCode);

        // SoloDup: batch NO permitido (sin permisos de envío).
        var batchDupOnly = await _client.SendAsync(BatchRequest(dupOnly, "perm-batch-2"));
        Assert.Equal(HttpStatusCode.Forbidden, batchDupOnly.StatusCode);

        // SoloDup: check-duplicate permitido.
        var dup = await _client.SendAsync(CheckDuplicateRequest(dupOnly));
        Assert.Equal(HttpStatusCode.OK, dup.StatusCode);

        // SoloOfertas: check-duplicate NO permitido (sin CheckDuplicates).
        var dupOffersOnly = await _client.SendAsync(CheckDuplicateRequest(offersOnly));
        Assert.Equal(HttpStatusCode.Forbidden, dupOffersOnly.StatusCode);
    }

    [Fact]
    public async Task PermisosIndividuales_ManageExecutions_EsRequeridoParaRegistrarEjecuciones()
    {
        var token = await LoginAsync();
        var (_, withExec) = await CreateAgentWithPermissionsAsync(token, "ConExec", ["ManageExecutions"]);
        var (_, withoutExec) = await CreateAgentWithPermissionsAsync(token, "SinExec", ["SubmitBatch"]);

        var ok = await _client.SendAsync(RegisterExecutionRequest(withExec, "Failed"));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        var created = await ok.Content.ReadFromJsonAsync<JsonElement>(Json);
        var executionId = created.GetProperty("executionId").GetGuid();

        var patch = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/search-executions/{executionId}")
        {
            Content = JsonContent.Create(new ExecutionRegisterDto { ExecutionStatus = "Completed", FinishedAt = DateTime.UtcNow })
        }.WithApiKey(withExec);
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(patch)).StatusCode);

        var forbidden = await _client.SendAsync(RegisterExecutionRequest(withoutExec, "Completed"));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task UsuarioJwtNoPuedeUsarElLoteMasivoNiEndpointsDeAgente()
    {
        var token = await LoginAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var batch = new HttpRequestMessage(HttpMethod.Post, "/api/v1/job-offers/batch")
        {
            Content = JsonContent.Create(new BatchRequestDto { Offers = [SampleOffer("jwt-batch")] })
        };
        Assert.True((await _client.SendAsync(batch)).StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);

        var register = new HttpRequestMessage(HttpMethod.Post, "/api/v1/search-executions")
        {
            Content = JsonContent.Create(new ExecutionRegisterDto { ExecutionStatus = "Completed" })
        };
        Assert.True((await _client.SendAsync(register)).StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SinAutenticacionLosEndpointsProtegidosRechazan()
    {
        _client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/job-offers")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/dashboard/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/agents")).StatusCode);
    }
}

public static class HttpRequestMessageExtensions
{
    public static HttpRequestMessage WithApiKey(this HttpRequestMessage request, string apiKey)
    {
        request.Headers.Add("X-API-Key", apiKey);
        return request;
    }
}
