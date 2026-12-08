using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using JobTracker.Application.DTOs;
using Xunit;
using Microsoft.AspNetCore.Hosting;

namespace JobTracker.IntegrationTests;

/// <summary>Pruebas de idempotencia (ítem 4): reintentos, reutilización incorrecta de claves y concurrencia.</summary>
public class IdempotencyTests : IClassFixture<ApiIntegrationTests.Factory>
{
    private readonly ApiIntegrationTests.Factory _factory;
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase, allowIntegerValues: true) }
    };

    public IdempotencyTests(ApiIntegrationTests.Factory factory)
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

    private async Task<(Guid AgentId, string RawKey)> CreateAgentWithKeyAsync(string token, string name)
    {
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var createAgent = await _client.PostAsJsonAsync("/api/v1/agents", new { name, provider = "P" });
        var agent = await createAgent.Content.ReadFromJsonAsync<JsonElement>(Json);
        var agentId = agent.GetProperty("id").GetGuid();
        var createKey = await _client.PostAsJsonAsync($"/api/v1/agents/{agentId}/api-keys", new { name = "k" });
        var keyBody = await createKey.Content.ReadFromJsonAsync<JsonElement>(Json);
        return (agentId, keyBody.GetProperty("rawKey").GetString()!);
    }

    private static JobOfferSubmissionDto SampleOffer(string id) => new()
    {
        ExternalId = id, Title = "Dev", Company = "Acme", Portal = "P",
        OriginalUrl = $"https://portal.example/job/{id}"
    };

    private static string BatchJson(string externalId) => JsonSerializer.Serialize(
        new BatchRequestDto { Offers = [SampleOffer(externalId)], OffersFound = 1, ExecutionStatus = "Completed" },
        Json);

    private static HttpRequestMessage BatchWithKey(string body, string key, string idempotencyKey) => new HttpRequestMessage(HttpMethod.Post, "/api/v1/job-offers/batch")
    {
        Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
    }.Tap(r =>
    {
        r.Headers.Add("X-API-Key", key);
        r.Headers.Add("Idempotency-Key", idempotencyKey);
    });

    [Fact]
    public async Task ReintentoConMismaClaveYMismoCuerpo_RepiteRespuestaYNoDuplicaOfertas()
    {
        var token = await LoginAsync();
        var (_, key) = await CreateAgentWithKeyAsync(token, "Idem");
        var body = BatchJson("idem-retry");
        var key1 = $"retry-{Guid.NewGuid():N}";

        var first = await _client.SendAsync(BatchWithKey(body, key, key1));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var firstBody = await first.Content.ReadAsStringAsync();

        var second = await _client.SendAsync(BatchWithKey(body, key, key1));
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var secondBody = await second.Content.ReadAsStringAsync();

        Assert.Equal(firstBody, secondBody);
        var secondResult = JsonSerializer.Deserialize<BatchResponseDto>(secondBody, Json);
        Assert.Equal(1, secondResult!.Created); // NO se creó otra vez

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var executions = await _client.GetAsync("/api/v1/search-executions?page=1&pageSize=50");
        var page = await executions.Content.ReadFromJsonAsync<JsonElement>(Json);
        var mine = page.GetProperty("items").EnumerateArray()
            .Count(i => i.GetProperty("agentName").GetString() == "Idem");
        Assert.Equal(1, mine);
    }

    [Fact]
    public async Task MismaClaveConCuerpoDiferente_Devuelve409Conflict()
    {
        var token = await LoginAsync();
        var (_, key) = await CreateAgentWithKeyAsync(token, "Conflict");
        var key1 = $"conflict-{Guid.NewGuid():N}";

        var first = await _client.SendAsync(BatchWithKey(BatchJson("conflict-a"), key, key1));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var differentBody = JsonSerializer.Serialize(
            new BatchRequestDto { Offers = [SampleOffer("conflict-b")], OffersFound = 1, ExecutionStatus = "Completed" }, Json);
        var second = await _client.SendAsync(BatchWithKey(differentBody, key, key1));

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var problem = await second.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Contains("idempotencia", problem.GetProperty("title").GetString()!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SolicitudesConcurrentesConMismaClave_SeSerializanYDevuelvenElMismoResultado()
    {
        var token = await LoginAsync();
        var (_, key) = await CreateAgentWithKeyAsync(token, "Concurrent");
        var body = BatchJson("concurrent-1");
        var key1 = $"concurrent-{Guid.NewGuid():N}";

        var tasks = Enumerable.Range(0, 3).Select(_ =>
            _client.SendAsync(BatchWithKey(body, key, key1))).ToList();
        var responses = await Task.WhenAll(tasks);

        var bodies = new List<string>();
        foreach (var response in responses)
        {
            Assert.True(response.IsSuccessStatusCode, $"status {response.StatusCode}");
            bodies.Add(await response.Content.ReadAsStringAsync());
        }
        Assert.All(bodies, b => Assert.Equal(bodies[0], b));
        var result = JsonSerializer.Deserialize<BatchResponseDto>(bodies[0], Json);
        Assert.Equal(1, result!.Created);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var executions = await _client.GetAsync("/api/v1/search-executions?page=1&pageSize=50");
        var page = await executions.Content.ReadFromJsonAsync<JsonElement>(Json);
        var mine = page.GetProperty("items").EnumerateArray()
            .Count(i => i.GetProperty("agentName").GetString() == "Concurrent");
        Assert.Equal(1, mine);
    }

    [Fact]
    public async Task SinIdempotencyKey_ElLoteSeProcesaNormalmente()
    {
        var token = await LoginAsync();
        var (_, key) = await CreateAgentWithKeyAsync(token, "NoKey");
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/job-offers/batch")
        {
            Content = new StringContent(BatchJson("no-key-1"), System.Text.Encoding.UTF8, "application/json")
        };
        request.Headers.Add("X-API-Key", key);
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<BatchResponseDto>(Json);
        Assert.Equal(1, result!.Created);
    }
}

public static class HttpRequestMessageTapExtensions
{
    public static HttpRequestMessage Tap(this HttpRequestMessage request, Action<HttpRequestMessage> configure)
    {
        configure(request);
        return request;
    }
}
