using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace JobTracker.IntegrationTests;

/// <summary>
/// Ítem 2 de v1.2: el alcance de la clave de idempotencia incluye al AGENTE (ScopeId).
/// Mismo agente = replay/409 según el cuerpo; agentes o usuarios distintos = claves independientes.
/// </summary>
public class IdempotencyScopeTests : IClassFixture<ApiIntegrationTests.Factory>
{
    private readonly ApiIntegrationTests.Factory _factory;
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase, allowIntegerValues: true) }
    };

    public IdempotencyScopeTests(ApiIntegrationTests.Factory factory)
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

    private async Task<string> CreateKeyAsync(string token, string agentName)
    {
        _client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        var agent = await (await _client.PostAsJsonAsync("/api/v1/agents", new { name = agentName, provider = "P" }))
            .Content.ReadFromJsonAsync<JsonElement>(Json);
        var agentId = agent.GetProperty("id").GetGuid();
        var key = await (await _client.PostAsJsonAsync($"/api/v1/agents/{agentId}/api-keys", new { name = "k" }))
            .Content.ReadFromJsonAsync<JsonElement>(Json);
        return key.GetProperty("rawKey").GetString()!;
    }

    private static HttpRequestMessage Batch(string rawKey, string externalId, string key) => new HttpRequestMessage(HttpMethod.Post, "/api/v1/job-offers/batch")
    {
        Content = new StringContent(
            System.Text.Json.JsonSerializer.Serialize(new
            {
                offers = new[] { new { externalId, title = "Dev", company = "Acme", portal = "P", originalUrl = $"https://portal.example/job/{externalId}" } }
            }, Json), System.Text.Encoding.UTF8, "application/json")
    }.Tap(r =>
    {
        r.Headers.Add("X-API-Key", rawKey);
        r.Headers.Add("Idempotency-Key", key);
    });

    [Fact]
    public async Task MismoAgente_MismaClave_MismoCuerpo_Replay()
    {
        var token = await LoginAsync();
        var key = await CreateKeyAsync(token, "ScopeSame");
        var idem = $"same-{Guid.NewGuid():N}";

        var first = await _client.SendAsync(Batch(key, "scope-a", idem));
        var second = await _client.SendAsync(Batch(key, "scope-a", idem));

        Assert.True(first.IsSuccessStatusCode);
        Assert.True(second.IsSuccessStatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task MismoAgente_MismaClave_DiferenteCuerpo_409()
    {
        var token = await LoginAsync();
        var key = await CreateKeyAsync(token, "ScopeDiff");
        var idem = $"diff-{Guid.NewGuid():N}";

        var first = await _client.SendAsync(Batch(key, "scope-b1", idem));
        var second = await _client.SendAsync(Batch(key, "scope-b2", idem)); // mismo key, OTRO cuerpo

        Assert.True(first.IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task DiferentesAgentes_MismaClave_SolicitudesIndependientes()
    {
        var token = await LoginAsync();
        var keyA = await CreateKeyAsync(token, "ScopeAgA");
        var keyB = await CreateKeyAsync(token, "ScopeAgB");
        var idem = $"shared-{Guid.NewGuid():N}"; // misma clave para ambos agentes

        var a = await _client.SendAsync(Batch(keyA, "scope-cA", idem));
        var b = await _client.SendAsync(Batch(keyB, "scope-cB", idem));

        Assert.True(a.IsSuccessStatusCode, $"agente A: {a.StatusCode}");
        Assert.True(b.IsSuccessStatusCode, $"agente B: {b.StatusCode}");
        var resultA = await a.Content.ReadFromJsonAsync<JsonElement>(Json);
        var resultB = await b.Content.ReadFromJsonAsync<JsonElement>(Json);
        // Cada agente procesó SU lote (no hay replay cruzado): cada uno creó su oferta.
        Assert.Equal(1, resultA.GetProperty("created").GetInt32());
        Assert.Equal(1, resultB.GetProperty("created").GetInt32());
        Assert.NotEqual(resultA.GetProperty("executionId").GetString(), resultB.GetProperty("executionId").GetString());
    }

    [Fact]
    public async Task Concurrentes_MismaIdentidad_MismaClave_UnSoloProcesamiento()
    {
        var token = await LoginAsync();
        var key = await CreateKeyAsync(token, "ScopeConcurrent");
        var idem = $"conc-{Guid.NewGuid():N}";

        var tasks = Enumerable.Range(0, 3).Select(_ => _client.SendAsync(Batch(key, "scope-e", idem))).ToList();
        var responses = await Task.WhenAll(tasks);

        var bodies = responses.Select(r => r.Content.ReadAsStringAsync().Result).ToList();
        Assert.All(responses, r => Assert.True(r.IsSuccessStatusCode, $"{r.StatusCode}"));
        Assert.All(bodies, b => Assert.Equal(bodies[0], b));
        var result = JsonSerializer.Deserialize<JsonElement>(bodies[0], Json);
        Assert.Equal(1, result.GetProperty("created").GetInt32());
    }

    [Fact]
    public async Task Simultaneas_DiferentesCuerpos_DistintosAgentes_AmbasProcesan()
    {
        var token = await LoginAsync();
        var keyA = await CreateKeyAsync(token, "ScopeMixA");
        var keyB = await CreateKeyAsync(token, "ScopeMixB");
        var idem = $"mix-{Guid.NewGuid():N}"; // misma clave, agentes distintos, cuerpos distintos

        var a = _client.SendAsync(Batch(keyA, "scope-fA", idem));
        var b = _client.SendAsync(Batch(keyB, "scope-fB", idem));
        var results = await Task.WhenAll(a, b);

        Assert.True(results[0].IsSuccessStatusCode, $"{results[0].StatusCode}");
        Assert.True(results[1].IsSuccessStatusCode, $"{results[1].StatusCode}");
        var jsonA = JsonSerializer.Deserialize<JsonElement>(await results[0].Content.ReadAsStringAsync(), Json);
        var jsonB = JsonSerializer.Deserialize<JsonElement>(await results[1].Content.ReadAsStringAsync(), Json);
        Assert.Equal(1, jsonA.GetProperty("created").GetInt32());
        Assert.Equal(1, jsonB.GetProperty("created").GetInt32());
    }
}
